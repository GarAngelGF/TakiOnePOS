using TakiOneWUI.Infrastructure.Platform.Storage;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Inventory;

public sealed class InventoryViewModel : ViewModelBase
{
    private readonly ProductoService _productoService;
    private readonly DepartamentoService _departamentoService;
    private readonly StockService _stockService;
    private readonly AlertaStockService _alertaService;
    private readonly ILocalImageStorageService _imageStorage;
    private readonly ISessionContext _session;

    public InventoryViewModel(
        ProductoService productoService,
        DepartamentoService departamentoService,
        StockService stockService,
        AlertaStockService alertaService,
        ILocalImageStorageService imageStorage,
        ISessionContext session)
    {
        _productoService = productoService;
        _departamentoService = departamentoService;
        _stockService = stockService;
        _alertaService = alertaService;
        _imageStorage = imageStorage;
        _session = session;
    }

    public string? ResolverRutaImagen(string? storedPath) =>
        _imageStorage.ResolverRutaAbsolutaExistente(storedPath);

    public Task<Result<string>> GuardarImagenDepartamentoAsync(string sourceFilePath, string? previousPath = null) =>
        _imageStorage.GuardarImagenAsync(sourceFilePath, LocalImageStorageService.DepartmentsFolder, previousPath);

    public void EliminarImagenLocal(string? storedPath) =>
        _imageStorage.EliminarImagenSiExiste(storedPath);

    public Task<Result<IReadOnlyList<ProductoDto>>> BuscarProductosAsync(string? termino, int? departamentoId = null) =>
        _productoService.BuscarAsync(_session.NegocioId ?? 0, _session.SucursalId ?? 0, termino, departamentoId);

    public Task<Result<IReadOnlyList<DepartamentoDto>>> ListarDepartamentosAsync(bool incluirInactivos = false) =>
        _departamentoService.ListarAsync(_session.NegocioId ?? 0, incluirInactivos);

    public Task<Result<IReadOnlyList<AlertaStockDto>>> ObtenerAlertasAsync() =>
        _alertaService.ObtenerAlertasActivasAsync(_session.SucursalId ?? 0);

    public Task<Result<DepartamentoDto>> GuardarDepartamentoAsync(
        int? departamentoId,
        string nombre,
        string? descripcion = null,
        string? imagenRuta = null,
        string colorHex = "#EFF6FF",
        int ordenVisual = 0,
        int? departamentoPadreId = null,
        bool activo = true) =>
        _departamentoService.GuardarAsync(new GuardarDepartamentoRequestDto(
            departamentoId,
            _session.NegocioId ?? 0,
            nombre,
            descripcion,
            activo,
            imagenRuta,
            colorHex,
            ordenVisual,
            departamentoPadreId));

    public Task<Result> DesactivarDepartamentoAsync(int departamentoId) =>
        _departamentoService.DesactivarAsync(_session.NegocioId ?? 0, departamentoId);

    public Task<Result> AjustarStockAsync(string codigo, decimal cantidad, bool incremento, string motivo) =>
        _stockService.AjustarStockManualAsync(new AjustarStockRequestDto(
            _session.SucursalId ?? 0,
            codigo,
            _session.UsuarioId ?? 0,
            cantidad,
            incremento,
            motivo));

    public Task<Result> DesactivarProductoAsync(string codigo) =>
        _productoService.DesactivarAsync(_session.NegocioId ?? 0, codigo);
}
