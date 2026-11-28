using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Modules.Promotions.Services;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Sales;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Pos;

public sealed class PosMainViewModel : ViewModelBase
{
    private readonly ProductoService _productoService;
    private readonly DepartamentoService _departamentoService;
    private readonly AccesoRapidoPosService _accesoRapidoService;
    private readonly EvaluadorPromocionesService _evaluadorPromociones;
    private readonly VentaMostradorService _ventaService;
    private readonly ISessionContext _session;
    private readonly PosCartState _cart;

    public PosMainViewModel(
        ProductoService productoService,
        DepartamentoService departamentoService,
        AccesoRapidoPosService accesoRapidoService,
        EvaluadorPromocionesService evaluadorPromociones,
        VentaMostradorService ventaService,
        ISessionContext session,
        PosCartState cart)
    {
        _productoService = productoService;
        _departamentoService = departamentoService;
        _accesoRapidoService = accesoRapidoService;
        _evaluadorPromociones = evaluadorPromociones;
        _ventaService = ventaService;
        _session = session;
        _cart = cart;
    }

    public PosCartState Cart => _cart;
    public ISessionContext Session => _session;

    public Task<Result<IReadOnlyList<ProductoDto>>> BuscarProductosAsync(string? termino, int? departamentoId = null) =>
        _productoService.BuscarAsync(_session.NegocioId ?? 0, _session.SucursalId ?? 0, termino, departamentoId);

    public Task<Result<ProductoDto>> ObtenerProductoPorCodigoAsync(string codigo) =>
        _productoService.ObtenerPorCodigoAsync(_session.SucursalId ?? 0, codigo);

    public Task<Result<IReadOnlyList<DepartamentoDto>>> ListarDepartamentosAsync() =>
        _departamentoService.ListarAsync(_session.NegocioId ?? 0, incluirInactivos: false);

    public Task<Result<IReadOnlyList<AccesoRapidoPosDto>>> ListarAccesosRapidosAsync() =>
        _accesoRapidoService.ListarPorSucursalAsync(_session.SucursalId ?? 0, incluirInactivos: false);

    public Task<Result<AccesoRapidoPosDto>> GuardarAccesoRapidoAsync(
        string tipoAcceso,
        string? codigoProducto,
        int? departamentoId,
        string etiquetaCorta,
        string colorHex = "#EFF6FF",
        int posicionOrden = 0) =>
        _accesoRapidoService.GuardarAsync(new GuardarAccesoRapidoRequestDto(
            null,
            _session.SucursalId ?? 0,
            tipoAcceso,
            codigoProducto,
            departamentoId,
            etiquetaCorta,
            colorHex,
            posicionOrden,
            Activo: true));

    public Result<decimal> CalcularCantidadPorMonto(decimal precioUnitario, decimal montoEnPesos)
    {
        var qty = VentaMostradorService.CalcularCantidadPorMonto(montoEnPesos, precioUnitario);
        return qty > 0m
            ? Result.Ok(qty)
            : Result.Fail<decimal>(ErrorCodes.ValidationError, "Precio unitario y monto deben ser mayores a cero.");
    }

    public Task<ResultadoPromocionDto> EvaluarPromocionesAsync()
    {
        var items = _cart.Items
            .Select(i => new ItemCarritoEvaluacionDto(i.CodigoProducto, i.Cantidad, i.PrecioUnitario))
            .ToList();
        return _evaluadorPromociones.EvaluarCarritoAsync(_session.NegocioId ?? 0, items);
    }

    public async Task<Result<VentaMostradorDto>> CobrarAsync(
        string metodoPago,
        decimal descuentoGlobal,
        decimal? efectivoRecibido,
        string? referenciaExterna)
    {
        if (!_session.CajaId.HasValue || _session.CajaId.Value <= 0)
            return Result.Fail<VentaMostradorDto>(ErrorCodes.ValidationError, "No hay una estación de caja configurada.");

        var promos = await EvaluarPromocionesAsync();
        var subtotal = _cart.Items.Sum(i => i.Subtotal);
        var descPromo = Math.Min(promos.TotalDescuentoPromociones, Math.Max(0m, subtotal - descuentoGlobal));
        var total = Math.Max(0m, Math.Round(subtotal - descuentoGlobal - descPromo, 2, MidpointRounding.AwayFromZero));

        if (metodoPago == "EFECTIVO" && (!efectivoRecibido.HasValue || efectivoRecibido.Value < total))
        {
            return Result.Fail<VentaMostradorDto>(
                ErrorCodes.ValidationError,
                $"El efectivo recibido ({(efectivoRecibido ?? 0m):C2}) es menor al total ({total:C2}).");
        }

        var itemsReq = _cart.Items
            .Select(i => new ItemVentaRequestDto(i.CodigoProducto, i.Cantidad, i.PrecioUnitario, i.DescuentoRapidoItem))
            .ToList();

        var pagosReq = new List<PagoVentaRequestDto>
        {
            new(metodoPago, total, metodoPago == "EFECTIVO" ? efectivoRecibido : null, referenciaExterna)
        };

        var req = new RegistrarVentaMostradorRequestDto(
            _session.NegocioId ?? 0,
            _session.SucursalId ?? 0,
            _session.CajaId.Value,
            _session.UsuarioId ?? 0,
            itemsReq,
            pagosReq,
            descuentoGlobal,
            EvaluarPromocionesAutomaticas: true);

        var res = await _ventaService.RegistrarVentaAsync(req);
        if (res.IsSuccess)
            _cart.Clear();

        return res;
    }
}
