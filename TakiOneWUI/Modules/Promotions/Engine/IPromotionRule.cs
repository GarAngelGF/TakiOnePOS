using TakiOneWUI.Modules.Promotions.DTOs;

namespace TakiOneWUI.Modules.Promotions.Engine;

public interface IPromotionRule
{
    string TipoPromocion { get; }

    PromocionAplicadaDto? Evaluate(PromocionDto promocion, IReadOnlyList<ItemCarritoEvaluacionDto> items);
}

internal static class PromotionSpecificationHelper
{
    public static bool CumpleRequisitosGenerales(PromocionDto promo, IReadOnlyList<ItemCarritoEvaluacionDto> items)
    {
        if (items.Count == 0)
            return false;

        var subtotalTotal = items.Sum(i => i.Cantidad * i.PrecioUnitario);
        var cantidadTotal = items.Sum(i => i.Cantidad);

        if (promo.MontoMinimoCompra.HasValue && subtotalTotal < promo.MontoMinimoCompra.Value)
            return false;

        if (promo.CantidadMinimaCompra.HasValue && cantidadTotal < promo.CantidadMinimaCompra.Value)
            return false;

        if (promo.Condiciones.Count > 0)
        {
            var porProducto = items
                .GroupBy(i => i.CodigoProducto, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Cantidad), StringComparer.OrdinalIgnoreCase);

            foreach (var cond in promo.Condiciones)
            {
                if (!porProducto.TryGetValue(cond.CodigoProducto, out var cant) || cant < cond.CantidadRequerida)
                    return false;
            }
        }

        return true;
    }

    public static decimal CalcularSubtotalElegible(PromocionDto promo, IReadOnlyList<ItemCarritoEvaluacionDto> items)
    {
        if (string.Equals(promo.Alcance, "COMPRA_GENERAL", StringComparison.OrdinalIgnoreCase))
            return items.Sum(i => i.Cantidad * i.PrecioUnitario);

        var codigosElegibles = promo.Beneficios.Count > 0
            ? promo.Beneficios.Select(b => b.CodigoProducto).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : promo.Condiciones.Select(c => c.CodigoProducto).ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (codigosElegibles.Count == 0)
            return 0m;

        return items
            .Where(i => codigosElegibles.Contains(i.CodigoProducto))
            .Sum(i => i.Cantidad * i.PrecioUnitario);
    }
}
