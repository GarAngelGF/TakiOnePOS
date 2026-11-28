namespace TakiOneWUI.Modules.Promotions.DTOs;

public sealed record BeneficioPromocionDto(
    string CodigoProducto,
    decimal CantidadBeneficio = 1m,
    bool EsRegalo = false);
