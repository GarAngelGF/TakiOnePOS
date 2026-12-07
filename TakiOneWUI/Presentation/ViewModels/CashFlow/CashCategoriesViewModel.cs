using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.CashFlow;

public sealed class CashCategoriesViewModel : ViewModelBase
{
    private readonly CategoriasMovimientoService _service;
    private readonly ISessionContext _session;

    private int? _categoriaEditandoId;
    private string _naturaleza = "GASTO_OPERATIVO";
    private string _nombre = string.Empty;
    private string _descripcion = string.Empty;
    private bool _soloAdmin;
    private bool _requiereConcepto;
    private bool _activa = true;

    public CashCategoriesViewModel(CategoriasMovimientoService service, ISessionContext session)
    {
        _service = service;
        _session = session;
    }

    public int? CategoriaEditandoId
    {
        get => _categoriaEditandoId;
        set => SetProperty(ref _categoriaEditandoId, value);
    }

    public string Naturaleza
    {
        get => _naturaleza;
        set => SetProperty(ref _naturaleza, value);
    }

    public string Nombre
    {
        get => _nombre;
        set => SetProperty(ref _nombre, value);
    }

    public string Descripcion
    {
        get => _descripcion;
        set => SetProperty(ref _descripcion, value);
    }

    public bool SoloAdmin
    {
        get => _soloAdmin;
        set => SetProperty(ref _soloAdmin, value);
    }

    public bool RequiereConcepto
    {
        get => _requiereConcepto;
        set => SetProperty(ref _requiereConcepto, value);
    }

    public bool Activa
    {
        get => _activa;
        set => SetProperty(ref _activa, value);
    }

    public void LimpiarFormulario()
    {
        CategoriaEditandoId = null;
        Naturaleza = "GASTO_OPERATIVO";
        Nombre = string.Empty;
        Descripcion = string.Empty;
        SoloAdmin = false;
        RequiereConcepto = false;
        Activa = true;
    }

    public Task<Result<IReadOnlyList<CategoriaMovimientoDto>>> ListarTodasAsync() =>
        _service.ListarAsync(_session.NegocioId ?? 0, null, incluirInactivas: true);

    public async Task<Result<CategoriaMovimientoDto>> GuardarAsync(
        int? id,
        string naturaleza,
        string nombre,
        string? desc,
        bool soloAdmin,
        bool requiereConcepto,
        bool activa)
    {
        var res = await _service.GuardarAsync(new GuardarCategoriaMovimientoRequestDto(
            id,
            _session.NegocioId ?? 0,
            naturaleza,
            nombre,
            desc,
            soloAdmin,
            requiereConcepto,
            activa)).ConfigureAwait(false);

        if (res.IsSuccess)
            LimpiarFormulario();

        return res;
    }

    public Task<Result> DesactivarAsync(int categoriaId) =>
        _service.DesactivarAsync(_session.NegocioId ?? 0, categoriaId);
}
