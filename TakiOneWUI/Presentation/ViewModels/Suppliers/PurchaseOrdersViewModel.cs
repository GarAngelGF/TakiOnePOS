using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Modules.Suppliers.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Suppliers;

public sealed class PurchaseOrdersViewModel : ViewModelBase
{
    private readonly OrdenCompraService _ordenService;
    private readonly ProveedorService _proveedorService;
    private readonly ProductoService _productoService;
    private readonly ISessionContext _session;

    public PurchaseOrdersViewModel(
        OrdenCompraService ordenService,
        ProveedorService proveedorService,
        ProductoService productoService,
        ISessionContext session)
    {
        _ordenService = ordenService;
        _proveedorService = proveedorService;
        _productoService = productoService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<ProveedorDto>>> ListarProveedoresAsync() =>
        _proveedorService.ListarAsync(_session.NegocioId ?? 0);

    public Task<Result<IReadOnlyList<ProductoDto>>> BuscarProductosAsync(string? termino = null) =>
        _productoService.BuscarAsync(_session.NegocioId ?? 0, _session.SucursalId ?? 0, termino);

    public Task<Result<IReadOnlyList<OrdenCompraDto>>> ListarOrdenesAsync() =>
        _ordenService.ListarAsync(_session.SucursalId ?? 0);

    public Task<Result<OrdenCompraDto>> CrearOrdenAsync(
        int proveedorId,
        string codigoProducto,
        decimal cantidad,
        decimal costoEstimado,
        DateOnly? fechaEntrega,
        string? obs) =>
        CrearOrdenMultipleAsync(
            proveedorId,
            fechaEntrega,
            obs,
            new[] { new ItemOrdenCompraRequestDto(codigoProducto, cantidad, costoEstimado) });

    public Task<Result<OrdenCompraDto>> CrearOrdenMultipleAsync(
        int proveedorId,
        DateOnly? fechaEntrega,
        string? obs,
        IReadOnlyList<ItemOrdenCompraRequestDto> items) =>
        _ordenService.CrearOrdenAsync(new CrearOrdenCompraRequestDto(
            _session.SucursalId ?? 0,
            proveedorId,
            _session.UsuarioId ?? 0,
            fechaEntrega,
            obs,
            items));

    public Task<Result> CambiarEstadoAsync(long ordenId, string nuevoEstado) =>
        _ordenService.ActualizarEstadoAsync(ordenId, nuevoEstado);
}
