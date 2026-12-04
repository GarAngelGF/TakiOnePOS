using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Shared.Abstractions;

public sealed record PrinterSettings(
    string ImpresoraModo,
    string? ImpresoraNombre,
    string? ImpresoraPuertoOIp,
    short AnchoPapelMm = 80,
    string ComandoAbrirCajonHex = "1B700019FA",
    byte[]? LogoRaster = null);

public interface IPrinterService
{
    IReadOnlyList<string> ListarImpresorasInstaladas();

    Task<Result> ImprimirTextoAsync(
        string contenido,
        PrinterSettings settings,
        bool abrirCajon = false,
        CancellationToken cancellationToken = default);

    Task<Result> ImprimirRawAsync(
        byte[] payload,
        PrinterSettings settings,
        CancellationToken cancellationToken = default);

    Task<Result> AbrirCajonAsync(
        PrinterSettings settings,
        CancellationToken cancellationToken = default);
}
