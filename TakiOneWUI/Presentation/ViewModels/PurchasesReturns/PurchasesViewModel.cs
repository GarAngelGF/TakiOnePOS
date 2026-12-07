using System.Collections.ObjectModel;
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

    private int? _proveedorIdSeleccionado;
    private string _folioFactura = string.Empty;
    private string _observaciones = string.Empty;
    private bool _pagadaDesdeCaja;
    private string _codigoCaptura = string.Empty;
    private string _cantidadCapturaTexto = "1";
    private string _costoCapturaTexto = "0.00";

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

    public ObservableCollection<ItemCompraRequestDto> LineasBorrador { get; } = new();

    public int? ProveedorIdSeleccionado
    {
        get => _proveedorIdSeleccionado;
        set => SetProperty(ref _proveedorIdSeleccionado, value);
    }

    public string FolioFactura
    {
        get => _folioFactura;
        set => SetProperty(ref _folioFactura, value);
    }

    public string Observaciones
    {
        get => _observaciones;
        set => SetProperty(ref _observaciones, value);
    }

    public bool PagadaDesdeCaja
    {
        get => _pagadaDesdeCaja;
        set => SetProperty(ref _pagadaDesdeCaja, value);
    }

    public string CodigoCaptura
    {
        get => _codigoCaptura;
        set => SetProperty(ref _codigoCaptura, value);
    }

    public string CantidadCapturaTexto
    {
        get => _cantidadCapturaTexto;
        set => SetProperty(ref _cantidadCapturaTexto, value);
    }

    public string CostoCapturaTexto
    {
        get => _costoCapturaTexto;
        set => SetProperty(ref _costoCapturaTexto, value);
    }

    public void LimpiarFormulario()
    {
        ProveedorIdSeleccionado = null;
        FolioFactura = string.Empty;
        Observaciones = string.Empty;
        PagadaDesdeCaja = false;
        CodigoCaptura = string.Empty;
        CantidadCapturaTexto = "1";
        CostoCapturaTexto = "0.00";
        LineasBorrador.Clear();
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

    public async Task<Result<CompraDto>> RegistrarCompraMultipleAsync(
        int proveedorId,
        IReadOnlyList<ItemCompraRequestDto> items,
        bool pagadaDesdeCaja,
        string? folioDocumento,
        string? notas)
    {
        var res = await _compraService.RegistrarCompraAsync(new RegistrarCompraRequestDto(
            _session.SucursalId ?? 0,
            proveedorId,
            _session.UsuarioId ?? 0,
            items,
            OrdenCompraId: null,
            CajaId: pagadaDesdeCaja ? _session.CajaId : null,
            PagadaDesdeCaja: pagadaDesdeCaja,
            FolioDocumento: folioDocumento,
            Notas: notas)).ConfigureAwait(false);

        if (res.IsSuccess)
            LimpiarFormulario();

        return res;
    }
}
