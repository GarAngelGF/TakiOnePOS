using System.Reflection;
using System.Xml.Linq;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.Platform.Updates;

/// <summary>
/// Verificador de actualizaciones desatendidas compatible con manifiestos MSIX .appinstaller.
/// </summary>
public sealed class AutoUpdateService : IAutoUpdateService
{
    private readonly HttpClient _httpClient;

    public AutoUpdateService(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<Result<UpdateCheckResult>> VerificarActualizacionAsync(
        string? manifestUrl = null,
        CancellationToken cancellationToken = default)
    {
        var versionActual = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0.0";

        if (string.IsNullOrWhiteSpace(manifestUrl))
        {
            return Result.Ok(new UpdateCheckResult(
                HayActualizacionDisponible: false,
                VersionActual: versionActual,
                VersionDisponible: versionActual,
                UrlDescarga: null,
                Notas: "Sin canal de actualización configurado."));
        }

        try
        {
            var xmlContent = await _httpClient.GetStringAsync(manifestUrl, cancellationToken).ConfigureAwait(false);
            var doc = XDocument.Parse(xmlContent);
            var versionRemota = doc.Root?.Attribute("Version")?.Value;
            var mainPackageUri = doc.Root?.Descendants().FirstOrDefault(e => e.Name.LocalName == "MainPackage")?.Attribute("Uri")?.Value;

            var hayUpdate = Version.TryParse(versionActual, out var vAct)
                            && Version.TryParse(versionRemota, out var vRem)
                            && vRem > vAct;

            return Result.Ok(new UpdateCheckResult(
                hayUpdate,
                versionActual,
                versionRemota ?? versionActual,
                mainPackageUri ?? manifestUrl,
                hayUpdate ? "Nueva versión disponible para instalar." : "La aplicación está actualizada."));
        }
        catch (Exception ex)
        {
            return Result.Fail<UpdateCheckResult>(
                ErrorCodes.ExternalServiceUnavailable,
                $"No se pudo comprobar actualizaciones (modo offline): {ex.Message}");
        }
    }
}
