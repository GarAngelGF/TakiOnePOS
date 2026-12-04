using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Services;

/// <summary>
/// Reporte y auditoría dedicada de aperturas físicas del cajón de dinero ([pos].[AperturasCajon]).
/// </summary>
public sealed class ReporteAperturasCajonService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public ReporteAperturasCajonService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public static string TraducirMotivo(string? motivo) =>
        motivo?.Trim().ToUpperInvariant() switch
        {
            "VENTA_EFECTIVO" => "Venta en efectivo",
            "ANTICIPO_PEDIDO" => "Anticipo / abono de pedido",
            "LIQUIDACION_PEDIDO" => "Liquidación de pedido",
            "GASTO_OPERATIVO" => "Gasto operativo",
            "RETIRO_CAJA" => "Retiro / sangría de caja",
            "INGRESO_EXTRA" => "Ingreso extraordinario",
            "DEVOLUCION" => "Devolución a cliente",
            "COMPRA_PROVEEDOR" => "Compra pagada desde caja",
            "CORTE_CAJA" => "Corte / cierre de caja",
            "MANUAL_SIN_VENTA" => "Apertura manual (sin venta)",
            _ => motivo ?? "Desconocido"
        };

    public async Task<Result<ReporteAperturasCajonDto>> GenerarAsync(
        int sucursalId,
        DateTime desdeUtc,
        DateTime hastaUtc,
        bool soloManualesSinVenta = false,
        int? cajaId = null,
        CancellationToken cancellationToken = default)
    {
        if (sucursalId <= 0)
            return Result.Fail<ReporteAperturasCajonDto>(ErrorCodes.ValidationError, "Sucursal inválida.");

        if (hastaUtc < desdeUtc)
            return Result.Fail<ReporteAperturasCajonDto>(ErrorCodes.ValidationError, "El rango de fechas es inválido.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.AperturasCajon
            .AsNoTracking()
            .Where(a => a.Caja.SucursalId == sucursalId &&
                        a.FechaHoraUtc >= desdeUtc &&
                        a.FechaHoraUtc <= hastaUtc);

        if (cajaId.HasValue)
            query = query.Where(a => a.CajaId == cajaId.Value);

        if (soloManualesSinVenta)
            query = query.Where(a => a.MotivoApertura == "MANUAL_SIN_VENTA");

        var raw = await query
            .OrderByDescending(a => a.FechaHoraUtc)
            .Select(a => new
            {
                a.AperturaCajonId,
                a.CajaId,
                NombreCaja = a.Caja.NombreCaja,
                a.CorteCajaId,
                a.UsuarioId,
                UsuarioNombre = a.Usuario.NombreMostrar,
                a.MotivoApertura,
                a.ReferenciaTipo,
                a.ReferenciaId,
                a.Observacion,
                a.FechaHoraUtc
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var lineas = raw
            .Select(a => new LineaAperturaCajonDto(
                a.AperturaCajonId,
                a.CajaId,
                a.NombreCaja,
                a.CorteCajaId,
                a.UsuarioId,
                a.UsuarioNombre,
                a.MotivoApertura,
                TraducirMotivo(a.MotivoApertura),
                a.ReferenciaTipo,
                a.ReferenciaId,
                a.Observacion,
                a.FechaHoraUtc))
            .ToList();

        var manuales = lineas.Count(l =>
            string.Equals(l.MotivoApertura, "MANUAL_SIN_VENTA", StringComparison.OrdinalIgnoreCase));

        return Result.Ok(new ReporteAperturasCajonDto(
            desdeUtc,
            hastaUtc,
            soloManualesSinVenta,
            lineas.Count,
            manuales,
            lineas));
    }
}
