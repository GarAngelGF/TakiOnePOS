using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.CashClosings;

public sealed record ResultadoAperturaCajonDto(
    long AperturaCajonId,
    bool CajonAbierto,
    string? AvisoCajon);

/// <summary>
/// Bitácora auditable de aperturas físicas del cajón (pulso ESC/POS 0x1B 0x70) por estación de caja y corte.
/// </summary>
public sealed class AperturaCajonService
{
    private static readonly HashSet<string> MotivosValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "VENTA_EFECTIVO", "ANTICIPO_PEDIDO", "LIQUIDACION_PEDIDO",
        "GASTO_OPERATIVO", "RETIRO_CAJA", "INGRESO_EXTRA", "DEVOLUCION",
        "COMPRA_PROVEEDOR", "CORTE_CAJA", "MANUAL_SIN_VENTA"
    };

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly IPrinterService _printerService;

    public AperturaCajonService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        IPrinterService printerService)
    {
        _dbFactory = dbFactory;
        _printerService = printerService;
    }

    public static Result ValidarAperturaManualPermitida(string motivoApertura, bool permitirAperturaCajonSinVenta)
    {
        if (string.Equals(motivoApertura?.Trim(), "MANUAL_SIN_VENTA", StringComparison.OrdinalIgnoreCase) &&
            !permitirAperturaCajonSinVenta)
        {
            return Result.Fail(
                ErrorCodes.Forbidden,
                "La apertura manual de cajón sin venta fue deshabilitada por el Administrador Principal.");
        }

        return Result.Ok();
    }

    public async Task<Result<long>> RegistrarYAbrirCajonAsync(
        RegistrarAperturaCajonRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var res = await RegistrarYAbrirCajonConEstadoAsync(request, cancellationToken).ConfigureAwait(false);
        return res.IsSuccess
            ? Result.Ok(res.Value!.AperturaCajonId)
            : Result.Fail<long>(res.ErrorCode!, res.ErrorMessage!);
    }

    public async Task<Result<ResultadoAperturaCajonDto>> RegistrarYAbrirCajonConEstadoAsync(
        RegistrarAperturaCajonRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var motivo = request.MotivoApertura?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!MotivosValidos.Contains(motivo))
            return Result.Fail<ResultadoAperturaCajonDto>(ErrorCodes.ValidationError, $"Motivo de apertura de cajón inválido: '{request.MotivoApertura}'.");

        if (motivo == "MANUAL_SIN_VENTA" && (string.IsNullOrWhiteSpace(request.Observacion) || request.Observacion.Trim().Length < 3))
            return Result.Fail<ResultadoAperturaCajonDto>(ErrorCodes.ValidationError, "La apertura manual sin venta requiere una observación explicativa (mín. 3 caracteres).");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var caja = await db.Cajas
            .AsNoTracking()
            .Include(c => c.Sucursal)
                .ThenInclude(s => s.Negocio)
            .FirstOrDefaultAsync(c => c.CajaId == request.CajaId && c.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (caja is null)
            return Result.Fail<ResultadoAperturaCajonDto>(ErrorCodes.NotFound, "Estación de caja no encontrada o inactiva.");

        var reglaManual = ValidarAperturaManualPermitida(motivo, caja.Sucursal.Negocio.PermitirAperturaCajonSinVenta);
        if (reglaManual.IsFailure)
            return Result.Fail<ResultadoAperturaCajonDto>(reglaManual.ErrorCode!, reglaManual.ErrorMessage!);

        var observacion = string.IsNullOrWhiteSpace(request.Observacion) ? null : request.Observacion.Trim();
        if (observacion is { Length: > 200 })
            observacion = observacion[..200];

        var entity = new AperturasCajon
        {
            CajaId = request.CajaId,
            CorteCajaId = null,
            UsuarioId = request.UsuarioId,
            MotivoApertura = motivo,
            ReferenciaTipo = string.IsNullOrWhiteSpace(request.ReferenciaTipo) ? null : request.ReferenciaTipo.Trim().ToUpperInvariant(),
            ReferenciaId = request.ReferenciaId,
            Observacion = observacion,
            FechaHoraUtc = DateTime.UtcNow
        };

        db.AperturasCajon.Add(entity);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var settings = new PrinterSettings(
            caja.ImpresoraModo,
            caja.ImpresoraNombre,
            caja.ImpresoraPuertoOIp,
            caja.AnchoPapelMm,
            caja.ComandoAbrirCajonHex);

        var (cajonAbierto, avisoCajon) = await FlujoEfectivoService.IntentarAbrirCajonFisicoAsync(
            _printerService,
            settings,
            request.EnviarPulsoFisico,
            cancellationToken).ConfigureAwait(false);

        return Result.Ok(new ResultadoAperturaCajonDto(entity.AperturaCajonId, cajonAbierto, avisoCajon));
    }

    public static void AgregarRegistroEnContexto(
        TakiOneDbContext db,
        int cajaId,
        int usuarioId,
        string motivoApertura,
        string? referenciaTipo = null,
        long? referenciaId = null,
        string? observacion = null,
        long? corteCajaId = null)
    {
        db.AperturasCajon.Add(new AperturasCajon
        {
            CajaId = cajaId,
            CorteCajaId = corteCajaId,
            UsuarioId = usuarioId,
            MotivoApertura = motivoApertura,
            ReferenciaTipo = referenciaTipo,
            ReferenciaId = referenciaId,
            Observacion = observacion,
            FechaHoraUtc = DateTime.UtcNow
        });
    }
}
