using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Modules.Promotions.Engine;

namespace TakiOneWUI.Modules.Promotions.Services;

/// <summary>
/// Evalúa promociones vigentes sobre un carrito utilizando las estrategias IPromotionRule registradas.
/// </summary>
public sealed class EvaluadorPromocionesService
{
    private readonly IDbContextFactory<TakiOneDbContext>? _dbFactory;
    private readonly Dictionary<string, IPromotionRule> _rules;

    public EvaluadorPromocionesService(
        IEnumerable<IPromotionRule> rules,
        IDbContextFactory<TakiOneDbContext>? dbFactory = null)
    {
        _dbFactory = dbFactory;
        _rules = rules.ToDictionary(r => r.TipoPromocion, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Evaluación pura en memoria (ideal para pruebas unitarias y vista previa en el carrito).
    /// </summary>
    public ResultadoPromocionDto EvaluarEnMemoria(
        IReadOnlyList<PromocionDto> promociones,
        IReadOnlyList<ItemCarritoEvaluacionDto> items,
        DateTime? fechaReferenciaUtc = null)
    {
        if (items.Count == 0 || promociones.Count == 0)
        {
            return new ResultadoPromocionDto(0m, Array.Empty<PromocionAplicadaDto>(), Array.Empty<RegaloAplicadoDto>());
        }

        var fecha = fechaReferenciaUtc ?? DateTime.UtcNow;
        var subtotalCarrito = items.Sum(i => i.Cantidad * i.PrecioUnitario);

        var aplicadas = new List<PromocionAplicadaDto>();
        var regalos = new List<RegaloAplicadoDto>();
        decimal acumulado = 0m;

        foreach (var promo in promociones)
        {
            if (!promo.Activa || promo.FechaInicio > fecha || (promo.FechaFin.HasValue && promo.FechaFin.Value < fecha))
                continue;

            if (!_rules.TryGetValue(promo.TipoPromocion, out var rule))
                continue;

            var eval = rule.Evaluate(promo, items);
            if (eval is null)
                continue;

            var restante = Math.Max(0m, subtotalCarrito - acumulado);
            var descuentoAjustado = Math.Min(eval.MontoDescontado, restante);

            if (descuentoAjustado <= 0m && eval.Regalos.Count == 0)
                continue;

            var finalAplicada = eval with { MontoDescontado = descuentoAjustado };
            aplicadas.Add(finalAplicada);
            regalos.AddRange(finalAplicada.Regalos);
            acumulado += descuentoAjustado;
        }

        return new ResultadoPromocionDto(
            Math.Round(acumulado, 2, MidpointRounding.AwayFromZero),
            aplicadas,
            regalos);
    }

    /// <summary>
    /// Carga promociones vigentes del negocio desde TakiOneBD y las evalúa sobre el carrito actual.
    /// </summary>
    public async Task<ResultadoPromocionDto> EvaluarCarritoAsync(
        int negocioId,
        IReadOnlyList<ItemCarritoEvaluacionDto> items,
        CancellationToken cancellationToken = default)
    {
        if (_dbFactory is null || items.Count == 0)
            return new ResultadoPromocionDto(0m, Array.Empty<PromocionAplicadaDto>(), Array.Empty<RegaloAplicadoDto>());

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var ahora = DateTime.UtcNow;

        var activas = await db.Promociones
            .AsNoTracking()
            .Include(p => p.PromocionProductosCondicion)
            .Include(p => p.PromocionProductosBeneficio)
            .Where(p => p.NegocioId == negocioId && p.Activa && p.FechaInicio <= ahora && (p.FechaFin == null || p.FechaFin >= ahora))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var dtos = activas.Select(PromocionService.MapDto).ToList();
        return EvaluarEnMemoria(dtos, items, ahora);
    }
}
