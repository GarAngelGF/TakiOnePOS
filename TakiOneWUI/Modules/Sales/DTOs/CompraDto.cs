namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record ItemCompraRequestDto(
    string CodigoProducto,
    decimal Cantidad,
    decimal CostoUnitario);

public sealed record RegistrarCompraRequestDto(
    int SucursalId,
    int ProveedorId,
    int UsuarioId,
    IReadOnlyList<ItemCompraRequestDto> Items,
    long? OrdenCompraId = null,
    long? SesionCajaId = null,
    bool PagadaDesdeCaja = false,
    string? FolioDocumento = null,
    string? Notas = null);

public sealed record CompraDto(
    long CompraId,
    int SucursalId,
    int ProveedorId,
    string ProveedorNombre,
    long? OrdenCompraId,
    long? SesionCajaId,
    string? FolioDocumento,
    decimal TotalCompra,
    bool PagadaDesdeCaja,
    string Estado,
    DateTime FechaCompraUtc,
    string? Notas);
