namespace TakiOneWUI.Modules.Promotions.DTOs;

public sealed record CondicionPromocionDto(
    string CodigoProducto,
    decimal CantidadRequerida = 1m);
