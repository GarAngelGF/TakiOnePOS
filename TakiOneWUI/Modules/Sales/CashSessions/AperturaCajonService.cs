using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.CashSessions;

/// <summary>
/// Bitácora auditable de aperturas físicas del cajón (pulso ESC/POS 0x1B 0x70).
/// </summary>
public sealed class AperturaCajonService
{
    private static readonly HashSet<string> MotivosValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "APERTURA_TURNO", "VENTA_EFECTIVO", "ANTICIPO_PEDIDO", "LIQUIDACION_PEDIDO",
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

    public async Task<Result<long>> RegistrarYAbrirCajonAsync(
        RegistrarAperturaCajonRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var motivo = request.MotivoApertura?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!MotivosValidos.Contains(motivo))
            return Result.Fail<long>(ErrorCodes.ValidationError, $"Motivo de apertura de cajón inválido: '{request.MotivoApertura}'.");

        if (motivo == "MANUAL_SIN_VENTA" && (string.IsNullOrWhiteSpace(request.Observacion) || request.Observacion.Trim().Length < 3))
            return Result.Fail<long>(ErrorCodes.ValidationError, "La apertura manual sin venta requiere una observación explicativa (mín. 3 caracteres).");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var sesion = await db.SesionesCaja
            .Include(s => s.Caja)
            .FirstOrDefaultAsync(s => s.SesionCajaId == request.SesionCajaId, cancellationToken)
            .ConfigureAwait(false);

        if (sesion is null)
            return Result.Fail<long>(ErrorCodes.NotFound, "Sesión de caja no encontrada.");

        var entity = new AperturasCajon
        {
            SesionCajaId = request.SesionCajaId,
            UsuarioId = request.UsuarioId,
            MotivoApertura = motivo,
            ReferenciaTipo = string.IsNullOrWhiteSpace(request.ReferenciaTipo) ? null : request.ReferenciaTipo.Trim().ToUpperInvariant(),
            ReferenciaId = request.ReferenciaId,
            Observacion = string.IsNullOrWhiteSpace(request.Observacion) ? null : request.Observacion.Trim(),
            FechaHoraUtc = DateTime.UtcNow
        };

        db.AperturasCajon.Add(entity);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Graceful degradation: si falla la impresora/cajón físico, la bitácora ya quedó registrada
        if (request.EnviarPulsoFisico && sesion.Caja is not null)
        {
            var settings = new PrinterSettings(
                sesion.Caja.ImpresoraModo,
                sesion.Caja.ImpresoraNombre,
                sesion.Caja.ImpresoraPuertoOIp,
                sesion.Caja.AnchoPapelMm,
                sesion.Caja.ComandoAbrirCajonHex);

            _ = await _printerService.AbrirCajonAsync(settings, cancellationToken).ConfigureAwait(false);
        }

        return Result.Ok(entity.AperturaCajonId);
    }

    public static void AgregarRegistroEnContexto(
        TakiOneDbContext db,
        long sesionCajaId,
        int usuarioId,
        string motivoApertura,
        string? referenciaTipo = null,
        long? referenciaId = null,
        string? observacion = null)
    {
        db.AperturasCajon.Add(new AperturasCajon
        {
            SesionCajaId = sesionCajaId,
            UsuarioId = usuarioId,
            MotivoApertura = motivoApertura,
            ReferenciaTipo = referenciaTipo,
            ReferenciaId = referenciaId,
            Observacion = observacion,
            FechaHoraUtc = DateTime.UtcNow
        });
    }
}
