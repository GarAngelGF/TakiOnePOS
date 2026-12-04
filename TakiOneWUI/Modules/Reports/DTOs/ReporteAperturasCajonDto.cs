namespace TakiOneWUI.Modules.Reports.DTOs;

public sealed record LineaAperturaCajonDto(
    long AperturaCajonId,
    int CajaId,
    string NombreCaja,
    long? CorteCajaId,
    int UsuarioId,
    string UsuarioNombre,
    string MotivoApertura,
    string MotivoLegible,
    string? ReferenciaTipo,
    long? ReferenciaId,
    string? Observacion,
    DateTime FechaHoraUtc);

public sealed record ReporteAperturasCajonDto(
    DateTime DesdeUtc,
    DateTime HastaUtc,
    bool SoloManualesSinVenta,
    int TotalAperturas,
    int AperturasManualesSinVenta,
    IReadOnlyList<LineaAperturaCajonDto> Lineas);
