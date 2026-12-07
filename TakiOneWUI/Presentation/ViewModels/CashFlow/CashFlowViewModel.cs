using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.CashFlow;

/// <summary>
/// ViewModel enfocado exclusivamente en el control del efectivo físico dentro de la caja
/// (entradas de efectivo a caja y retiros/salidas en efectivo).
/// </summary>
public sealed class CashFlowViewModel : ViewModelBase
{
    public const string ModoSalidaEfectivo = "SALIDA_EFECTIVO";
    public const string ModoEntradaEfectivo = "ENTRADA_EFECTIVO";

    private readonly FlujoEfectivoService _flujoService;
    private readonly CategoriasMovimientoService _categoriasService;
    private readonly AperturaCajonService _aperturaCajonService;
    private readonly ISessionContext _session;

    private string _montoTexto = string.Empty;
    private string _conceptoTexto = string.Empty;
    private bool _abrirCajonAlRegistrar = true;
    private decimal _efectivoActualEnCaja;
    private ResumenEfectivoCajaDto? _resumenEfectivoActual;

    public CashFlowViewModel(
        FlujoEfectivoService flujoService,
        CategoriasMovimientoService categoriasService,
        AperturaCajonService aperturaCajonService,
        ISessionContext session)
    {
        _flujoService = flujoService;
        _categoriasService = categoriasService;
        _aperturaCajonService = aperturaCajonService;
        _session = session;
    }

    public ISessionContext Session => _session;

    public string MontoTexto
    {
        get => _montoTexto;
        set => SetProperty(ref _montoTexto, value);
    }

    public string ConceptoTexto
    {
        get => _conceptoTexto;
        set => SetProperty(ref _conceptoTexto, value);
    }

    public bool AbrirCajonAlRegistrar
    {
        get => _abrirCajonAlRegistrar;
        set => SetProperty(ref _abrirCajonAlRegistrar, value);
    }

    public decimal EfectivoActualEnCaja
    {
        get => _efectivoActualEnCaja;
        private set => SetProperty(ref _efectivoActualEnCaja, value);
    }

    public ResumenEfectivoCajaDto? ResumenEfectivoActual
    {
        get => _resumenEfectivoActual;
        private set => SetProperty(ref _resumenEfectivoActual, value);
    }

    public void LimpiarFormulario()
    {
        MontoTexto = string.Empty;
        ConceptoTexto = string.Empty;
    }

    public async Task<Result<ResumenEfectivoCajaDto>> ObtenerResumenEfectivoActualAsync()
    {
        if (!_session.CajaId.HasValue || _session.CajaId.Value <= 0)
            return Result.Fail<ResumenEfectivoCajaDto>(ErrorCodes.ValidationError, "No hay una estación de caja activa.");

        var res = await _flujoService.ObtenerResumenEfectivoCajaAsync(_session.CajaId.Value).ConfigureAwait(false);
        if (res.IsSuccess && res.Value is not null)
        {
            ResumenEfectivoActual = res.Value;
            EfectivoActualEnCaja = res.Value.EfectivoActualEnCaja;
        }

        return res;
    }

    public async Task<Result<IReadOnlyList<CategoriaMovimientoDto>>> ListarCategoriasAsync(string? modoONaturaleza = null)
    {
        var res = await _categoriasService
            .ListarAsync(_session.NegocioId ?? 0, null, incluirInactivas: false)
            .ConfigureAwait(false);

        if (res.IsFailure)
            return res;

        var soloEfectivo = FlujoEfectivoService.FiltrarCategoriasSoloEfectivoFisico(res.Value!);
        var filtro = modoONaturaleza?.Trim().ToUpperInvariant();

        IReadOnlyList<CategoriaMovimientoDto> resultado = filtro switch
        {
            ModoSalidaEfectivo => soloEfectivo
                .Where(c =>
                    c.NaturalezaCodigo == NaturalezasFlujoConstants.RetiroCaja ||
                    c.NaturalezaCodigo == NaturalezasFlujoConstants.GastoOperativo)
                .OrderByDescending(c => c.NaturalezaCodigo == NaturalezasFlujoConstants.RetiroCaja)
                .ThenBy(c => c.Nombre)
                .ToList(),
            ModoEntradaEfectivo => soloEfectivo
                .Where(c => c.NaturalezaCodigo == NaturalezasFlujoConstants.IngresoExtra)
                .OrderBy(c => c.Nombre)
                .ToList(),
            not null and not "" => soloEfectivo
                .Where(c => string.Equals(c.NaturalezaCodigo, filtro, StringComparison.OrdinalIgnoreCase))
                .ToList(),
            _ => soloEfectivo
        };

        return Result.Ok(resultado);
    }

    public async Task<Result<MovimientoCajaDto>> RegistrarAsync(
        CategoriaMovimientoDto categoria,
        decimal monto,
        string? concepto,
        string? pinAdmin,
        bool? abrirCajon = null)
    {
        if (!_session.CajaId.HasValue || _session.CajaId.Value <= 0)
            return Result.Fail<MovimientoCajaDto>(ErrorCodes.ValidationError, "No hay una estación de caja activa.");

        var usarCajon = abrirCajon ?? AbrirCajonAlRegistrar;
        var res = await _flujoService.RegistrarMovimientoManualAsync(new RegistrarMovimientoCajaManualRequestDto(
            _session.CajaId.Value,
            _session.UsuarioId ?? 0,
            categoria.NaturalezaCodigo,
            categoria.CategoriaMovimientoId,
            monto,
            concepto,
            PinAutorizacionAdmin: pinAdmin,
            AbrirCajon: usarCajon,
            MetodoPagoCodigo: MetodosPagoConstants.Efectivo)).ConfigureAwait(false);

        if (res.IsSuccess)
        {
            EfectivoActualEnCaja = res.Value!.SaldoPosterior;
            LimpiarFormulario();
        }

        return res;
    }

    public Task<Result<ResultadoAperturaCajonDto>> AbrirCajonDirectoAsync(
        string modoONaturalezaActual,
        string? categoriaNombre,
        string? conceptoOpcional)
    {
        if (!_session.CajaId.HasValue || _session.CajaId.Value <= 0)
            return Task.FromResult(Result.Fail<ResultadoAperturaCajonDto>(ErrorCodes.ValidationError, "No hay una estación de caja activa."));

        var naturaleza = modoONaturalezaActual switch
        {
            ModoSalidaEfectivo => NaturalezasFlujoConstants.RetiroCaja,
            ModoEntradaEfectivo => NaturalezasFlujoConstants.IngresoExtra,
            _ => modoONaturalezaActual
        };

        var (motivoApertura, observacion) = FlujoEfectivoService.ConstruirAuditoriaAperturaCajon(
            naturaleza,
            string.IsNullOrWhiteSpace(categoriaNombre) ? "Apertura directa" : categoriaNombre,
            conceptoOpcional);

        return _aperturaCajonService.RegistrarYAbrirCajonConEstadoAsync(
            new RegistrarAperturaCajonRequestDto(
                _session.CajaId.Value,
                _session.UsuarioId ?? 0,
                motivoApertura,
                ReferenciaTipo: null,
                ReferenciaId: null,
                Observacion: observacion,
                EnviarPulsoFisico: true));
    }
}
