using TakiOneWUI.Modules.Promotions.DTOs;

namespace TakiOneWUI.Modules.Promotions.Engine;

public sealed class PorcentajePromotionStrategy : IPromotionRule
{
    public string TipoPromocion => "PORCENTAJE";

    public PromocionAplicadaDto? Evaluate(PromocionDto promocion, IReadOnlyList<ItemCarritoEvaluacionDto> items)
    {
        if (!promocion.ValorDescuento.HasValue || promocion.ValorDescuento.Value <= 0m)
            return null;

        if (!PromotionSpecificationHelper.CumpleRequisitosGenerales(promocion, items))
            return null;

        var subtotalElegible = PromotionSpecificationHelper.CalcularSubtotalElegible(promocion, items);
        if (subtotalElegible <= 0m)
            return null;

        var descuento = Math.Round(subtotalElegible * (promocion.ValorDescuento.Value / 100m), 2, MidpointRounding.AwayFromZero);
        descuento = Math.Min(descuento, subtotalElegible);

        return descuento > 0m
            ? new PromocionAplicadaDto(promocion.PromocionId, promocion.Nombre, promocion.TipoPromocion, descuento, Array.Empty<RegaloAplicadoDto>())
            : null;
    }
}
