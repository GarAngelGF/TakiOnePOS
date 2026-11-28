namespace TakiOneWUI.Modules.Reports.DTOs;

public sealed record LineaReporteVentaDto(
    string ModalidadVenta,
    DateOnly? FechaUtc,
    long DocumentoId,
    string Folio,
    string Estado,
    decimal IngresoVenta,
    decimal CostoTotal,
    decimal GananciaBruta);

public sealed record ResumenModalidadVentaDto(
    string Modalidad,
    int CantidadDocumentos,
    decimal TotalIngresos,
    decimal TotalCostos,
    decimal GananciaBruta);

public sealed record VentaPorProductoDto(
    string CodigoProducto,
    string ProductoNombre,
    string DepartamentoNombre,
    decimal CantidadVendida,
    decimal IngresoTotal,
    decimal CostoTotal,
    decimal UtilidadBruta);

/// <summary>
/// Reporte de ventas con separación contable estricta entre Mostrador y Pedidos con Anticipo.
/// </summary>
public sealed record ReporteVentasSeparadoDto(
    int SucursalId,
    DateOnly Desde,
    DateOnly Hasta,
    ResumenModalidadVentaDto VentasMostrador,
    ResumenModalidadVentaDto PedidosConAnticipo,
    decimal IngresoTotalCombinado,
    decimal GananciaBrutaCombinada,
    IReadOnlyList<LineaReporteVentaDto> DetalleMostrador,
    IReadOnlyList<LineaReporteVentaDto> DetallePedidosAnticipo);
