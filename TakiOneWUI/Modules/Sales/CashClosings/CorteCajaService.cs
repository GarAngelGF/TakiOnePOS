using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.CashClosings;

/// <summary>
/// Servicio de Cierre / Corte de Caja sin sesiones obligatorias:
/// - Consulta pos.vw_PendienteCorteCaja en tiempo real y ejecuta el cierre manual en transacción ACID.
/// - Ejecuta cortes automáticos por cambio de día al iniciar sesión (dejando el día actual limpio en $0.00).
/// - Permite registrar posteriormente el efectivo contado únicamente para cortes automáticos pendientes.
/// </summary>
public sealed class CorteCajaService
{
    public const string ObservacionCorteAutomaticoPendiente = "Corte automático por cambio de día (pendiente de conteo)";
    public const string ObservacionCorteAutomaticoContado = "Corte automático por cambio de día (conteo registrado)";

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public CorteCajaService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public static decimal CalcularDiferenciaCierre(decimal efectivoEsperado, decimal efectivoContado) =>
        Math.Round(efectivoContado - efectivoEsperado, 2, MidpointRounding.AwayFromZero);

    public static TotalesConsolidadosCorteDto CalcularTotalesConsolidados(
        decimal totalVentasEfectivo,
        decimal totalIngresosExtra,
        decimal totalVentasTarjetaMp,
        decimal totalVentasTransf,
        decimal totalRetirosCaja,
        decimal totalGastosOperativos,
        decimal totalDevolucionesYComprasEf,
        decimal efectivoEsperado)
    {
        var ingresosEfectivo = Math.Round(totalVentasEfectivo + totalIngresosExtra, 2, MidpointRounding.AwayFromZero);
        var tarjetaYTransf = Math.Round(totalVentasTarjetaMp + totalVentasTransf, 2, MidpointRounding.AwayFromZero);
        var retirosYSalidas = Math.Round(totalRetirosCaja + totalGastosOperativos + totalDevolucionesYComprasEf, 2, MidpointRounding.AwayFromZero);
        var restante = Math.Round(Math.Max(0m, efectivoEsperado), 2, MidpointRounding.AwayFromZero);
        var totalIngresosGeneral = Math.Round(ingresosEfectivo + tarjetaYTransf, 2, MidpointRounding.AwayFromZero);

        return new TotalesConsolidadosCorteDto(
            IngresosEfectivo: ingresosEfectivo,
            VentasEfectivo: Math.Round(totalVentasEfectivo, 2, MidpointRounding.AwayFromZero),
            EntradasEfectivoCaja: Math.Round(totalIngresosExtra, 2, MidpointRounding.AwayFromZero),
            TarjetaYTransferencia: tarjetaYTransf,
            VentasTarjetaMp: Math.Round(totalVentasTarjetaMp, 2, MidpointRounding.AwayFromZero),
            VentasTransferencia: Math.Round(totalVentasTransf, 2, MidpointRounding.AwayFromZero),
            TotalRetirosYSalidasEfectivo: retirosYSalidas,
            RetirosCaja: Math.Round(totalRetirosCaja, 2, MidpointRounding.AwayFromZero),
            GastosOperativos: Math.Round(totalGastosOperativos, 2, MidpointRounding.AwayFromZero),
            DevolucionesYComprasEfectivo: Math.Round(totalDevolucionesYComprasEf, 2, MidpointRounding.AwayFromZero),
            DineroRestanteEsperado: restante,
            TotalIngresosGeneral: totalIngresosGeneral);
    }

    public static TotalesConsolidadosCorteDto CalcularTotalesConsolidados(PendienteCorteCajaDto pendiente) =>
        CalcularTotalesConsolidados(
            pendiente.TotalVentasEfectivo,
            pendiente.TotalIngresosExtra,
            pendiente.TotalVentasTarjetaMp,
            pendiente.TotalVentasTransf,
            pendiente.TotalRetirosCaja,
            pendiente.TotalGastosOperativos,
            pendiente.TotalDevolucionesEf,
            pendiente.EfectivoEsperado);

    public static TotalesConsolidadosCorteDto CalcularTotalesConsolidados(CorteCajaDto corte) =>
        CalcularTotalesConsolidados(
            corte.TotalVentasEfectivo,
            corte.TotalIngresosExtra,
            corte.TotalVentasTarjetaMp,
            corte.TotalVentasTransf,
            corte.TotalRetirosCaja,
            corte.TotalGastosOperativos,
            corte.TotalDevolucionesEf,
            corte.EfectivoEsperado);

