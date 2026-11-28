namespace TakiOneWUI.Shared.Events;

public sealed record StockBajoEvent(
    int SucursalId,
    string CodigoProducto,
    string NombreProducto,
    decimal StockDisponible,
    decimal StockMinimo,
    string NivelAlerta,
    DateTime OccurredAtUtc) : IDomainEvent;
