using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Modules.Suppliers.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Suppliers;

public sealed class SuppliersViewModel : ViewModelBase
{
    private readonly ProveedorService _service;
    private readonly ISessionContext _session;

    private string _razonSocial = string.Empty;
    private string _contacto = string.Empty;
    private string _telefono = string.Empty;
    private string _email = string.Empty;
    private string _rfc = string.Empty;
    private string _notas = string.Empty;

    public SuppliersViewModel(ProveedorService service, ISessionContext session)
    {
        _service = service;
        _session = session;
    }

    public string RazonSocial
    {
        get => _razonSocial;
        set => SetProperty(ref _razonSocial, value);
    }

    public string Contacto
    {
        get => _contacto;
        set => SetProperty(ref _contacto, value);
    }

    public string Telefono
    {
        get => _telefono;
        set => SetProperty(ref _telefono, value);
    }

    public string Email
    {
        get => _email;
        set => SetProperty(ref _email, value);
    }

    public string Rfc
    {
        get => _rfc;
        set => SetProperty(ref _rfc, value);
    }

    public string Notas
    {
        get => _notas;
        set => SetProperty(ref _notas, value);
    }

    public void LimpiarFormulario()
    {
        RazonSocial = string.Empty;
        Contacto = string.Empty;
        Telefono = string.Empty;
        Email = string.Empty;
        Rfc = string.Empty;
        Notas = string.Empty;
    }

    public Task<Result<IReadOnlyList<ProveedorDto>>> ListarAsync(string? term = null) =>
        _service.ListarAsync(_session.NegocioId ?? 0, term);

    public async Task<Result<ProveedorDto>> GuardarAsync(
        string nombre,
        string? contacto,
        string telefono,
        string? correo,
        string? notas,
        string? rfc = null)
    {
        var res = await _service.GuardarAsync(new GuardarProveedorRequestDto(
            null,
            _session.NegocioId ?? 0,
            nombre,
            contacto,
            telefono,
            correo,
            rfc,
            notas,
            true)).ConfigureAwait(false);

        if (res.IsSuccess)
            LimpiarFormulario();

        return res;
    }

    public Task<Result> DesactivarAsync(int proveedorId) =>
        _service.DesactivarAsync(_session.NegocioId ?? 0, proveedorId);
}
