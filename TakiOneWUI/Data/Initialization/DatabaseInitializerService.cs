using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Data.Initialization;

public sealed record DatabaseInitSummary(
    string DatabaseName,
    bool DatabaseCreated,
    IReadOnlyList<string> AppliedScripts,
    int PendingEfMigrationsApplied);

/// <summary>
/// Verifica, crea y migra automáticamente TakiOneBD al arrancar la aplicación usando los scripts SQL
/// oficiales (database/TakiOneBD.sql + database/migrations/*.sql) con control de versiones en SchemaVersions.
/// </summary>
public sealed class DatabaseInitializerService
{
    public const string MasterScriptFileName = "TakiOneBD.sql";

    public static IReadOnlyList<string> ComputePendingMigrations(
        IEnumerable<string> availableMigrationFiles,
        IEnumerable<string> appliedScriptNames)
    {
        var appliedSet = new HashSet<string>(
            appliedScriptNames.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()),
            StringComparer.OrdinalIgnoreCase);

        return availableMigrationFiles
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(name => !appliedSet.Contains(name!))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Select(name => name!)
            .ToList();
    }

    public static string ComputeSha256Hex(string content)
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    public static string ResolveScriptsRootDirectory(string? explicitRoot = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot) && Directory.Exists(explicitRoot))
            return Path.GetFullPath(explicitRoot);

        var candidate = Path.Combine(AppContext.BaseDirectory, "database");
        if (Directory.Exists(candidate))
            return candidate;

        // Respaldo durante ejecución directa desde repositorio en desarrollo
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 6 && current is not null; i++)
        {
            var devDb = Path.Combine(current.FullName, "database");
            if (File.Exists(Path.Combine(devDb, MasterScriptFileName)))
                return devDb;

            current = current.Parent;
        }

        return candidate;
    }

    public async Task<Result<DatabaseInitSummary>> InitializeAsync(
        string connectionString,
        string? scriptsRootDirectory = null,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return Result.Fail<DatabaseInitSummary>(ErrorCodes.ValidationError, "La cadena de conexión está vacía.");

        try
        {
            var scriptsRoot = ResolveScriptsRootDirectory(scriptsRootDirectory);
            var targetCsb = new SqlConnectionStringBuilder(connectionString);
            if (targetCsb.ConnectTimeout <= 0 || targetCsb.ConnectTimeout > 15)
                targetCsb.ConnectTimeout = 8;

            var databaseName = string.IsNullOrWhiteSpace(targetCsb.InitialCatalog)
                ? "TakiOneBD"
                : targetCsb.InitialCatalog.Trim();
            targetCsb.InitialCatalog = databaseName;

            var masterCsb = new SqlConnectionStringBuilder(targetCsb.ConnectionString)
            {
                InitialCatalog = "master",
                ConnectTimeout = 8
            };

            progress?.Report($"Conectando a SQL Server ({masterCsb.DataSource})...");

            bool databaseCreated;
            await using (var masterConn = new SqlConnection(masterCsb.ConnectionString))
            {
                await masterConn.OpenAsync(cancellationToken).ConfigureAwait(false);
                var dbExists = await DatabaseExistsAsync(masterConn, databaseName, cancellationToken).ConfigureAwait(false);
                databaseCreated = !dbExists;

                if (databaseCreated)
                {
                    progress?.Report($"Creando base de datos {databaseName}...");
                    await CreateDatabaseAsync(masterConn, databaseName, cancellationToken).ConfigureAwait(false);
                }
            }

            var appliedScripts = new List<string>();
            var migrationsDir = Path.Combine(scriptsRoot, "migrations");
            var availableMigrations = Directory.Exists(migrationsDir)
                ? Directory.GetFiles(migrationsDir, "*.sql").OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToList()
                : new List<string>();

            await using (var dbConn = new SqlConnection(targetCsb.ConnectionString))
            {
                await dbConn.OpenAsync(cancellationToken).ConfigureAwait(false);

                if (databaseCreated)
                {
                    var masterScriptPath = Path.Combine(scriptsRoot, MasterScriptFileName);
                    if (!File.Exists(masterScriptPath))
                    {
                        return Result.Fail<DatabaseInitSummary>(
                            ErrorCodes.NotFound,
                            $"No se encontró el script maestro '{masterScriptPath}' para crear {databaseName}.");
                    }

                    progress?.Report("Ejecutando script maestro TakiOneBD.sql...");
                    var masterSql = await File.ReadAllTextAsync(masterScriptPath, cancellationToken).ConfigureAwait(false);
                    await ExecuteScriptBatchesAsync(dbConn, masterSql, cancellationToken).ConfigureAwait(false);

                    await EnsureSchemaVersionsTableAsync(dbConn, cancellationToken).ConfigureAwait(false);
                    await RecordSchemaVersionAsync(dbConn, MasterScriptFileName, ComputeSha256Hex(masterSql), cancellationToken).ConfigureAwait(false);
                    appliedScripts.Add(MasterScriptFileName);

                    // Las migraciones ya consolidadas en TakiOneBD.sql quedan registradas para evitar re-ejecución
                    foreach (var migFile in availableMigrations)
                    {
                        var fileName = Path.GetFileName(migFile);
                        var content = await File.ReadAllTextAsync(migFile, cancellationToken).ConfigureAwait(false);
                        await RecordSchemaVersionAsync(dbConn, fileName, ComputeSha256Hex(content), cancellationToken).ConfigureAwait(false);
                    }
                }
                else
                {
                    progress?.Report($"Verificando migraciones pendientes en {databaseName}...");
                    await EnsureSchemaVersionsTableAsync(dbConn, cancellationToken).ConfigureAwait(false);

                    var alreadyApplied = await GetAppliedScriptsAsync(dbConn, cancellationToken).ConfigureAwait(false);
                    var pending = ComputePendingMigrations(availableMigrations, alreadyApplied);

                    foreach (var fileName in pending)
                    {
                        var fullPath = Path.Combine(migrationsDir, fileName);
                        progress?.Report($"Aplicando migración {fileName}...");
                        var sql = await File.ReadAllTextAsync(fullPath, cancellationToken).ConfigureAwait(false);
                        await ExecuteScriptBatchesAsync(dbConn, sql, cancellationToken).ConfigureAwait(false);
                        await RecordSchemaVersionAsync(dbConn, fileName, ComputeSha256Hex(sql), cancellationToken).ConfigureAwait(false);
                        appliedScripts.Add(fileName);
                    }
                }
            }

            var efApplied = await ApplyPendingEfMigrationsIfAnyAsync(targetCsb.ConnectionString, progress, cancellationToken).ConfigureAwait(false);
            progress?.Report("Base de datos lista.");

            return Result.Ok(new DatabaseInitSummary(databaseName, databaseCreated, appliedScripts, efApplied));
        }
        catch (Exception ex)
        {
            var detail = ex.GetBaseException().Message;
            return Result.Fail<DatabaseInitSummary>(
                ErrorCodes.ExternalServiceUnavailable,
                $"No se pudo inicializar la base de datos SQL Server: {detail}");
        }
    }

    private static async Task<bool> DatabaseExistsAsync(
        SqlConnection masterConn,
        string databaseName,
        CancellationToken cancellationToken)
    {
        await using var cmd = masterConn.CreateCommand();
        cmd.CommandText = "SELECT DB_ID(@dbName);";
        cmd.Parameters.AddWithValue("@dbName", databaseName);
        var result = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return result is not null && result is not DBNull;
    }

    private static async Task CreateDatabaseAsync(
        SqlConnection masterConn,
        string databaseName,
        CancellationToken cancellationToken)
    {
        var escaped = databaseName.Replace("]", "]]");
        await using var cmd = masterConn.CreateCommand();
        cmd.CommandText = $"IF DB_ID(@dbName) IS NULL CREATE DATABASE [{escaped}];";
        cmd.Parameters.AddWithValue("@dbName", databaseName);
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task EnsureSchemaVersionsTableAsync(
        SqlConnection conn,
        CancellationToken cancellationToken)
    {
        const string sql = """
            IF OBJECT_ID(N'[dbo].[SchemaVersions]', N'U') IS NULL
            BEGIN
                CREATE TABLE [dbo].[SchemaVersions] (
                    [ScriptName] NVARCHAR(260) NOT NULL,
                    [AppliedAtUtc] DATETIME2(0) NOT NULL CONSTRAINT [DF_SchemaVersions_AppliedAtUtc] DEFAULT (SYSUTCDATETIME()),
                    [ChecksumSha256] VARCHAR(64) NULL,
                    CONSTRAINT [PK_SchemaVersions] PRIMARY KEY CLUSTERED ([ScriptName])
                );
            END
            """;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<List<string>> GetAppliedScriptsAsync(
        SqlConnection conn,
        CancellationToken cancellationToken)
    {
        var applied = new List<string>();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT [ScriptName] FROM [dbo].[SchemaVersions];";
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            if (!reader.IsDBNull(0))
                applied.Add(reader.GetString(0));
        }

        return applied;
    }

    private static async Task RecordSchemaVersionAsync(
        SqlConnection conn,
        string scriptName,
        string checksumSha256,
        CancellationToken cancellationToken)
    {
        const string sql = """
            IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaVersions] WHERE [ScriptName] = @name)
            BEGIN
                INSERT INTO [dbo].[SchemaVersions] ([ScriptName], [AppliedAtUtc], [ChecksumSha256])
                VALUES (@name, SYSUTCDATETIME(), @checksum);
            END
            """;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@name", scriptName);
        cmd.Parameters.AddWithValue("@checksum", checksumSha256);
        await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task ExecuteScriptBatchesAsync(
        SqlConnection conn,
        string sqlScript,
        CancellationToken cancellationToken)
    {
        var batches = SqlBatchSplitter.SplitByGo(sqlScript);
        foreach (var batch in batches)
        {
            if (SqlBatchSplitter.IsDatabaseCreationOrSwitchOnlyBatch(batch))
                continue;

            await using var cmd = conn.CreateCommand();
            cmd.CommandTimeout = 120;
            cmd.CommandText = batch;
            await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<int> ApplyPendingEfMigrationsIfAnyAsync(
        string connectionString,
        IProgress<string>? progress,
        CancellationToken cancellationToken)
    {
        var options = new DbContextOptionsBuilder<TakiOneDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        await using var ctx = new TakiOneDbContext(options);
        var pending = (await ctx.Database.GetPendingMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();
        if (pending.Count == 0)
            return 0;

        progress?.Report($"Aplicando {pending.Count} migración(es) de EF Core...");
        await ctx.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        return pending.Count;
    }
}
