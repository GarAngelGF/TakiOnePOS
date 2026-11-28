namespace TakiOneWUI.Modules.Reports.DTOs;

public sealed record LineaReporteStockDto(
    string CodigoProducto,
    string ProductoNombre,
    string DepartamentoNombre,
    decimal StockActual,
    decimal StockReservado,
    decimal StockDisponible,
    decimal StockMinimo,
    decimal CostoCompra,
    decimal PrecioVenta,
    decimal ValorCostoInventario,
    string NivelAlerta);

public sealed record ReporteStockDto(
    int SucursalId,
    int TotalProductosTangibles,
    int ProductosAgotados,
    int ProductosStockBajo,
    decimal ValorTotalCostoInventario,
    IReadOnlyList<LineaReporteStockDto> Lineas);
