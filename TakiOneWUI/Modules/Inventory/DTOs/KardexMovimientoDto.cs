namespace TakiOneWUI.Modules.Inventory.DTOs;

public sealed record KardexMovimientoDto(
    long KardexId,
    int SucursalId,
    string CodigoProducto,
    string ProductoNombre,
    int UsuarioId,
    string UsuarioNombre,
    string TipoMovimiento,
    decimal Cantidad,
    decimal StockActualPrevio,
    decimal StockActualPosterior,
    decimal StockReservadoPrevio,
    decimal StockReservadoPosterior,
    string ReferenciaTipo,
    long? ReferenciaId,
    string? Motivo,
    DateTime FechaHoraUtc);
