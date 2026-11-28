using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Modules.Promotions.Engine;
using TakiOneWUI.Modules.Promotions.Services;
using Xunit;

namespace TakiOne.Tests.Unit.Promotions;

public sealed class PromotionEngineTests
{
    private readonly EvaluadorPromocionesService _evaluador;

    public PromotionEngineTests()
    {
        _evaluador = new EvaluadorPromocionesService(new IPromotionRule[]
        {
            new PorcentajePromotionStrategy(),
            new MontoFijoPromotionStrategy(),
            new NxMPromotionStrategy(),
            new RegaloCompraPromotionStrategy()
        });
    }

    [Fact]
    public void EvaluarEnMemoria_AppliesPercentageWhenMinimumReached()
    {
        var ahora = DateTime.UtcNow;
        var promo = new PromocionDto(
            1, 1, "25% en compras mayores a $200", null, "PORCENTAJE", "COMPRA_GENERAL",
            ValorDescuento: 25m, null, null, MontoMinimoCompra: 200m, null,
            ahora.AddDays(-1), ahora.AddDays(5), true, 0, null,
            Array.Empty<CondicionPromocionDto>(), Array.Empty<BeneficioPromocionDto>());

        var carrito = new[] { new ItemCarritoEvaluacionDto("P001", 2m, 120m) }; // $240

        var res = _evaluador.EvaluarEnMemoria(new[] { promo }, carrito, ahora);

        Assert.Equal(60.00m, res.TotalDescuentoPromociones);
        Assert.Single(res.PromocionesAplicadas);
    }

    [Fact]
    public void EvaluarEnMemoria_Applies2x1NxMStrategy()
    {
        var ahora = DateTime.UtcNow;
        var promo = new PromocionDto(
            2, 1, "2x1 en Cable", null, "NXM", "PRODUCTOS_ESPECIFICOS",
            null, CantidadCompraNxM: 2, CantidadPagaNxM: 1, null, null,
            ahora.AddDays(-1), ahora.AddDays(5), true, 0, null,
            new[] { new CondicionPromocionDto("CABLE-12", 2m) },
            new[] { new BeneficioPromocionDto("CABLE-12", 1m, false) });

        var carrito = new[] { new ItemCarritoEvaluacionDto("CABLE-12", 5m, 50m) }; // 2 paquetes -> 2 gratis = $100

        var res = _evaluador.EvaluarEnMemoria(new[] { promo }, carrito, ahora);

        Assert.Equal(100.00m, res.TotalDescuentoPromociones);
    }

    [Fact]
    public void EvaluarEnMemoria_AppliesGiftStrategyAndIgnoresExpiredPromotions()
    {
        var ahora = DateTime.UtcNow;
        var regalo = new PromocionDto(
            3, 1, "Regalo cinta aislante", null, "REGALO_COMPRA", "PRODUCTOS_ESPECIFICOS",
            null, null, null, null, null,
            ahora.AddDays(-1), ahora.AddDays(5), true, 0, null,
            new[] { new CondicionPromocionDto("TALADRO", 1m) },
            new[] { new BeneficioPromocionDto("CINTA", 2m, true) });

        var vencida = new PromocionDto(
            4, 1, "Promo vencida", null, "MONTO_FIJO", "COMPRA_GENERAL",
            500m, null, null, null, null,
            ahora.AddDays(-10), ahora.AddDays(-2), true, 0, null,
            Array.Empty<CondicionPromocionDto>(), Array.Empty<BeneficioPromocionDto>());

        var carrito = new[]
        {
            new ItemCarritoEvaluacionDto("TALADRO", 1m, 900m),
            new ItemCarritoEvaluacionDto("CINTA", 2m, 25m)
        };

        var res = _evaluador.EvaluarEnMemoria(new[] { regalo, vencida }, carrito, ahora);

        Assert.Single(res.PromocionesAplicadas);
        Assert.Equal(50.00m, res.TotalDescuentoPromociones);
        Assert.Single(res.RegalosTotales);
        Assert.Equal("CINTA", res.RegalosTotales[0].CodigoProducto);
        Assert.Equal(2m, res.RegalosTotales[0].CantidadRegalo);
    }
}
