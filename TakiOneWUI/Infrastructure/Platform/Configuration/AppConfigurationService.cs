using System.Text.Json;
using TakiOneWUI.Infrastructure.MercadoPago.Gateway;

namespace TakiOneWUI.Infrastructure.Platform.Configuration;

public sealed record TakiOneAppSettings(
    string ConnectionString,
    MercadoPagoGatewayOptions GatewayOptions,
    string ConfigFilePath,
    string ConfigDirectory);

/// <summary>
/// Administra la configuración persistente del usuario en %LocalAppData%\TakiOne\appsettings.json,
/// copiando la plantilla base solo si no existe para sobrevivir actualizaciones del instalador.
/// </summary>
public sealed class AppConfigurationService
{
    public const string AppDataFolderName = "TakiOne";
    public const string DefaultLocalDbConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;";

    private readonly string _configDirectory;
    private readonly string _baseDirectory;

    public AppConfigurationService(string? configDirectory = null, string? baseDirectory = null)
    {
        _configDirectory = string.IsNullOrWhiteSpace(configDirectory)
            ? GetDefaultUserAppDataDirectory()
            : Path.GetFullPath(configDirectory);

        _baseDirectory = string.IsNullOrWhiteSpace(baseDirectory)
            ? AppContext.BaseDirectory
            : Path.GetFullPath(baseDirectory);
    }

    public string ConfigDirectory => _configDirectory;

    public string UserConfigFilePath => Path.Combine(_configDirectory, "appsettings.json");

    public string BaseConfigFilePath => Path.Combine(_baseDirectory, "appsettings.json");

    public static string GetDefaultUserAppDataDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var root = string.IsNullOrWhiteSpace(localAppData) ? AppContext.BaseDirectory : localAppData;
        return Path.Combine(root, AppDataFolderName);
    }

    /// <summary>
    /// Garantiza que %LocalAppData%\TakiOne\appsettings.json exista sin sobrescribir configuraciones previas.
    /// </summary>
    public string EnsureUserConfigurationExists()
    {
        Directory.CreateDirectory(_configDirectory);

        if (File.Exists(UserConfigFilePath))
            return UserConfigFilePath;

        if (File.Exists(BaseConfigFilePath))
        {
            File.Copy(BaseConfigFilePath, UserConfigFilePath, overwrite: false);
            return UserConfigFilePath;
        }

        var defaultJson = $$"""
            {
              "ConnectionStrings": {
                "DefaultConnection": "{{DefaultLocalDbConnectionString.Replace("\\", "\\\\")}}",
                "TakiOneBD": "{{DefaultLocalDbConnectionString.Replace("\\", "\\\\")}}"
              },
              "MercadoPagoGateway": {
                "BaseUrl": "https://localhost:7145",
                "GatewayApiKey": ""
              }
            }
            """;
        File.WriteAllText(UserConfigFilePath, defaultJson);
        return UserConfigFilePath;
    }

    public TakiOneAppSettings LoadSettings()
    {
        var userConfigPath = EnsureUserConfigurationExists();
        var connectionString = DefaultLocalDbConnectionString;
        var baseUrl = "https://localhost:7145";
        string? apiKey = null;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(userConfigPath));
            if (doc.RootElement.TryGetProperty("ConnectionStrings", out var csSection))
            {
                if (csSection.TryGetProperty("DefaultConnection", out var defaultConn) &&
                    !string.IsNullOrWhiteSpace(defaultConn.GetString()))
                {
                    connectionString = defaultConn.GetString()!;
                }
                else if (csSection.TryGetProperty("TakiOneBD", out var takiConn) &&
                    !string.IsNullOrWhiteSpace(takiConn.GetString()))
                {
                    connectionString = takiConn.GetString()!;
                }
            }

            if (doc.RootElement.TryGetProperty("MercadoPagoGateway", out var mpSection))
            {
                if (mpSection.TryGetProperty("BaseUrl", out var urlVal) && !string.IsNullOrWhiteSpace(urlVal.GetString()))
                    baseUrl = urlVal.GetString()!;

                if (mpSection.TryGetProperty("GatewayApiKey", out var keyVal) && !string.IsNullOrWhiteSpace(keyVal.GetString()))
                    apiKey = keyVal.GetString();
            }
        }
        catch
        {
            // Degradación segura si el archivo fue editado con formato inválido
        }

        return new TakiOneAppSettings(
            connectionString,
            new MercadoPagoGatewayOptions(baseUrl, apiKey),
            userConfigPath,
            _configDirectory);
    }
}
