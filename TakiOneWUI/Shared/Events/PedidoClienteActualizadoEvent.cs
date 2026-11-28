namespace TakiOneWUI.Shared.Events;

public sealed record PedidoClienteActualizadoEvent(
    long PedidoClienteId,
    int SucursalId,
    string FolioPedido,
    string EstadoActual,
    decimal SaldoPendiente,
    DateTime OccurredAtUtc) : IDomainEvent;
