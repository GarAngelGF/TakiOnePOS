using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Services;

/// <summary>
/// Consulta [pos].[vw_ReporteVentasSeparado] para presentar en apartados separados
/// las ventas regulares de mostrador frente a los pedidos con anticipo y saldo contra entrega,
/// además del desglose de ventas y utilidad por producto.
/// </summary>
public sealed class ReporteVentasService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public ReporteVentasService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Result<ReporteVentasSeparadoDto>> GenerarAsync(
        int sucursalId,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken cancellationToken = default)
    {
        if (hasta < desde)
            return Result.Fail<ReporteVentasSeparadoDto>(ErrorCodes.ValidationError, "La fecha final no puede ser menor a la inicial.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var rows = await db.VwReporteVentasSeparado
            .AsNoTracking()
            .Where(v => v.SucursalId == sucursalId && v.FechaUtc >= desde && v.FechaUtc <= hasta)
            .OrderByDescending(v => v.FechaUtc)
            .ThenByDescending(v => v.DocumentoId)
            .Select(v => new LineaReporteVentaDto(
                v.ModalidadVenta,
                v.FechaUtc,
                v.DocumentoId,
                v.Folio,
                v.Estado,
                v.IngresoVenta ?? 0m,
                v.CostoTotal,
                v.GananciaBruta ?? 0m))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var mostrador = rows.Where(r => r.ModalidadVenta == "MOSTRADOR").ToList();
        var pedidos = rows.Where(r => r.ModalidadVenta == "PEDIDO_ANTICIPO").ToList();

        var resumenMostrador = new ResumenModalidadVentaDto(
            "MOSTRADOR",
            mostrador.Count,
            mostrador.Sum(x => x.IngresoVenta),
            mostrador.Sum(x => x.CostoTotal),
            mostrador.Sum(x => x.GananciaBruta));

        var resumenPedidos = new ResumenModalidadVentaDto(
            "PEDIDO_ANTICIPO",
            pedidos.Count,
            pedidos.Sum(x => x.IngresoVenta),
            pedidos.Sum(x => x.CostoTotal),
            pedidos.Sum(x => x.GananciaBruta));

        return Result.Ok(new ReporteVentasSeparadoDto(
            sucursalId,
            desde,
            hasta,
            resumenMostrador,
            resumenPedidos,
            resumenMostrador.TotalIngresos + resumenPedidos.TotalIngresos,
            resumenMostrador.GananciaBruta + resumenPedidos.GananciaBruta,
            mostrador,
            pedidos));
    }

    public async Task<Result<IReadOnlyList<VentaPorProductoDto>>> GenerarVentaPorProductoAsync(
        int sucursalId,
        DateTime desdeUtc,
        DateTime hastaUtc,
        CancellationToken cancellationToken = default)
    {
        if (hastaUtc < desdeUtc)
            return Result.Fail<IReadOnlyList<VentaPorProductoDto>>(ErrorCodes.ValidationError, "Rango de fechas inválido.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var detallesVenta = await db.DetalleVentas
            .AsNoTracking()
            .Include(d => d.Venta)
            .Include(d => d.CodigoProductoNavigation)
                .ThenInclude(p => p.Departamento)
            .Where(d => d.Venta.SucursalId == sucursalId
                && d.Venta.Estado != EstadosConstants.Venta.Cancelada
                && d.Venta.FechaHoraUtc >= desdeUtc
                && d.Venta.FechaHoraUtc <= hastaUtc)
            .Select(d => new
            {
                d.CodigoProducto,
                ProductoNombre = d.DescripcionPersonalizada != null && d.DescripcionPersonalizada != ""
                    ? d.DescripcionPersonalizada
                    : d.CodigoProductoNavigation.Nombre,
                DepartamentoNombre = d.CodigoProductoNavigation.Departamento.Nombre,
                d.Cantidad,
                Ingreso = d.SubtotalNeto ?? ((d.Cantidad * d.PrecioUnitarioCobrado) - d.DescuentoRapidoItem - d.DescuentoPromoItem),
                Costo = d.Cantidad * d.CostoUnitarioHistorico
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var detallesPedido = await db.DetallePedidosClientes
            .AsNoTracking()
            .Include(d => d.PedidoCliente)
            .Include(d => d.CodigoProductoNavigation)
                .ThenInclude(p => p.Departamento)
            .Where(d => d.PedidoCliente.SucursalId == sucursalId
                && d.PedidoCliente.Estado != EstadosConstants.PedidoCliente.Cancelado
                && d.PedidoCliente.FechaCreacionUtc >= desdeUtc
                && d.PedidoCliente.FechaCreacionUtc <= hastaUtc)
            .Select(d => new
            {
                d.CodigoProducto,
                ProductoNombre = d.CodigoProductoNavigation.Nombre,
                DepartamentoNombre = d.CodigoProductoNavigation.Departamento.Nombre,
                d.Cantidad,
                Ingreso = d.SubtotalNeto ?? ((d.Cantidad * d.PrecioUnitarioCobrado) - d.DescuentoRapidoItem - d.DescuentoPromoItem),
                Costo = d.Cantidad * d.CostoUnitarioHistorico
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var combinado = detallesVenta
            .Concat(detallesPedido)
            .GroupBy(x => new { x.CodigoProducto, x.ProductoNombre, x.DepartamentoNombre })
            .Select(g =>
            {
                var ingreso = Math.Round(g.Sum(x => x.Ingreso), 2, MidpointRounding.AwayFromZero);
                var costo = Math.Round(g.Sum(x => x.Costo), 2, MidpointRounding.AwayFromZero);
                return new VentaPorProductoDto(
                    g.Key.CodigoProducto,
                    g.Key.ProductoNombre,
                    g.Key.DepartamentoNombre,
                    Math.Round(g.Sum(x => x.Cantidad), 3, MidpointRounding.AwayFromZero),
                    ingreso,
                    costo,
                    Math.Round(ingreso - costo, 2, MidpointRounding.AwayFromZero));
            })
            .OrderByDescending(x => x.IngresoTotal)
            .ThenByDescending(x => x.CantidadVendida)
            .ToList();

        return Result.Ok<IReadOnlyList<VentaPorProductoDto>>(combinado);
    }
}
