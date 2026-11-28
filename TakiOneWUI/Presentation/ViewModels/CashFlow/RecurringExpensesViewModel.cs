using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.CashFlow;

public sealed class RecurringExpensesViewModel : ViewModelBase
{
    private readonly GastosRecurrentesService _service;
    private readonly CategoriasMovimientoService _categoriasService;
    private readonly ISessionContext _session;

    public RecurringExpensesViewModel(
        GastosRecurrentesService service,
        CategoriasMovimientoService categoriasService,
        ISessionContext session)
    {
        _service = service;
        _categoriasService = categoriasService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<CategoriaMovimientoDto>>> ListarCategoriasGastoAsync() =>
        _categoriasService.ListarAsync(_session.NegocioId ?? 0, NaturalezasFlujoConstants.GastoOperativo);

    public Task<Result<IReadOnlyList<GastoRecurrenteDto>>> ListarAsync() =>
        _service.ListarAsync(_session.SucursalId ?? 0);

    public Task<Result<IReadOnlyList<GastoRecurrenteAlertaDto>>> ListarAlertasAsync() =>
        _service.ObtenerAlertasPendientesAsync(_session.SucursalId ?? 0);

    public Task<Result<GastoRecurrenteDto>> CrearAsync(
        int categoriaId,
        string concepto,
        decimal monto,
        string frecuencia,
        DateOnly inicio,
        DateOnly proximoPago) =>
        _service.GuardarAsync(new GuardarGastoRecurrenteRequestDto(
            null,
            _session.SucursalId ?? 0,
            categoriaId,
            _session.UsuarioId ?? 0,
            concepto,
            monto,
            EsMontoVariable: false,
            frecuencia,
            DiaVencimiento: null,
            inicio,
            proximoPago,
            FechaFin: null));
}
