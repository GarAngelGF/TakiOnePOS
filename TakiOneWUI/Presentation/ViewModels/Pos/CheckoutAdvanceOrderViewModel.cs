using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Orders;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Pos;

public sealed record RegistrarPedidoResultadoDto(
    PedidoClienteDto Pedido,
    decimal MontoAnticipoCobrado,
    string MetodoPagoCodigo,
    string MetodoPagoEtiqueta,
    bool EsPagoEfectivo,
    decimal EfectivoRecibido,
    decimal CambioEntregado,
    bool TicketImpreso,
    string? AvisoImpresion);

public sealed class CheckoutAdvanceOrderViewModel : ViewModelBase
{
    private readonly PedidoClienteService _pedidoService;
    private readonly PosTicketPrintService _ticketPrintService;
    private readonly ISessionContext _session;
    private readonly PosCartState _cart;

    public CheckoutAdvanceOrderViewModel(
        PedidoClienteService pedidoService,
        PosTicketPrintService ticketPrintService,
        ISessionContext session,
        PosCartState cart)
    {
        _pedidoService = pedidoService;
        _ticketPrintService = ticketPrintService;
        _session = session;
        _cart = cart;
    }

    public PosCartState Cart => _cart;

    public async Task<Result<RegistrarPedidoResultadoDto>> RegistrarPedidoAsync(
        string clienteNombre,
        string clienteTelefono,
        decimal montoAnticipo,
        string metodoPago,
        decimal? efectivoRecibido,
        string? observaciones,
        bool descontarInventario)
    {
        if (!_session.CajaId.HasValue || _session.CajaId.Value <= 0)
            return Result.Fail<RegistrarPedidoResultadoDto>(ErrorCodes.ValidationError, "No hay una estación de caja configurada.");

        var items = _cart.Items
            .Select(i => new ItemVentaRequestDto(i.CodigoProducto, i.Cantidad, i.PrecioUnitario, i.DescuentoRapidoItem, i.DescripcionPersonalizada))
            .ToList();

        var esEfectivo = string.Equals(metodoPago, MetodosPagoConstants.Efectivo, StringComparison.OrdinalIgnoreCase);

        var req = new CrearPedidoClienteRequestDto(
            _session.NegocioId ?? 0,
            _session.SucursalId ?? 0,
            _session.CajaId.Value,
            _session.UsuarioId ?? 0,
            clienteNombre,
            clienteTelefono,
            FechaEstimadaEntrega: null,
            items,
            montoAnticipo,
            metodoPago,
            esEfectivo ? efectivoRecibido : null,
            ReferenciaExternaPago: null,
            _cart.DescuentoRapidoGlobal,
            EvaluarPromocionesAutomaticas: true,
            Observaciones: observaciones,
            ClienteNotas: null,
            DescontarInventario: descontarInventario);

        var res = await _pedidoService.CrearPedidoConAnticipoAsync(req);
        if (res.IsFailure)
            return Result.Fail<RegistrarPedidoResultadoDto>(res.ErrorCode!, res.ErrorMessage!);

        _cart.Clear();

        var ped = res.Value!;
        var recibido = esEfectivo ? (efectivoRecibido ?? montoAnticipo) : montoAnticipo;
        var cambio = esEfectivo ? Math.Max(0m, Math.Round(recibido - montoAnticipo, 2, MidpointRounding.AwayFromZero)) : 0m;
        var etiquetaMetodo = PosMainViewModel.TraducirMetodoPago(metodoPago);

        var printOutcome = await _ticketPrintService.ImprimirComprobantePedidoAsync(
            ped.FolioPedido,
            "ANTICIPO DE PEDIDO",
            ped.ClienteNombre,
            ped.ClienteTelefono,
            ped.FechaCreacionUtc,
            ped.TotalPedido,
            ped.TotalAbonado,
            ped.SaldoPendiente,
            montoAnticipo,
            etiquetaMetodo,
            esEfectivo,
            recibido,
            cambio,
            esImpresionAutomatica: true,
            abrirCajonSiEfectivo: true);

        return Result.Ok(new RegistrarPedidoResultadoDto(
            ped,
            montoAnticipo,
            metodoPago,
            etiquetaMetodo,
            esEfectivo,
            recibido,
            cambio,
            printOutcome.TicketImpreso,
            printOutcome.AvisoImpresion));
    }

    public async Task<Result> ReimprimirComprobanteAsync(RegistrarPedidoResultadoDto data)
    {
        var outcome = await _ticketPrintService.ImprimirComprobantePedidoAsync(
            data.Pedido.FolioPedido,
            "ANTICIPO DE PEDIDO",
            data.Pedido.ClienteNombre,
            data.Pedido.ClienteTelefono,
            data.Pedido.FechaCreacionUtc,
            data.Pedido.TotalPedido,
            data.Pedido.TotalAbonado,
            data.Pedido.SaldoPendiente,
            data.MontoAnticipoCobrado,
            data.MetodoPagoEtiqueta,
            data.EsPagoEfectivo,
            data.EfectivoRecibido,
            data.CambioEntregado,
            esImpresionAutomatica: false,
            abrirCajonSiEfectivo: false);

        return outcome.TicketImpreso
            ? Result.Ok()
            : Result.Fail(ErrorCodes.PrinterUnavailable, outcome.AvisoImpresion ?? "No se pudo reimprimir el comprobante.");
    }
}
