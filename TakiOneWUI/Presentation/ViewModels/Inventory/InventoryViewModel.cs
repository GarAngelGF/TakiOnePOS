using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Inventory;

public sealed class InventoryViewModel : ViewModelBase
{
    private readonly ProductoService _productoService;
    private readonly DepartamentoService _departamentoService;
    private readonly StockService _stockService;
    private readonly AlertaStockService _alertaService;
    private readonly ISessionContext _session;

    public InventoryViewModel(
        ProductoService productoService,
        DepartamentoService departamentoService,
        StockService stockService,
        AlertaStockService alertaService,
        ISessionContext session)
    {
        _productoService = productoService;
        _departamentoService = departamentoService;
        _stockService = stockService;
        _alertaService = alertaService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<ProductoDto>>> BuscarProductosAsync(string? termino) =>
        _productoService.BuscarAsync(_session.NegocioId ?? 0, _session.SucursalId ?? 0, termino);

    public Task<Result<IReadOnlyList<DepartamentoDto>>> ListarDepartamentosAsync() =>
        _departamentoService.ListarAsync(_session.NegocioId ?? 0);

    public Task<Result<IReadOnlyList<AlertaStockDto>>> ObtenerAlertasAsync() =>
        _alertaService.ObtenerAlertasActivasAsync(_session.SucursalId ?? 0);

    public Task<Result<DepartamentoDto>> CrearDepartamentoAsync(string nombre, string colorHex = "#EFF6FF", int ordenVisual = 0) =>
        _departamentoService.GuardarAsync(new GuardarDepartamentoRequestDto(
            null,
            _session.NegocioId ?? 0,
            nombre,
            ColorTarjetaHex: colorHex,
            OrdenVisual: ordenVisual));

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