    public static (DateTime InicioDiaUtc, DateTime FinDiaUtc) ObtenerRangoDiaLocalEnUtc(
        DateTime? referenciaLocal = null,
        TimeZoneInfo? timeZone = null)
    {
        var tz = timeZone ?? TimeZoneInfo.Local;
        var localNow = referenciaLocal ?? TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var fecha = localNow.Date;
        var inicioLocal = DateTime.SpecifyKind(fecha, DateTimeKind.Unspecified);
        var finLocal = DateTime.SpecifyKind(fecha.AddDays(1).AddTicks(-1), DateTimeKind.Unspecified);

        var inicioUtc = tz.IsInvalidTime(inicioLocal)
            ? DateTime.SpecifyKind(fecha, DateTimeKind.Local).ToUniversalTime()
            : TimeZoneInfo.ConvertTimeToUtc(inicioLocal, tz);

        var finUtc = tz.IsInvalidTime(finLocal)
            ? DateTime.SpecifyKind(fecha.AddDays(1).AddTicks(-1), DateTimeKind.Local).ToUniversalTime()
            : TimeZoneInfo.ConvertTimeToUtc(finLocal, tz);

        return (inicioUtc, finUtc);
    }

    public static DateOnly ObtenerFechaLocalDesdeUtc(DateTime fechaUtc, TimeZoneInfo? timeZone = null)
    {
        var tz = timeZone ?? TimeZoneInfo.Local;
        var utc = fechaUtc.Kind == DateTimeKind.Local
            ? fechaUtc.ToUniversalTime()
            : DateTime.SpecifyKind(fechaUtc, DateTimeKind.Utc);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, tz));
    }

    public static IReadOnlyList<DateOnly> ObtenerDiasAnterioresConPendientes(
        IEnumerable<DateTime> fechasUtc,
        DateOnly fechaLocalActual,
        TimeZoneInfo? timeZone = null)
    {
        var tz = timeZone ?? TimeZoneInfo.Local;
        return fechasUtc
            .Select(f => ObtenerFechaLocalDesdeUtc(f, tz))
            .Where(d => d < fechaLocalActual)
            .Distinct()
            .OrderBy(d => d)
            .ToList();
    }

    public static Result ValidarRegistroConteoAutomatico(
        bool esCorteAutomatico,
        bool conteoPendiente,
        decimal efectivoContado)
    {
        if (!esCorteAutomatico)
            return Result.Fail(ErrorCodes.Forbidden, "Solo los cortes automáticos permiten capturar el conteo diferido.");

        if (!conteoPendiente)
            return Result.Fail(ErrorCodes.Conflict, "Este corte automático ya tiene su efectivo contado registrado y no puede editarse.");

        if (efectivoContado < 0m)
            return Result.Fail(ErrorCodes.ValidationError, "El efectivo contado no puede ser negativo.");

        return Result.Ok();
    }

    public async Task<Result<PendienteCorteCajaDto>> ObtenerPendienteCorteAsync(
        int cajaId,
        CancellationToken cancellationToken = default)
    {
        if (cajaId <= 0)
            return Result.Fail<PendienteCorteCajaDto>(ErrorCodes.ValidationError, "Estación de caja inválida.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var row = await db.VwPendienteCorteCaja
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.CajaId == cajaId, cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
            return Result.Fail<PendienteCorteCajaDto>(ErrorCodes.NotFound, "Estación de caja no encontrada.");

        return Result.Ok(new PendienteCorteCajaDto(
            row.CajaId,
            row.SucursalId,
            row.NombreCaja,
            row.FechaInicioPeriodoUtc,
            row.TotalVentasEfectivo,
            row.TotalVentasTarjetaMp,
            row.TotalVentasTransf,
            row.TotalIngresosExtra,
            row.TotalGastosOperativos,
            row.TotalRetirosCaja,
            row.TotalDevolucionesEf,
            row.TotalComprasCaja,
            row.EfectivoEsperado,
            row.TotalAperturasCajon,
            row.AperturasManualesSinVenta,
            row.OperacionesPendientes));
    }

    /// <summary>
    /// Detecta operaciones pendientes (CorteCajaId IS NULL) de días calendario locales anteriores al día actual
    /// y genera un corte automático por cada día anterior en orden cronológico, sin abrir físicamente el cajón.
    /// </summary>
    public async Task<Result<IReadOnlyList<CorteCajaDto>>> EjecutarCorteAutomaticoPorCambioDiaAsync(
        int cajaId,
        int usuarioId,
        DateTime? ahoraLocalOverride = null,
        TimeZoneInfo? timeZoneOverride = null,
        CancellationToken cancellationToken = default)
    {
        if (cajaId <= 0 || usuarioId <= 0)
            return Result.Fail<IReadOnlyList<CorteCajaDto>>(ErrorCodes.ValidationError, "Caja y usuario son obligatorios.");

        var tz = timeZoneOverride ?? TimeZoneInfo.Local;
        var ahoraUtc = DateTime.UtcNow;
        var fechaLocalActual = ahoraLocalOverride.HasValue
            ? DateOnly.FromDateTime(ahoraLocalOverride.Value)
            : DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(ahoraUtc, tz));

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var caja = await db.Cajas
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CajaId == cajaId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (caja is null)
            return Result.Fail<IReadOnlyList<CorteCajaDto>>(ErrorCodes.NotFound, "Estación de caja no encontrada o inactiva.");

        var usuario = await db.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UsuarioId == usuarioId && u.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail<IReadOnlyList<CorteCajaDto>>(ErrorCodes.NotFound, "Usuario no encontrado o inactivo.");

        // 1. Cargar operaciones pendientes de esta caja en las 6 tablas operativas
        var ventasPend = await db.Ventas
            .AsNoTracking()
            .Where(v => v.CajaId == cajaId && v.CorteCajaId == null)
            .Select(v => new
            {
                v.VentaId,
                v.FechaHoraUtc,
                v.Estado,
                Pagos = v.PagosVenta.Select(p => new { p.MetodoPagoCodigo, p.MontoAplicado }).ToList()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var abonosPend = await db.AbonosPedidoCliente
            .AsNoTracking()
            .Where(a => a.CajaId == cajaId && a.CorteCajaId == null)
            .Select(a => new { a.AbonoPedidoId, a.FechaAbonoUtc, a.MetodoPagoCodigo, a.MontoAbonado })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var movsPend = await db.MovimientosCaja
            .AsNoTracking()
            .Where(m => m.CajaId == cajaId && m.CorteCajaId == null)
            .Select(m => new { m.MovimientoCajaId, m.FechaHoraUtc, m.NaturalezaCodigo, m.MontoNeto })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var aperturasPend = await db.AperturasCajon
            .AsNoTracking()
            .Where(a => a.CajaId == cajaId && a.CorteCajaId == null)
            .Select(a => new { a.AperturaCajonId, a.FechaHoraUtc, a.MotivoApertura })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var comprasPend = await db.Compras
            .AsNoTracking()
            .Where(c => c.CajaId == cajaId && c.CorteCajaId == null)
            .Select(c => new { c.CompraId, c.FechaCompraUtc })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var devolucionesPend = await db.Devoluciones
            .AsNoTracking()
            .Where(d => d.CajaId == cajaId && d.CorteCajaId == null)
            .Select(d => new { d.DevolucionId, d.FechaDevolucionUtc })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var todasLasFechas = ventasPend.Select(x => x.FechaHoraUtc)
            .Concat(abonosPend.Select(x => x.FechaAbonoUtc))
            .Concat(movsPend.Select(x => x.FechaHoraUtc))
            .Concat(aperturasPend.Select(x => x.FechaHoraUtc))
            .Concat(comprasPend.Select(x => x.FechaCompraUtc))
            .Concat(devolucionesPend.Select(x => x.FechaDevolucionUtc));

        var diasAnteriores = ObtenerDiasAnterioresConPendientes(todasLasFechas, fechaLocalActual, tz);
        if (diasAnteriores.Count == 0)
            return Result.Ok<IReadOnlyList<CorteCajaDto>>(Array.Empty<CorteCajaDto>());

        var cortesGenerados = new List<CorteCajaDto>(diasAnteriores.Count);

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (var dia in diasAnteriores)
            {
                var ventasDia = ventasPend
                    .Where(v => ObtenerFechaLocalDesdeUtc(v.FechaHoraUtc, tz) == dia)
                    .ToList();
                var abonosDia = abonosPend
                    .Where(a => ObtenerFechaLocalDesdeUtc(a.FechaAbonoUtc, tz) == dia)
                    .ToList();
                var movsDia = movsPend
                    .Where(m => ObtenerFechaLocalDesdeUtc(m.FechaHoraUtc, tz) == dia)
                    .ToList();
                var aperturasDia = aperturasPend
                    .Where(a => ObtenerFechaLocalDesdeUtc(a.FechaHoraUtc, tz) == dia)
                    .ToList();
                var comprasDia = comprasPend
                    .Where(c => ObtenerFechaLocalDesdeUtc(c.FechaCompraUtc, tz) == dia)
                    .ToList();
                var devDia = devolucionesPend
                    .Where(d => ObtenerFechaLocalDesdeUtc(d.FechaDevolucionUtc, tz) == dia)
                    .ToList();

                var fechasDia = ventasDia.Select(x => x.FechaHoraUtc)
                    .Concat(abonosDia.Select(x => x.FechaAbonoUtc))
                    .Concat(movsDia.Select(x => x.FechaHoraUtc))
                    .Concat(aperturasDia.Select(x => x.FechaHoraUtc))
                    .Concat(comprasDia.Select(x => x.FechaCompraUtc))
                    .Concat(devDia.Select(x => x.FechaDevolucionUtc))
                    .ToList();

                if (fechasDia.Count == 0)
                    continue;

                var fechaInicioUtc = fechasDia.Min();
                var maxFechaDiaUtc = fechasDia.Max();
                var finDiaLocal = dia.ToDateTime(new TimeOnly(23, 59, 59));
                DateTime fechaCierreUtc;
                if (!tz.IsInvalidTime(finDiaLocal))
                {
                    fechaCierreUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(finDiaLocal, DateTimeKind.Unspecified), tz);
                    if (fechaCierreUtc > ahoraUtc)
                        fechaCierreUtc = ahoraUtc;
                }
                else
                {
                    fechaCierreUtc = maxFechaDiaUtc;
                }

                if (fechaCierreUtc < fechaInicioUtc)
                    fechaCierreUtc = maxFechaDiaUtc >= fechaInicioUtc ? maxFechaDiaUtc : fechaInicioUtc;

                var pagosNoCancelados = ventasDia
                    .Where(v => !string.Equals(v.Estado, EstadosConstants.Venta.Cancelada, StringComparison.OrdinalIgnoreCase))
                    .SelectMany(v => v.Pagos)
                    .ToList();

                var totalVentasEf = pagosNoCancelados
                    .Where(p => string.Equals(p.MetodoPagoCodigo, MetodosPagoConstants.Efectivo, StringComparison.OrdinalIgnoreCase))
                    .Sum(p => p.MontoAplicado)
                    + abonosDia
                    .Where(a => string.Equals(a.MetodoPagoCodigo, MetodosPagoConstants.Efectivo, StringComparison.OrdinalIgnoreCase))
                    .Sum(a => a.MontoAbonado);

                var totalVentasMp = pagosNoCancelados
                    .Where(p => string.Equals(p.MetodoPagoCodigo, MetodosPagoConstants.TarjetaMercadoPago, StringComparison.OrdinalIgnoreCase))
                    .Sum(p => p.MontoAplicado)
                    + abonosDia
                    .Where(a => string.Equals(a.MetodoPagoCodigo, MetodosPagoConstants.TarjetaMercadoPago, StringComparison.OrdinalIgnoreCase))
                    .Sum(a => a.MontoAbonado);

                var totalVentasTr = pagosNoCancelados
                    .Where(p => string.Equals(p.MetodoPagoCodigo, MetodosPagoConstants.Transferencia, StringComparison.OrdinalIgnoreCase))
                    .Sum(p => p.MontoAplicado)
                    + abonosDia
                    .Where(a => string.Equals(a.MetodoPagoCodigo, MetodosPagoConstants.Transferencia, StringComparison.OrdinalIgnoreCase))
                    .Sum(a => a.MontoAbonado);

                var totalIngExtra = movsDia
                    .Where(m => string.Equals(m.NaturalezaCodigo, NaturalezasFlujoConstants.IngresoExtra, StringComparison.OrdinalIgnoreCase))
                    .Sum(m => Math.Abs(m.MontoNeto));

                var totalGastosOp = movsDia
                    .Where(m => string.Equals(m.NaturalezaCodigo, NaturalezasFlujoConstants.GastoOperativo, StringComparison.OrdinalIgnoreCase))
                    .Sum(m => Math.Abs(m.MontoNeto));

                var totalRetiros = movsDia
                    .Where(m => string.Equals(m.NaturalezaCodigo, NaturalezasFlujoConstants.RetiroCaja, StringComparison.OrdinalIgnoreCase))
                    .Sum(m => Math.Abs(m.MontoNeto));

                var totalDevEf = movsDia
                    .Where(m =>
                        string.Equals(m.NaturalezaCodigo, NaturalezasFlujoConstants.DevolucionEfectivo, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(m.NaturalezaCodigo, NaturalezasFlujoConstants.CompraProveedor, StringComparison.OrdinalIgnoreCase))
                    .Sum(m => Math.Abs(m.MontoNeto));

                var netoEsperado = totalVentasEf + totalIngExtra - totalGastosOp - totalRetiros - totalDevEf;
                var efectivoEsperado = Math.Round(Math.Max(0.00m, netoEsperado), 2, MidpointRounding.AwayFromZero);

                var corte = new CortesCaja
                {
                    SyncId = Guid.NewGuid(),
                    CajaId = cajaId,
                    UsuarioCierreId = usuarioId,
                    FechaInicioPeriodoUtc = fechaInicioUtc,
                    FechaCierreUtc = fechaCierreUtc,
                    TotalVentasEfectivo = Math.Round(totalVentasEf, 2, MidpointRounding.AwayFromZero),
                    TotalVentasTarjetaMp = Math.Round(totalVentasMp, 2, MidpointRounding.AwayFromZero),
                    TotalVentasTransf = Math.Round(totalVentasTr, 2, MidpointRounding.AwayFromZero),
                    TotalIngresosExtra = Math.Round(totalIngExtra, 2, MidpointRounding.AwayFromZero),
                    TotalGastosOperativos = Math.Round(totalGastosOp, 2, MidpointRounding.AwayFromZero),
                    TotalRetirosCaja = Math.Round(totalRetiros, 2, MidpointRounding.AwayFromZero),
                    TotalDevolucionesEf = Math.Round(totalDevEf, 2, MidpointRounding.AwayFromZero),
                    EfectivoEsperado = efectivoEsperado,
                    EfectivoContado = 0.00m,
                    ObservacionesCierre = ObservacionCorteAutomaticoPendiente,
                    EsCorteAutomatico = true,
                    ConteoPendiente = true,
                    UsuarioConteoId = null,
                    FechaConteoRealUtc = null
                };

                db.CortesCaja.Add(corte);
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                // Vincular EXCLUSIVAMENTE las operaciones de ese día anterior (sin abrir el cajón)
                if (ventasDia.Count > 0)
                {
                    var ids = ventasDia.Select(x => x.VentaId).ToList();
                    await db.Ventas
                        .Where(v => ids.Contains(v.VentaId) && v.CorteCajaId == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(v => v.CorteCajaId, corte.CorteCajaId), cancellationToken)
                        .ConfigureAwait(false);
                }

                if (abonosDia.Count > 0)
                {
                    var ids = abonosDia.Select(x => x.AbonoPedidoId).ToList();
                    await db.AbonosPedidoCliente
                        .Where(a => ids.Contains(a.AbonoPedidoId) && a.CorteCajaId == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(a => a.CorteCajaId, corte.CorteCajaId), cancellationToken)
                        .ConfigureAwait(false);
                }

                if (movsDia.Count > 0)
                {
                    var ids = movsDia.Select(x => x.MovimientoCajaId).ToList();
                    await db.MovimientosCaja
                        .Where(m => ids.Contains(m.MovimientoCajaId) && m.CorteCajaId == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(m => m.CorteCajaId, corte.CorteCajaId), cancellationToken)
                        .ConfigureAwait(false);
                }

                if (aperturasDia.Count > 0)
                {
                    var ids = aperturasDia.Select(x => x.AperturaCajonId).ToList();
                    await db.AperturasCajon
                        .Where(a => ids.Contains(a.AperturaCajonId) && a.CorteCajaId == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(a => a.CorteCajaId, corte.CorteCajaId), cancellationToken)
                        .ConfigureAwait(false);
                }

                if (comprasDia.Count > 0)
                {
                    var ids = comprasDia.Select(x => x.CompraId).ToList();
                    await db.Compras
                        .Where(c => ids.Contains(c.CompraId) && c.CorteCajaId == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(c => c.CorteCajaId, corte.CorteCajaId), cancellationToken)
                        .ConfigureAwait(false);
                }

                if (devDia.Count > 0)
                {
                    var ids = devDia.Select(x => x.DevolucionId).ToList();
                    await db.Devoluciones
                        .Where(d => ids.Contains(d.DevolucionId) && d.CorteCajaId == null)
                        .ExecuteUpdateAsync(s => s.SetProperty(d => d.CorteCajaId, corte.CorteCajaId), cancellationToken)
                        .ConfigureAwait(false);
                }

                var aperturasManualesDia = aperturasDia.Count(a =>
                    string.Equals(a.MotivoApertura, "MANUAL_SIN_VENTA", StringComparison.OrdinalIgnoreCase));

                cortesGenerados.Add(new CorteCajaDto(
                    corte.CorteCajaId,
                    corte.CajaId,
                    caja.SucursalId,
                    caja.NombreCaja,
                    corte.UsuarioCierreId,
                    usuario.NombreMostrar,
                    corte.FechaInicioPeriodoUtc,
                    corte.FechaCierreUtc,
                    corte.TotalVentasEfectivo,
                    corte.TotalVentasTarjetaMp,
                    corte.TotalVentasTransf,
                    corte.TotalIngresosExtra,
                    corte.TotalGastosOperativos,
                    corte.TotalRetirosCaja,
                    corte.TotalDevolucionesEf,
                    corte.EfectivoEsperado,
                    corte.EfectivoContado,
                    CalcularDiferenciaCierre(corte.EfectivoEsperado, corte.EfectivoContado),
                    corte.ObservacionesCierre,
                    aperturasDia.Count,
                    aperturasManualesDia,
                    EsCorteAutomatico: true,
                    ConteoPendiente: true,
                    UsuarioConteoId: null,
                    UsuarioConteoNombre: null,
                    FechaConteoRealUtc: null));
            }

            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Result.Ok<IReadOnlyList<CorteCajaDto>>(cortesGenerados);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<IReadOnlyList<CorteCajaDto>>(
                ErrorCodes.UnexpectedError,
                $"Error al ejecutar el corte automático por cambio de día: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<CorteCajaDto>>> ListarCortesPendientesConteoAsync(
        int sucursalId,
        int? cajaId = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.VwCortesCajaResumen
            .AsNoTracking()
            .Where(c => c.SucursalId == sucursalId && c.EsCorteAutomatico && c.ConteoPendiente);

        if (cajaId.HasValue)
            query = query.Where(c => c.CajaId == cajaId.Value);

        var rows = await query
            .OrderByDescending(c => c.FechaCierreUtc)
            .Select(c => new CorteCajaDto(
                c.CorteCajaId,
                c.CajaId,
                c.SucursalId,
                c.NombreCaja,
                c.UsuarioCierreId,
                c.UsuarioCierreNombre,
                c.FechaInicioPeriodoUtc,
                c.FechaCierreUtc,
                c.TotalVentasEfectivo,
                c.TotalVentasTarjetaMp,
                c.TotalVentasTransf,
                c.TotalIngresosExtra,
                c.TotalGastosOperativos,
                c.TotalRetirosCaja,
                c.TotalDevolucionesEf,
                c.EfectivoEsperado,
                c.EfectivoContado,
                c.DiferenciaCierre ?? (c.EfectivoContado - c.EfectivoEsperado),
                c.ObservacionesCierre,
                c.TotalAperturasCajon,
                c.AperturasManualesSinVenta,
                c.EsCorteAutomatico,
                c.ConteoPendiente,
                c.UsuarioConteoId,
                c.UsuarioConteoNombre,
                c.FechaConteoRealUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<CorteCajaDto>>(rows);
    }

    public async Task<Result<CorteCajaDto>> RegistrarConteoCorteAutomaticoAsync(
        long corteCajaId,
        int usuarioId,
        decimal efectivoContado,
        string? observaciones = null,
        CancellationToken cancellationToken = default)
    {
        if (corteCajaId <= 0 || usuarioId <= 0)
            return Result.Fail<CorteCajaDto>(ErrorCodes.ValidationError, "Corte y usuario de conteo son obligatorios.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var usuario = await db.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UsuarioId == usuarioId && u.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail<CorteCajaDto>(ErrorCodes.NotFound, "Usuario de conteo no encontrado o inactivo.");

        var corte = await db.CortesCaja
            .Include(c => c.Caja)
            .Include(c => c.UsuarioCierre)
            .FirstOrDefaultAsync(c => c.CorteCajaId == corteCajaId, cancellationToken)
            .ConfigureAwait(false);

        if (corte is null)
            return Result.Fail<CorteCajaDto>(ErrorCodes.NotFound, "Corte de caja no encontrado.");

        var val = ValidarRegistroConteoAutomatico(corte.EsCorteAutomatico, corte.ConteoPendiente, efectivoContado);
        if (val.IsFailure)
            return Result.Fail<CorteCajaDto>(val.ErrorCode!, val.ErrorMessage!);

        corte.EfectivoContado = Math.Round(efectivoContado, 2, MidpointRounding.AwayFromZero);
        corte.ConteoPendiente = false;
        corte.UsuarioConteoId = usuarioId;
        corte.FechaConteoRealUtc = DateTime.UtcNow;

        var obsTrim = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones.Trim();
        corte.ObservacionesCierre = obsTrim is not null
            ? obsTrim
            : ObservacionCorteAutomaticoContado;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var resumen = await db.VwCortesCajaResumen
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.CorteCajaId == corteCajaId, cancellationToken)
            .ConfigureAwait(false);

        var diferencia = CalcularDiferenciaCierre(corte.EfectivoEsperado, corte.EfectivoContado);

        return Result.Ok(new CorteCajaDto(
            corte.CorteCajaId,
            corte.CajaId,
            corte.Caja.SucursalId,
            corte.Caja.NombreCaja,
            corte.UsuarioCierreId,
            corte.UsuarioCierre.NombreMostrar,
            corte.FechaInicioPeriodoUtc,
            corte.FechaCierreUtc,
            corte.TotalVentasEfectivo,
            corte.TotalVentasTarjetaMp,
            corte.TotalVentasTransf,
            corte.TotalIngresosExtra,
            corte.TotalGastosOperativos,
            corte.TotalRetirosCaja,
            corte.TotalDevolucionesEf,
            corte.EfectivoEsperado,
            corte.EfectivoContado,
            diferencia,
            corte.ObservacionesCierre,
            resumen?.TotalAperturasCajon ?? 0,
            resumen?.AperturasManualesSinVenta ?? 0,
            corte.EsCorteAutomatico,
            corte.ConteoPendiente,
            corte.UsuarioConteoId,
            usuario.NombreMostrar,
            corte.FechaConteoRealUtc));
    }

    public async Task<Result<CorteCajaDto>> EjecutarCorteCajaAsync(
        EjecutarCorteCajaRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (request.CajaId <= 0 || request.UsuarioCierreId <= 0)
            return Result.Fail<CorteCajaDto>(ErrorCodes.ValidationError, "Caja y usuario de cierre son obligatorios.");

        if (request.EfectivoContado < 0m)
            return Result.Fail<CorteCajaDto>(ErrorCodes.ValidationError, "El efectivo contado no puede ser negativo.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var caja = await db.Cajas
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CajaId == request.CajaId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (caja is null)
            return Result.Fail<CorteCajaDto>(ErrorCodes.NotFound, "Estación de caja no encontrada o inactiva.");

        var usuario = await db.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UsuarioId == request.UsuarioCierreId && u.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (usuario is null)
            return Result.Fail<CorteCajaDto>(ErrorCodes.NotFound, "Usuario de cierre no encontrado o inactivo.");

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var pendiente = await db.VwPendienteCorteCaja
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.CajaId == request.CajaId, cancellationToken)
                .ConfigureAwait(false);

            if (pendiente is null)
            {
                await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                return Result.Fail<CorteCajaDto>(ErrorCodes.NotFound, "No se pudo calcular el resumen pendiente de corte para la caja.");
            }

            var ahora = DateTime.UtcNow;
            var fechaCierre = ahora < pendiente.FechaInicioPeriodoUtc ? pendiente.FechaInicioPeriodoUtc : ahora;

            var corte = new CortesCaja
            {
                SyncId = Guid.NewGuid(),
                CajaId = request.CajaId,
                UsuarioCierreId = request.UsuarioCierreId,
                FechaInicioPeriodoUtc = pendiente.FechaInicioPeriodoUtc,
                FechaCierreUtc = fechaCierre,
                TotalVentasEfectivo = pendiente.TotalVentasEfectivo,
                TotalVentasTarjetaMp = pendiente.TotalVentasTarjetaMp,
                TotalVentasTransf = pendiente.TotalVentasTransf,
                TotalIngresosExtra = pendiente.TotalIngresosExtra,
                TotalGastosOperativos = pendiente.TotalGastosOperativos,
                TotalRetirosCaja = pendiente.TotalRetirosCaja,
                TotalDevolucionesEf = pendiente.TotalDevolucionesEf,
                EfectivoEsperado = pendiente.EfectivoEsperado,
                EfectivoContado = Math.Round(request.EfectivoContado, 2, MidpointRounding.AwayFromZero),
                ObservacionesCierre = string.IsNullOrWhiteSpace(request.ObservacionesCierre) ? null : request.ObservacionesCierre.Trim(),
                EsCorteAutomatico = false,
                ConteoPendiente = false,
                UsuarioConteoId = null,
                FechaConteoRealUtc = null
            };

            db.CortesCaja.Add(corte);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // Registrar la apertura de cajón correspondiente al corte y ligarla al nuevo CorteCajaId
            AperturaCajonService.AgregarRegistroEnContexto(
                db,
                request.CajaId,
                request.UsuarioCierreId,
                "CORTE_CAJA",
                observacion: $"Corte de caja #{corte.CorteCajaId}",
                corteCajaId: corte.CorteCajaId);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // Consolidar atómicamente todas las operaciones pendientes de esta caja (CorteCajaId IS NULL)
            await db.Ventas
                .Where(v => v.CajaId == request.CajaId && v.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.AbonosPedidoCliente
                .Where(a => a.CajaId == request.CajaId && a.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.MovimientosCaja
                .Where(m => m.CajaId == request.CajaId && m.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.AperturasCajon
                .Where(a => a.CajaId == request.CajaId && a.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.Compras
                .Where(c => c.CajaId == request.CajaId && c.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await db.Devoluciones
                .Where(d => d.CajaId == request.CajaId && d.CorteCajaId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.CorteCajaId, corte.CorteCajaId), cancellationToken)
                .ConfigureAwait(false);

            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            var diferencia = CalcularDiferenciaCierre(corte.EfectivoEsperado, corte.EfectivoContado);
            return Result.Ok(new CorteCajaDto(
                corte.CorteCajaId,
                corte.CajaId,
                caja.SucursalId,
                caja.NombreCaja,
                corte.UsuarioCierreId,
                usuario.NombreMostrar,
                corte.FechaInicioPeriodoUtc,
                corte.FechaCierreUtc,
                corte.TotalVentasEfectivo,
                corte.TotalVentasTarjetaMp,
                corte.TotalVentasTransf,
                corte.TotalIngresosExtra,
                corte.TotalGastosOperativos,
                corte.TotalRetirosCaja,
                corte.TotalDevolucionesEf,
                corte.EfectivoEsperado,
                corte.EfectivoContado,
                diferencia,
                corte.ObservacionesCierre,
                pendiente.TotalAperturasCajon + 1,
                pendiente.AperturasManualesSinVenta,
                EsCorteAutomatico: false,
                ConteoPendiente: false,
                UsuarioConteoId: null,
                UsuarioConteoNombre: null,
                FechaConteoRealUtc: null));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<CorteCajaDto>(ErrorCodes.UnexpectedError, $"Error al ejecutar el corte de caja: {ex.Message}");
        }
    }

    public async Task<Result<IReadOnlyList<CorteCajaDto>>> ListarHistorialCortesAsync(
        int sucursalId,
        DateTime? desdeUtc = null,
        DateTime? hastaUtc = null,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.VwCortesCajaResumen
            .AsNoTracking()
            .Where(c => c.SucursalId == sucursalId);

        if (desdeUtc.HasValue)
            query = query.Where(c => c.FechaCierreUtc >= desdeUtc.Value);

        if (hastaUtc.HasValue)
            query = query.Where(c => c.FechaCierreUtc <= hastaUtc.Value);

        var rows = await query
            .OrderByDescending(c => c.FechaCierreUtc)
            .Select(c => new CorteCajaDto(
                c.CorteCajaId,
                c.CajaId,
                c.SucursalId,
                c.NombreCaja,
                c.UsuarioCierreId,
                c.UsuarioCierreNombre,
                c.FechaInicioPeriodoUtc,
                c.FechaCierreUtc,
                c.TotalVentasEfectivo,
                c.TotalVentasTarjetaMp,
                c.TotalVentasTransf,
                c.TotalIngresosExtra,
                c.TotalGastosOperativos,
                c.TotalRetirosCaja,
                c.TotalDevolucionesEf,
                c.EfectivoEsperado,
                c.EfectivoContado,
                c.DiferenciaCierre ?? (c.EfectivoContado - c.EfectivoEsperado),
                c.ObservacionesCierre,
                c.TotalAperturasCajon,
                c.AperturasManualesSinVenta,
                c.EsCorteAutomatico,
                c.ConteoPendiente,
                c.UsuarioConteoId,
                c.UsuarioConteoNombre,
                c.FechaConteoRealUtc))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<CorteCajaDto>>(rows);
    }
}
