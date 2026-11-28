namespace TakiOneWUI.Shared.Events;

public sealed record MovimientoCajaRegistradoEvent(
    long MovimientoCajaId,
    long SesionCajaId,
    string NaturalezaCodigo,
    decimal MontoNeto,
    decimal SaldoPosterior,
    DateTime OccurredAtUtc) : IDomainEvent;
