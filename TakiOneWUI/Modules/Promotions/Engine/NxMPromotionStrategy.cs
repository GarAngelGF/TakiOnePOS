using TakiOneWUI.Modules.Promotions.DTOs;

namespace TakiOneWUI.Modules.Promotions.Engine;

/// <summary>
/// Estrategia NxM (ej. 2x1, 3x2): por cada N unidades elegibles se descuentan (N - M) unidades.
/// </summary>
public sealed class NxMPromotionStrategy : IPromotionRule
{
    public string TipoPromocion => "NXM";

    public PromocionAplicadaDto? Evaluate(PromocionDto promocion, IReadOnlyList<ItemCarritoEvaluacionDto> items)
    {
        if (!promocion.CantidadCompraNxM.HasValue || !promocion.CantidadPagaNxM.HasValue)
            return null;

        var n = promocion.CantidadCompraNxM.Value;
        var m = promocion.CantidadPagaNxM.Value;
        if (n < 2 || m < 1 || m >= n)
            return null;

        if (!PromotionSpecificationHelper.CumpleRequisitosGenerales(promocion, items))
            return null;

        var codigosElegibles = promocion.Beneficios.Count > 0
            ? promocion.Beneficios.Select(b => b.CodigoProducto).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : promocion.Condiciones.Select(c => c.CodigoProducto).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var itemsElegibles = string.Equals(promocion.Alcance, "COMPRA_GENERAL", StringComparison.OrdinalIgnoreCase)
            ? items
            : items.Where(i => codigosElegibles.Contains(i.CodigoProducto)).ToList();

        if (itemsElegibles.Count == 0)
            return null;

        decimal totalDescuento = 0m;
        var gratisPorPaquete = n - m;

        // Evaluar paquetes enteros por producto (respetando precios unitarios individuales)
        foreach (var grupo in itemsElegibles.GroupBy(i => i.CodigoProducto, StringComparer.OrdinalIgnoreCase))
        {
            var unidadesEnteras = (int)Math.Floor(grupo.Sum(x => x.Cantidad));
            var paquetes = unidadesEnteras / n;
            if (paquetes <= 0)
                continue;

            var precioUnitarioMin = grupo.Min(x => x.PrecioUnitario);
            totalDescuento += paquetes * gratisPorPaquete * precioUnitarioMin;
        }

        totalDescuento = Math.Round(totalDescuento, 2, MidpointRounding.AwayFromZero);

        return totalDescuento > 0m
            ? new PromocionAplicadaDto(promocion.PromocionId, promocion.Nombre, promocion.TipoPromocion, totalDescuento, Array.Empty<RegaloAplicadoDto>())
            : null;
    }
}
