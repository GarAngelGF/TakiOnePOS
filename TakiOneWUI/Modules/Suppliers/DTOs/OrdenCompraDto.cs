namespace TakiOneWUI.Modules.Suppliers.DTOs;

public sealed record DetalleOrdenCompraDto(
    string CodigoProducto,
    string ProductoNombre,
    decimal CantidadSolicitada,
    decimal CostoUnitarioEstimado,
    decimal SubtotalEstimado);

public sealed record OrdenCompraDto(
    long OrdenCompraId,
    int SucursalId,
    int ProveedorId,
    string ProveedorNombre,
    int UsuarioId,
    string FolioOrden,
    DateTime FechaEmisionUtc,
    DateOnly? FechaEstimadaEntrega,
    string Estado,
    string? Observaciones,
    decimal TotalEstimado,
    IReadOnlyList<DetalleOrdenCompraDto> Detalles);

public sealed record ItemOrdenCompraRequestDto(
    string CodigoProducto,
    decimal CantidadSolicitada,
    decimal CostoUnitarioEstimado);

public sealed record CrearOrdenCompraRequestDto(
    int SucursalId,
    int ProveedorId,
    int UsuarioId,
    DateOnly? FechaEstimadaEntrega,
    string? Observaciones,
    IReadOnlyList<ItemOrdenCompraRequestDto> Items);
