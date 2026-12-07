using TakiOneWUI.Infrastructure.Platform.Storage;
using TakiOneWUI.Modules.Inventory.Calculators;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Inventory;

public sealed class ProductEditorViewModel : ViewModelBase
{
    private readonly ProductoService _productoService;
    private readonly DepartamentoService _departamentoService;
    private readonly CalculadoraMargenService _margenService;
    private readonly IBarcodeGeneratorService _barcodeGenerator;
    private readonly ILocalImageStorageService _imageStorage;
    private readonly ISessionContext _session;

    private string _codigo = string.Empty;
    private string _nombre = string.Empty;
    private string _descripcion = string.Empty;
    private int? _departamentoIdSeleccionado;
    private string _unidadMedida = "PZA";
    private string _costoTexto = "0";
    private string _precioVentaTexto = "0";
    private string _stockInicialTexto = "10";
    private string _stockMinimoTexto = "3";
    private bool _esServicio;
    private bool _permiteVentaPorMonto;
    private string _colorTarjetaHex = "#F5F7FA";
    private string? _imagenRutaTemporal;

    public ProductEditorViewModel(
        ProductoService productoService,
        DepartamentoService departamentoService,
        CalculadoraMargenService margenService,
        IBarcodeGeneratorService barcodeGenerator,
        ILocalImageStorageService imageStorage,
        ISessionContext session)
    {
        _productoService = productoService;
        _departamentoService = departamentoService;
        _margenService = margenService;
        _barcodeGenerator = barcodeGenerator;
        _imageStorage = imageStorage;
        _session = session;
    }

    public string Codigo
    {
        get => _codigo;
        set => SetProperty(ref _codigo, value);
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

    public int? DepartamentoIdSeleccionado
    {
        get => _departamentoIdSeleccionado;
        set => SetProperty(ref _departamentoIdSeleccionado, value);
    }

    public string UnidadMedida
    {
        get => _unidadMedida;
        set => SetProperty(ref _unidadMedida, value);
    }

    public string CostoTexto
    {
        get => _costoTexto;
        set => SetProperty(ref _costoTexto, value);
    }

    public string PrecioVentaTexto
    {
        get => _precioVentaTexto;
        set => SetProperty(ref _precioVentaTexto, value);
    }

    public string StockInicialTexto
    {
        get => _stockInicialTexto;
        set => SetProperty(ref _stockInicialTexto, value);
    }

    public string StockMinimoTexto
    {
        get => _stockMinimoTexto;
        set => SetProperty(ref _stockMinimoTexto, value);
    }

    public bool EsServicio
    {
        get => _esServicio;
        set => SetProperty(ref _esServicio, value);
    }

    public bool PermiteVentaPorMonto
    {
        get => _permiteVentaPorMonto;
        set => SetProperty(ref _permiteVentaPorMonto, value);
    }

    public string ColorTarjetaHex
    {
        get => _colorTarjetaHex;
        set => SetProperty(ref _colorTarjetaHex, value);
    }

    public string? ImagenRutaTemporal
    {
        get => _imagenRutaTemporal;
        set => SetProperty(ref _imagenRutaTemporal, value);
    }

    public void LimpiarFormulario()
    {
        Codigo = string.Empty;
        Nombre = string.Empty;
        Descripcion = string.Empty;
        DepartamentoIdSeleccionado = null;
        UnidadMedida = "PZA";
        CostoTexto = "0";
        PrecioVentaTexto = "0";
        StockInicialTexto = "10";
        StockMinimoTexto = "3";
        EsServicio = false;
        PermiteVentaPorMonto = false;
        ColorTarjetaHex = "#F5F7FA";
        ImagenRutaTemporal = null;
    }

    public string ModoRedondeoActual => _session.ModoRedondeoPrecio;

    public string? ResolverRutaImagen(string? storedPath) =>
        _imageStorage.ResolverRutaAbsolutaExistente(storedPath);

    public Task<Result<string>> GuardarImagenProductoAsync(string sourceFilePath, string? previousPath = null) =>
        _imageStorage.GuardarImagenAsync(sourceFilePath, LocalImageStorageService.ProductsFolder, previousPath);

    public void EliminarImagenLocal(string? storedPath) =>
        _imageStorage.EliminarImagenSiExiste(storedPath);

    public Task<Result<IReadOnlyList<DepartamentoDto>>> ListarDepartamentosAsync() =>
        _departamentoService.ListarAsync(_session.NegocioId ?? 0, incluirInactivos: false);

    public Task<Result<decimal>> ObtenerMargenDefaultAsync() =>
        _margenService.ObtenerMargenDefaultNegocioAsync(_session.NegocioId ?? 0);

    public async Task<Result<(decimal MargenDefault, string ModoRedondeoPrecio)>> ObtenerConfigPrecioAsync()
    {
        var res = await _margenService.ObtenerConfigPrecioNegocioAsync(_session.NegocioId ?? 0);
        if (res.IsSuccess)
            _session.SetModoRedondeoPrecio(res.Value.ModoRedondeoPrecio);
        return res;
    }

    public Result<MargenCalculadoDto> CalcularPrecio(decimal costo, decimal margen, string? modoRedondeoOverride = null) =>
        _margenService.CalcularPrecioSugerido(costo, margen, modoRedondeoOverride ?? _session.ModoRedondeoPrecio);

    public decimal AplicarRedondeo(decimal precio, string? modoRedondeoOverride = null) =>
        CalculadoraMargenService.AplicarRedondeoPrecio(precio, modoRedondeoOverride ?? _session.ModoRedondeoPrecio);

    public string GenerarCodigo(string formato) =>
        formato == "CODE128" ? _barcodeGenerator.GenerarCodigoCode128() : _barcodeGenerator.GenerarCodigoEan13();

    public async Task<Result<ProductoDto>> GuardarAsync(
        string? codigo,
        int departamentoId,
        string nombre,
        string? descripcion,
        string tipoCodigo,
        bool esServicio,
        string unidad,
        decimal costo,
        decimal precioVenta,
        decimal stockInicial,
        decimal stockMinimo,
        string? imagenRuta = null,
        string colorTarjetaHex = "#F8FAFC",
        bool permiteVentaPorMonto = false)
    {
        var precioFinal = AplicarRedondeo(precioVenta);

        var res = await _productoService.GuardarAsync(new GuardarProductoRequestDto(
            string.IsNullOrWhiteSpace(codigo) ? null : codigo.Trim(),
            _session.NegocioId ?? 0,
            _session.SucursalId ?? 0,
            departamentoId,
            nombre,
            descripcion,
            tipoCodigo,
            esServicio,
            ControlaStock: !esServicio,
            unidad,
            costo,
            precioFinal,
            StockInicial: stockInicial,
            StockMinimo: stockMinimo,
            Activo: true,
            UsuarioId: _session.UsuarioId,
            ImagenRuta: imagenRuta,
            ColorTarjetaHex: colorTarjetaHex,
            PermiteVentaPorMonto: permiteVentaPorMonto)).ConfigureAwait(false);

        if (res.IsSuccess)
            LimpiarFormulario();

        return res;
    }

    public Task<Result> DesactivarAsync(string codigoProducto) =>
        _productoService.DesactivarAsync(_session.NegocioId ?? 0, codigoProducto);
}
