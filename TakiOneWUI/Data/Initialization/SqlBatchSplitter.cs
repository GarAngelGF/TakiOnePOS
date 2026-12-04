using System.Text.RegularExpressions;

namespace TakiOneWUI.Data.Initialization;

/// <summary>
/// Divide scripts T-SQL por lotes delimitados por líneas `GO` y detecta bloques de cambio de base de datos.
/// </summary>
public static partial class SqlBatchSplitter
{
    private static readonly Regex GoLineRegex = GoRegex();
    private static readonly Regex UseDbOnlyRegex = UseDatabaseOnlyRegex();
    private static readonly Regex CreateDbOnlyRegex = CreateDatabaseOnlyRegex();

    public static IReadOnlyList<string> SplitByGo(string? sqlScript)
    {
        if (string.IsNullOrWhiteSpace(sqlScript))
            return Array.Empty<string>();

        var rawBatches = GoLineRegex.Split(sqlScript);
        var result = new List<string>(rawBatches.Length);

        foreach (var raw in rawBatches)
        {
            var trimmed = raw.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                continue;

            if (ContainsExecutableSql(trimmed))
                result.Add(trimmed);
        }

        return result;
    }

    public static bool IsDatabaseCreationOrSwitchOnlyBatch(string batch)
    {
        if (string.IsNullOrWhiteSpace(batch))
            return true;

        var stripped = StripComments(batch).Trim();
        if (string.IsNullOrWhiteSpace(stripped))
            return true;

        return UseDbOnlyRegex.IsMatch(stripped) || CreateDbOnlyRegex.IsMatch(stripped);
    }

    private static bool ContainsExecutableSql(string batch)
    {
        var stripped = StripComments(batch);
        return !string.IsNullOrWhiteSpace(stripped);
    }

    private static string StripComments(string sql)
    {
        var withoutBlockComments = BlockCommentRegex().Replace(sql, " ");
        var withoutLineComments = LineCommentRegex().Replace(withoutBlockComments, string.Empty);
        return withoutLineComments.Trim();
    }

    [GeneratedRegex(@"^\s*GO(?:\s+\d+)?\s*(?:--.*)?$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex GoRegex();

    [GeneratedRegex(@"/\*[\s\S]*?\*/")]
    private static partial Regex BlockCommentRegex();

    [GeneratedRegex(@"--[^\r\n]*")]
    private static partial Regex LineCommentRegex();

    [GeneratedRegex(@"^USE\s+\[?[A-Za-z0-9_]+\]?\s*;?$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex UseDatabaseOnlyRegex();

    [GeneratedRegex(@"^IF\s+DB_ID\s*\([^\)]+\)\s+IS\s+NULL\s+BEGIN\s+CREATE\s+DATABASE\s+\[?[A-Za-z0-9_]+\]?\s*;?\s*END\s*;?$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex CreateDatabaseOnlyRegex();
}
