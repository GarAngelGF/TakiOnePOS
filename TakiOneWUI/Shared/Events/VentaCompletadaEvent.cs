namespace TakiOneWUI.Shared.Events;

public sealed record VentaCompletadaEvent(
    long VentaId,
    int SucursalId,
    long SesionCajaId,
    string FolioVenta,
    decimal TotalVenta,
    string MetodoPagoPrincipal,
    DateTime OccurredAtUtc) : IDomainEvent;
