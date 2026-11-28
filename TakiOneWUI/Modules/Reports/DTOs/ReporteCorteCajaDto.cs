namespace TakiOneWUI.Modules.Reports.DTOs;

public sealed record DesgloseCategoriaCajaDto(
    string NaturalezaCodigo,
    string NaturalezaNombre,
    bool AfectaUtilidadOperativa,
    string CategoriaNombre,
    bool CategoriaActiva,
    int CantidadMovimientos,
    decimal MontoTotalAbsoluto);

public sealed record ReporteCorteCajaDto(
    long SesionCajaId,
    string NombreCaja,
    DateTime FechaAperturaUtc,
    DateTime? FechaCierreUtc,
    string Estado,
    decimal FondoInicial,
    decimal TotalVentasEfectivo,
    decimal TotalAbonosPedidosEfectivo,
    decimal TotalIngresosExtra,
    decimal TotalGastosOperativos,
    decimal TotalRetirosSangrias,
    decimal TotalDevolucionesEfectivo,
    decimal TotalComprasCaja,
    decimal EfectivoEsperado,
    decimal? EfectivoContado,
    decimal? Diferencia,
    int TotalAperturasCajon,
    int AperturasManualesSinVenta,
    IReadOnlyList<DesgloseCategoriaCajaDto> DesglosePorCategoria);
