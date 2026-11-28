namespace TakiOneWUI.Modules.Reports.DTOs;

public sealed record DesgloseCategoriaCajaDto(
    string NaturalezaCodigo,
    string NaturalezaNombre,
    bool AfectaUtilidadOperativa,
    string CategoriaNombre,
    bool CategoriaActiva,
    int CantidadMovimientos,
    decimal MontoTotalAbsoluto);

public sealed record ResumenCorteHistorialDto(
    long CorteCajaId,
    int CajaId,
    string NombreCaja,
    string UsuarioCierreNombre,
    DateTime FechaInicioPeriodoUtc,
    DateTime FechaCierreUtc,
    decimal TotalVentasEfectivo,
    decimal TotalVentasTarjetaMp,
    decimal TotalVentasTransf,
    decimal TotalGastosOperativos,
    decimal TotalRetirosCaja,
    decimal EfectivoEsperado,
    decimal EfectivoContado,
    decimal DiferenciaCierre,
    int TotalAperturasCajon,
    int AperturasManualesSinVenta,
    string? ObservacionesCierre);

public sealed record ReporteCorteCajaDto(
    long? CorteCajaId,
    int CajaId,
    string NombreCaja,
    string UsuarioCierreNombre,
    DateTime FechaInicioPeriodoUtc,
    DateTime? FechaCierreUtc,
    bool EsPendiente,
    decimal TotalVentasEfectivo,
    decimal TotalVentasTarjetaMp,
    decimal TotalVentasTransf,
    decimal TotalIngresosExtra,
    decimal TotalGastosOperativos,
    decimal TotalRetirosSangrias,
    decimal TotalDevolucionesEfectivo,
    decimal TotalComprasCaja,
    decimal EfectivoEsperado,
    decimal? EfectivoContado,
    decimal? Diferencia,
    string? ObservacionesCierre,
    int TotalAperturasCajon,
    int AperturasManualesSinVenta,
    IReadOnlyList<DesgloseCategoriaCajaDto> DesglosePorCategoria);
