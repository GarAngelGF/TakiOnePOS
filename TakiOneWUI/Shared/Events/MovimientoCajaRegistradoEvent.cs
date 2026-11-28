namespace TakiOneWUI.Shared.Events;

public sealed record MovimientoCajaRegistradoEvent(
    long MovimientoCajaId,
    int CajaId,
    string NaturalezaCodigo,
    decimal MontoNeto,
    decimal SaldoPosterior,
    DateTime OccurredAtUtc) : IDomainEvent;
