using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.PurchasesReturns;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Modules.Suppliers.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.PurchasesReturns;

public sealed class PurchasesViewModel : ViewModelBase
{
    private readonly CompraService _compraService;
    private readonly ProveedorService _proveedorService;
    private readonly ProductoService _productoService;
    private readonly ISessionContext _session;

    public PurchasesViewModel(
        CompraService compraService,
        ProveedorService proveedorService,
        ProductoService productoService,
        ISessionContext session)
    {
        _compraService = compraService;
        _proveedorService = proveedorService;
        _productoService = productoService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<ProveedorDto>>> ListarProveedoresAsync() =>
        _proveedorService.ListarAsync(_session.NegocioId ?? 0);

    public Task<Result<IReadOnlyList<ProductoDto>>> BuscarProductosAsync(string? termino = null) =>
        _productoService.BuscarAsync(_session.NegocioId ?? 0, _session.SucursalId ?? 0, termino);

    public Task<Result<IReadOnlyList<CompraDto>>> ListarComprasAsync(DateTime? desdeUtc = null, DateTime? hastaUtc = null) =>
        _compraService.ListarAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc);

    public Task<Result<CompraDto>> RegistrarCompraAsync(
        int proveedorId,
        string codigoProducto,
        decimal cantidad,
        decimal costoUnitario,
        bool pagadaDesdeCaja,
        string? folioDocumento) =>
        RegistrarCompraMultipleAsync(
            proveedorId,
            new[] { new ItemCompraRequestDto(codigoProducto, cantidad, costoUnitario) },
            pagadaDesdeCaja,
            folioDocumento,
            notas: null);

    public Task<Result<CompraDto>> RegistrarCompraMultipleAsync(
        int proveedorId,
        IReadOnlyList<ItemCompraRequestDto> items,
        bool pagadaDesdeCaja,
        string? folioDocumento,
        string? notas) =>
        _compraService.RegistrarCompraAsync(new RegistrarCompraRequestDto(
            _session.SucursalId ?? 0,
            proveedorId,
            _session.UsuarioId ?? 0,
            items,
            OrdenCompraId: null,
            CajaId: pagadaDesdeCaja ? _session.CajaId : null,
            PagadaDesdeCaja: pagadaDesdeCaja,
            FolioDocumento: folioDocumento,
            Notas: notas));
}
