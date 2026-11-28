namespace TakiOneWUI.Modules.Promotions.DTOs;

public sealed record ItemCarritoEvaluacionDto(
    string CodigoProducto,
    decimal Cantidad,
    decimal PrecioUnitario);

public sealed record RegaloAplicadoDto(
    int PromocionId,
    string CodigoProducto,
    decimal CantidadRegalo);

public sealed record PromocionAplicadaDto(
    int PromocionId,
    string NombrePromocion,
    string TipoPromocion,
    decimal MontoDescontado,
    IReadOnlyList<RegaloAplicadoDto> Regalos);

public sealed record ResultadoPromocionDto(
    decimal TotalDescuentoPromociones,
    IReadOnlyList<PromocionAplicadaDto> PromocionesAplicadas,
    IReadOnlyList<RegaloAplicadoDto> RegalosTotales);
