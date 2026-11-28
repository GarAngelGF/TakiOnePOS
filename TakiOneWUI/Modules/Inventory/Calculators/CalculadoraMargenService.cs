using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Inventory.Calculators;

public sealed record MargenCalculadoDto(
    decimal CostoCompra,
    decimal PorcentajeMargen,
    decimal PrecioSugerido,
    decimal UtilidadUnitaria);

/// <summary>
/// Calculadora de márgenes embebida para el alta/edición de productos:
/// sugiere precio de venta con base en el costo y el porcentaje de ganancia del negocio.
/// </summary>
public sealed class CalculadoraMargenService
{
    private readonly IDbContextFactory<TakiOneDbContext>? _dbFactory;

    public CalculadoraMargenService(IDbContextFactory<TakiOneDbContext>? dbFactory = null)
    {
        _dbFactory = dbFactory;
    }

    public Result<MargenCalculadoDto> CalcularPrecioSugerido(decimal costoCompra, decimal porcentajeMargen)
    {
        if (costoCompra < 0m)
            return Result.Fail<MargenCalculadoDto>(ErrorCodes.ValidationError, "El costo de compra no puede ser negativo.");

        if (porcentajeMargen < 0m || porcentajeMargen > 1000m)
            return Result.Fail<MargenCalculadoDto>(ErrorCodes.ValidationError, "El porcentaje de ganancia debe estar entre 0% y 1000%.");

        var precioSugerido = Math.Round(costoCompra * (1m + (porcentajeMargen / 100m)), 2, MidpointRounding.AwayFromZero);
        var utilidad = Math.Round(precioSugerido - costoCompra, 2, MidpointRounding.AwayFromZero);

        return Result.Ok(new MargenCalculadoDto(costoCompra, porcentajeMargen, precioSugerido, utilidad));
    }

    public decimal CalcularMargenRealPorcentaje(decimal costoCompra, decimal precioVenta)
    {
        if (costoCompra <= 0m)
            return precioVenta > 0m ? 100m : 0m;

        return Math.Round(((precioVenta - costoCompra) / costoCompra) * 100m, 2, MidpointRounding.AwayFromZero);
    }

    public decimal CalcularUtilidadUnitaria(decimal costoCompra, decimal precioVenta) =>
        Math.Round(precioVenta - costoCompra, 2, MidpointRounding.AwayFromZero);

    public async Task<Result<decimal>> ObtenerMargenDefaultNegocioAsync(
        int negocioId,
        CancellationToken cancellationToken = default)
    {
        if (_dbFactory is null)
            return Result.Ok(30.00m);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var margen = await db.Negocios
            .AsNoTracking()
            .Where(n => n.NegocioId == negocioId)
            .Select(n => (decimal?)n.MargenGananciaDefault)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!margen.HasValue)
            return Result.Fail<decimal>(ErrorCodes.NotFound, "Negocio no encontrado.");

        return Result.Ok(margen.Value);
    }
}
