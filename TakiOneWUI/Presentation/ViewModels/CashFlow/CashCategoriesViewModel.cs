using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.CashFlow;

public sealed class CashCategoriesViewModel : ViewModelBase
{
    private readonly CategoriasMovimientoService _service;
    private readonly ISessionContext _session;

    public CashCategoriesViewModel(CategoriasMovimientoService service, ISessionContext session)
    {
        _service = service;
        _session = session;
    }

    public Task<Result<IReadOnlyList<CategoriaMovimientoDto>>> ListarTodasAsync() =>
        _service.ListarAsync(_session.NegocioId ?? 0, null, incluirInactivas: true);

    public Task<Result<CategoriaMovimientoDto>> GuardarAsync(
        int? id,
        string naturaleza,
        string nombre,
        string? desc,
        bool soloAdmin,
        bool requiereConcepto,
        bool activa) =>
        _service.GuardarAsync(new GuardarCategoriaMovimientoRequestDto(
            id,
            _session.NegocioId ?? 0,
            naturaleza,
            nombre,
            desc,
            soloAdmin,
            requiereConcepto,
            activa));

    public Task<Result> DesactivarAsync(int categoriaId) =>
        _service.DesactivarAsync(_session.NegocioId ?? 0, categoriaId);
}
