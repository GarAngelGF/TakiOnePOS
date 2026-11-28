using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Modules.Suppliers.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Suppliers;

public sealed class PurchaseOrdersViewModel : ViewModelBase
{
    private readonly OrdenCompraService _ordenService;
    private readonly ProveedorService _proveedorService;
    private readonly ISessionContext _session;

    public PurchaseOrdersViewModel(
        OrdenCompraService ordenService,
        ProveedorService proveedorService,
        ISessionContext session)
    {
        _ordenService = ordenService;
        _proveedorService = proveedorService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<ProveedorDto>>> ListarProveedoresAsync() =>
        _proveedorService.ListarAsync(_session.NegocioId ?? 0);

    public Task<Result<IReadOnlyList<OrdenCompraDto>>> ListarOrdenesAsync() =>
        _ordenService.ListarAsync(_session.SucursalId ?? 0);

    public Task<Result<OrdenCompraDto>> CrearOrdenAsync(
        int proveedorId,
        string codigoProducto,
        decimal cantidad,
        decimal costoEstimado,
        DateOnly? fechaEntrega,
        string? obs) =>
        _ordenService.CrearOrdenAsync(new CrearOrdenCompraRequestDto(
            _session.SucursalId ?? 0,
            proveedorId,
            _session.UsuarioId ?? 0,
            fechaEntrega,
            obs,
            new[] { new ItemOrdenCompraRequestDto(codigoProducto, cantidad, costoEstimado) }));

    public Task<Result> CambiarEstadoAsync(long ordenId, string nuevoEstado) =>
        _ordenService.ActualizarEstadoAsync(ordenId, nuevoEstado);
}
