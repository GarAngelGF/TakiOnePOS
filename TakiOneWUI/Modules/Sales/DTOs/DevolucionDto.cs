namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record ItemDevolucionRequestDto(
    string CodigoProducto,
    decimal Cantidad,
    decimal MontoUnitario,
    bool ReingresaInventario = true);

public sealed record RegistrarDevolucionRequestDto(
    int SucursalId,
    int UsuarioId,
    string TipoDevolucion,
    IReadOnlyList<ItemDevolucionRequestDto> Items,
    string Motivo,
    long? VentaId = null,
    long? PedidoClienteId = null,
    long? CompraId = null,
    long? SesionCajaId = null,
    bool AfectaCajaEfectivo = true);

public sealed record DevolucionDto(
    long DevolucionId,
    int SucursalId,
    long? SesionCajaId,
    string TipoDevolucion,
    long? VentaId,
    long? PedidoClienteId,
    long? CompraId,
    decimal MontoReembolsado,
    bool AfectaCajaEfectivo,
    string Motivo,
    DateTime FechaDevolucionUtc);
