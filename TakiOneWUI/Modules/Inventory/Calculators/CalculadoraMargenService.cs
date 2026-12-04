using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Inventory.Calculators;

public sealed record MargenCalculadoDto(
    decimal CostoCompra,
    decimal PorcentajeMargen,
    decimal PrecioSugerido,
    decimal UtilidadUnitaria,
    decimal PrecioSinRedondear = 0m,
    string ModoRedondeoAplicado = EstadosConstants.ModoRedondeoPrecio.SinRedondeo);

/// <summary>
/// Calculadora de márgenes y reglas de redondeo de precios para el catálogo de productos:
/// 1) RedondeoEntero30: centavos >= .30 suben al entero siguiente; < .30 bajan al entero actual.
/// 2) RedondeoMedio50: (.01-.49) -> .50; (.51-.99) -> entero siguiente; (.00 y .50) se conservan.
/// 3) SinRedondeo: conserva 2 decimales exactos.
/// </summary>
public sealed class CalculadoraMargenService
{
    private readonly IDbContextFactory<TakiOneDbContext>? _dbFactory;

    public CalculadoraMargenService(IDbContextFactory<TakiOneDbContext>? dbFactory = null)
    {
        _dbFactory = dbFactory;
    }

    public static decimal AplicarRedondeoPrecio(decimal precio, string? modoRedondeoPrecio)
    {
        var baseRedondeado = Math.Round(precio, 2, MidpointRounding.AwayFromZero);
        if (baseRedondeado <= 0m)
            return Math.Max(0m, baseRedondeado);

        var modo = modoRedondeoPrecio?.Trim();
        var entero = Math.Floor(baseRedondeado);
        var centavos = baseRedondeado - entero;

        if (string.Equals(modo, EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30, StringComparison.OrdinalIgnoreCase))
        {
            return centavos >= 0.30m
                ? Math.Ceiling(baseRedondeado)
                : entero;
        }

        if (string.Equals(modo, EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50, StringComparison.OrdinalIgnoreCase))
        {
            if (centavos == 0.00m || centavos == 0.50m)
                return baseRedondeado;

            return centavos < 0.50m
                ? entero + 0.50m
                : Math.Ceiling(baseRedondeado);
        }

        return baseRedondeado;
    }

    public static string ObtenerDescripcionModoRedondeo(string? modo) =>
        modo?.Trim() switch
        {
            EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30 => "Redondear desde .30 al entero siguiente",
            EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50 => "Redondear a .50 o entero siguiente",
            _ => "No redondear (precio exacto a 2 decimales)"
        };

    public Result<MargenCalculadoDto> CalcularPrecioSugerido(
        decimal costoCompra,
        decimal porcentajeMargen,
        string? modoRedondeoPrecio = null)
    {
        if (costoCompra < 0m)
            return Result.Fail<MargenCalculadoDto>(ErrorCodes.ValidationError, "El costo de compra no puede ser negativo.");

        if (porcentajeMargen < 0m || porcentajeMargen > 1000m)
            return Result.Fail<MargenCalculadoDto>(ErrorCodes.ValidationError, "El porcentaje de ganancia debe estar entre 0% y 1000%.");

        var modoNorm = string.IsNullOrWhiteSpace(modoRedondeoPrecio)
            ? EstadosConstants.ModoRedondeoPrecio.SinRedondeo
            : modoRedondeoPrecio.Trim();

        var precioExacto = Math.Round(costoCompra * (1m + (porcentajeMargen / 100m)), 2, MidpointRounding.AwayFromZero);
        var precioSugerido = AplicarRedondeoPrecio(precioExacto, modoNorm);
        var utilidad = Math.Round(precioSugerido - costoCompra, 2, MidpointRounding.AwayFromZero);

        return Result.Ok(new MargenCalculadoDto(
            costoCompra,
            porcentajeMargen,
            precioSugerido,
            utilidad,
            precioExacto,
            modoNorm));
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

    public async Task<Result<(decimal MargenDefault, string ModoRedondeoPrecio)>> ObtenerConfigPrecioNegocioAsync(
        int negocioId,
        CancellationToken cancellationToken = default)
    {
        if (_dbFactory is null)
            return Result.Ok((30.00m, EstadosConstants.ModoRedondeoPrecio.SinRedondeo));

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var data = await db.Negocios
            .AsNoTracking()
            .Where(n => n.NegocioId == negocioId)
            .Select(n => new { n.MargenGananciaDefault, n.ModoRedondeoPrecio })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (data is null)
            return Result.Fail<(decimal, string)>(ErrorCodes.NotFound, "Negocio no encontrado.");

        return Result.Ok((data.MargenGananciaDefault, data.ModoRedondeoPrecio));
    }
}
