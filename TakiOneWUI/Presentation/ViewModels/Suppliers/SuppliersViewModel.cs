using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Modules.Suppliers.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Suppliers;

public sealed class SuppliersViewModel : ViewModelBase
{
    private readonly ProveedorService _service;
    private readonly ISessionContext _session;

    public SuppliersViewModel(ProveedorService service, ISessionContext session)
    {
        _service = service;
        _session = session;
    }

    public Task<Result<IReadOnlyList<ProveedorDto>>> ListarAsync(string? term = null) =>
        _service.ListarAsync(_session.NegocioId ?? 0, term);

    public Task<Result<ProveedorDto>> GuardarAsync(
        string nombre,
        string? contacto,
        string telefono,
        string? correo,
        string? notas,
        string? rfc = null) =>
        _service.GuardarAsync(new GuardarProveedorRequestDto(
            null,
            _session.NegocioId ?? 0,
            nombre,
            contacto,
            telefono,
            correo,
            rfc,
            notas,
            true));

    public Task<Result> DesactivarAsync(int proveedorId) =>
        _service.DesactivarAsync(_session.NegocioId ?? 0, proveedorId);
}
