using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.CashFlow;

/// <summary>
/// ViewModel enfocado exclusivamente en el registro rápido de movimientos de Flujo de Efectivo.
/// La consulta/auditoría histórica vive en Reportes y Auditoría (CashFlowReportViewModel).
/// </summary>
public sealed class CashFlowViewModel : ViewModelBase
{
    private readonly FlujoEfectivoService _flujoService;
    private readonly CategoriasMovimientoService _categoriasService;
    private readonly AperturaCajonService _aperturaCajonService;
    private readonly ISessionContext _session;

    private string _montoTexto = string.Empty;
    private string _conceptoTexto = string.Empty;
    private bool _abrirCajonAlRegistrar = true;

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

    public void LimpiarFormulario()
    {
        MontoTexto = string.Empty;
        ConceptoTexto = string.Empty;
    }

    public Task<Result<IReadOnlyList<CategoriaMovimientoDto>>> ListarCategoriasAsync(string? naturaleza = null) =>
        _categoriasService.ListarAsync(_session.NegocioId ?? 0, naturaleza, incluirInactivas: false);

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
            AbrirCajon: usarCajon)).ConfigureAwait(false);

        if (res.IsSuccess)
            LimpiarFormulario();

        return res;
    }

    public Task<Result<ResultadoAperturaCajonDto>> AbrirCajonDirectoAsync(
        string naturalezaActual,
        string? categoriaNombre,
        string? conceptoOpcional)
    {
        if (!_session.CajaId.HasValue || _session.CajaId.Value <= 0)
            return Task.FromResult(Result.Fail<ResultadoAperturaCajonDto>(ErrorCodes.ValidationError, "No hay una estación de caja activa."));

        var (motivoApertura, observacion) = FlujoEfectivoService.ConstruirAuditoriaAperturaCajon(
            naturalezaActual,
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
