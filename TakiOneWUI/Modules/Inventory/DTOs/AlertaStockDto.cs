namespace TakiOneWUI.Modules.Inventory.DTOs;

public sealed record AlertaStockDto(
    int SucursalId,
    string CodigoProducto,
    string ProductoNombre,
    string DepartamentoNombre,
    decimal StockActual,
    decimal StockReservado,
    decimal StockDisponible,
    decimal StockMinimo,
    string NivelAlerta);
