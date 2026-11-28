using TakiOneWUI.Modules.Promotions.DTOs;

namespace TakiOneWUI.Modules.Promotions.Engine;

/// <summary>
/// Estrategia de producto de regalo o bonificación al cumplir la compra condición.
/// </summary>
public sealed class RegaloCompraPromotionStrategy : IPromotionRule
{
    public string TipoPromocion => "REGALO_COMPRA";

    public PromocionAplicadaDto? Evaluate(PromocionDto promocion, IReadOnlyList<ItemCarritoEvaluacionDto> items)
    {
        if (promocion.Beneficios.Count == 0)
            return null;

        if (!PromotionSpecificationHelper.CumpleRequisitosGenerales(promocion, items))
            return null;

        // Calcular cuántas veces se cumplió la condición (multiplicador mínimo)
        var multiplicador = 1;
        if (promocion.Condiciones.Count > 0)
        {
            var porProducto = items
                .GroupBy(i => i.CodigoProducto, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Cantidad), StringComparer.OrdinalIgnoreCase);

            multiplicador = promocion.Condiciones
                .Select(c => (int)Math.Floor(porProducto[c.CodigoProducto] / c.CantidadRequerida))
                .Min();
        }

        if (multiplicador <= 0)
            return null;

        var regalos = new List<RegaloAplicadoDto>();
        decimal descuentoEnCarrito = 0m;

        foreach (var beneficio in promocion.Beneficios)
        {
            var cantidadRegalo = beneficio.CantidadBeneficio * multiplicador;
            regalos.Add(new RegaloAplicadoDto(promocion.PromocionId, beneficio.CodigoProducto, cantidadRegalo));

            // Si el producto de regalo ya está en el carrito, descontar su importe correspondiente
            var enCarrito = items.FirstOrDefault(i =>
                string.Equals(i.CodigoProducto, beneficio.CodigoProducto, StringComparison.OrdinalIgnoreCase));

            if (enCarrito is not null)
            {
                var unidadesBonificadas = Math.Min(enCarrito.Cantidad, cantidadRegalo);
                descuentoEnCarrito += unidadesBonificadas * enCarrito.PrecioUnitario;
            }
        }

        descuentoEnCarrito = Math.Round(descuentoEnCarrito, 2, MidpointRounding.AwayFromZero);
        return new PromocionAplicadaDto(promocion.PromocionId, promocion.Nombre, promocion.TipoPromocion, descuentoEnCarrito, regalos);
    }
}
