namespace TakiOneWUI.Modules.Inventory.DTOs;

public sealed record ProductoDto(
    string CodigoProducto,
    int NegocioId,
    int DepartamentoId,
    string DepartamentoNombre,
    string Nombre,
    string? Descripcion,
    string TipoCodigoBarras,
    bool CodigoAutogenerado,
    bool EsServicio,
    bool ControlaStock,
    string UnidadMedida,
    decimal CostoCompra,
    decimal PrecioVenta,
    decimal? PrecioVentaSucursal,
    decimal StockActual,
    decimal StockReservado,
    decimal StockDisponible,
    decimal StockMinimo,
    bool Activo);

public sealed record GuardarProductoRequestDto(
    string? CodigoProducto,
    int NegocioId,
    int SucursalId,
    int DepartamentoId,
    string Nombre,
    string? Descripcion,
    string TipoCodigoBarras,
    bool EsServicio,
    bool ControlaStock,
    string UnidadMedida,
    decimal CostoCompra,
    decimal PrecioVenta,
    decimal? PrecioVentaSucursal = null,
    decimal StockInicial = 0m,
    decimal StockMinimo = 0m,
    bool Activo = true,
    int? UsuarioId = null);

public sealed record AjustarStockRequestDto(
    int SucursalId,
    string CodigoProducto,
    int UsuarioId,
    decimal Cantidad,
    bool EsIncremento,
    string Motivo);
