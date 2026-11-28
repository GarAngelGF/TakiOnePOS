using TakiOneWUI.Infrastructure.Hardware.Barcodes;
using TakiOneWUI.Modules.Inventory.Calculators;
using Xunit;

namespace TakiOne.Tests.Unit.Inventory;

public sealed class CalculadoraMargenTests
{
    private readonly CalculadoraMargenService _calc = new();
    private readonly GeneradorCodigoBarrasService _barcodes = new();

    [Fact]
    public void CalcularPrecioSugerido_ComputesExactPriceAndProfit()
    {
        var res = _calc.CalcularPrecioSugerido(100m, 35m);

        Assert.True(res.IsSuccess);
        Assert.Equal(135.00m, res.Value!.PrecioSugerido);
        Assert.Equal(35.00m, res.Value.UtilidadUnitaria);
        Assert.Equal(35.00m, _calc.CalcularMargenRealPorcentaje(100m, 135m));
    }

    [Fact]
    public void CalcularPrecioSugerido_RejectsNegativeCostAndInvalidMargin()
    {
        Assert.True(_calc.CalcularPrecioSugerido(-1m, 30m).IsFailure);
        Assert.True(_calc.CalcularPrecioSugerido(50m, -5m).IsFailure);
        Assert.True(_calc.CalcularPrecioSugerido(50m, 1500m).IsFailure);
    }

    [Fact]
    public void GeneradorCodigoBarras_GeneratesValidEan13AndSvg()
    {
        var ean13 = _barcodes.GenerarCodigoEan13("200");

        Assert.Equal(13, ean13.Length);
        Assert.StartsWith("200", ean13);
        Assert.True(_barcodes.ValidarEan13(ean13));
        Assert.False(_barcodes.ValidarEan13("2000000000009")); // dígito inválido

        var svg = _barcodes.GenerarConSvg(ean13, "EAN13");
        Assert.Contains("<svg", svg.SvgMarkup);
        Assert.Contains(ean13, svg.SvgMarkup);
    }
}
