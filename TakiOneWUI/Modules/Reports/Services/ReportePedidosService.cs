using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Services;

public sealed class ReportePedidosService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public ReportePedidosService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<ReportePedidosDto>> GenerarAsync(
        int sucursalId,
        DateTime? desdeUtc = null,
        DateTime? hastaUtc = null,
        string? estado = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.VwPedidosClientesResumen
            .AsNoTracking()
            .Where(v => v.SucursalId == sucursalId);

        if (desdeUtc.HasValue)
            query = query.Where(v => v.FechaCreacionUtc >= desdeUtc.Value);

        if (hastaUtc.HasValue)
            query = query.Where(v => v.FechaCreacionUtc <= hastaUtc.Value);

        if (!string.IsNullOrWhiteSpace(estado))
            query = query.Where(v => v.Estado == estado.Trim().ToUpperInvariant());

        var lineas = await query
            .OrderByDescending(v => v.FechaCreacionUtc)
            .Select(v => new LineaReportePedidoDto(
                v.PedidoClienteId,
                v.FolioPedido,
                v.ClienteNombre,
                v.ClienteTelefono,
                v.TotalPedido ?? 0m,
                v.TotalAbonado,
                v.SaldoPendiente ?? 0m,
                v.FechaCreacionUtc,
                v.FechaEstimadaEntrega,
                v.FechaEntregaRealUtc,
                v.Estado,
                v.DescontarInventario))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok(new ReportePedidosDto(
            sucursalId,
            lineas.Count,
            lineas.Count(l => l.Estado is EstadosConstants.PedidoCliente.Pendiente or EstadosConstants.PedidoCliente.LiquidadoPorEntregar),
            lineas.Count(l => l.Estado == EstadosConstants.PedidoCliente.Entregado),
            lineas.Sum(l => l.TotalPedido),
            lineas.Sum(l => l.TotalAbonado),
            lineas.Sum(l => l.SaldoPendiente),
            lineas));
    }
}
