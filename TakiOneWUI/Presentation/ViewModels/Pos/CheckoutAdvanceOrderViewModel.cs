using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Orders;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Pos;

public sealed class CheckoutAdvanceOrderViewModel : ViewModelBase
{
    private readonly PedidoClienteService _pedidoService;
    private readonly ISessionContext _session;
    private readonly PosCartState _cart;

    public CheckoutAdvanceOrderViewModel(
        PedidoClienteService pedidoService,
        ISessionContext session,
        PosCartState cart)
    {
        _pedidoService = pedidoService;
        _session = session;
        _cart = cart;
    }

    public PosCartState Cart => _cart;

    public async Task<Result<PedidoClienteDto>> RegistrarPedidoAsync(
        string clienteNombre,
        string clienteTelefono,
        DateOnly fechaEntrega,
        decimal montoAnticipo,
        string metodoPago,
        decimal? efectivoRecibido,
        string? referenciaExterna,
        string? observaciones)
    {
        if (!_session.TieneSesionCajaAbierta)
            return Result.Fail<PedidoClienteDto>(ErrorCodes.CashSessionClosed, "Abre un turno de caja antes de registrar un pedido con anticipo.");

        var items = _cart.Items
            .Select(i => new ItemVentaRequestDto(i.CodigoProducto, i.Cantidad, i.PrecioUnitario, i.DescuentoRapidoItem))
            .ToList();

        var req = new CrearPedidoClienteRequestDto(
            _session.NegocioId ?? 0,
            _session.SucursalId ?? 0,
            _session.CajaId ?? 0,
            _session.SesionCajaId ?? 0,
            _session.UsuarioId ?? 0,
            clienteNombre,
            clienteTelefono,
            fechaEntrega,
            items,
            montoAnticipo,
            metodoPago,
            metodoPago == "EFECTIVO" ? efectivoRecibido : null,
            referenciaExterna,
            _cart.DescuentoRapidoGlobal,
            EvaluarPromocionesAutomaticas: true,
            Observaciones: observaciones);

        var res = await _pedidoService.CrearPedidoConAnticipoAsync(req);
        if (res.IsSuccess)
            _cart.Clear();

        return res;
    }
}
