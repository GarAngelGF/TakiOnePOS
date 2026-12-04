using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Orders;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Pos;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Orders;

public sealed record CobroPedidoResultadoDto(
    string FolioPedido,
    string TipoOperacion,
    string ClienteNombre,
    string ClienteTelefono,
    DateTime FechaUtc,
    decimal TotalPedido,
    decimal TotalAbonado,
    decimal SaldoPendiente,
    decimal MontoCobrado,
    string MetodoPagoEtiqueta,
    bool EsPagoEfectivo,
    decimal EfectivoRecibido,
    decimal CambioEntregado,
    bool TicketImpreso,
    string? AvisoImpresion);

public sealed class PendingOrdersViewModel : ViewModelBase
{
    private readonly PedidoClienteService _pedidoService;
    private readonly PosTicketPrintService _ticketPrintService;
    private readonly ISessionContext _session;

    public PendingOrdersViewModel(
        PedidoClienteService pedidoService,
        PosTicketPrintService ticketPrintService,
        ISessionContext session)
    {
        _pedidoService = pedidoService;
        _ticketPrintService = ticketPrintService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<PedidoClienteDto>>> ListarPendientesAsync() =>
        _pedidoService.ListarPendientesAsync(_session.SucursalId ?? 0);

    public async Task<Result<CobroPedidoResultadoDto>> AbonarAsync(
        PedidoClienteDto pedido,
        decimal monto,
        string metodo,
        decimal? efectivo)
    {
        var esEfectivo = string.Equals(metodo, MetodosPagoConstants.Efectivo, StringComparison.OrdinalIgnoreCase);

        var res = await _pedidoService.RegistrarAbonoOLiquidacionAsync(new RegistrarAbonoPedidoRequestDto(
            pedido.PedidoClienteId,
            _session.CajaId ?? 0,
            _session.UsuarioId ?? 0,
            metodo,
            monto,
            esEfectivo ? efectivo : null));

        if (res.IsFailure)
            return Result.Fail<CobroPedidoResultadoDto>(res.ErrorCode!, res.ErrorMessage!);

        var abono = res.Value!;
        var etiquetaMetodo = PosMainViewModel.TraducirMetodoPago(metodo);
        var recibido = esEfectivo ? (abono.MontoRecibido ?? monto) : monto;
        var totalAbonado = Math.Round(pedido.TotalAbonado + monto, 2, MidpointRounding.AwayFromZero);
        var tipoTitulo = abono.SaldoPendienteRestante == 0m ? "LIQUIDACION DE PEDIDO" : "ABONO DE PEDIDO";

        var printOutcome = await _ticketPrintService.ImprimirComprobantePedidoAsync(
            pedido.FolioPedido,
            tipoTitulo,
            pedido.ClienteNombre,
            pedido.ClienteTelefono,
            abono.FechaAbonoUtc,
            pedido.TotalPedido,
            totalAbonado,
            abono.SaldoPendienteRestante,
            monto,
            etiquetaMetodo,
            esEfectivo,
            recibido,
            abono.CambioEntregado,
            esImpresionAutomatica: true,
            abrirCajonSiEfectivo: true);

        return Result.Ok(new CobroPedidoResultadoDto(
            pedido.FolioPedido,
            tipoTitulo,
            pedido.ClienteNombre,
            pedido.ClienteTelefono,
            abono.FechaAbonoUtc,
            pedido.TotalPedido,
            totalAbonado,
            abono.SaldoPendienteRestante,
            monto,
            etiquetaMetodo,
            esEfectivo,
            recibido,
            abono.CambioEntregado,
            printOutcome.TicketImpreso,
            printOutcome.AvisoImpresion));
    }

    public async Task<Result<CobroPedidoResultadoDto?>> EntregarAsync(
        PedidoClienteDto pedido,
        string? metodoSaldo,
        decimal? efectivo)
    {
        var saldoAntes = pedido.SaldoPendiente;
        var esEfectivo = string.Equals(metodoSaldo, MetodosPagoConstants.Efectivo, StringComparison.OrdinalIgnoreCase);

        var res = await _pedidoService.EntregarPedidoAsync(new EntregarPedidoRequestDto(
            pedido.PedidoClienteId,
            _session.CajaId ?? 0,
            _session.UsuarioId ?? 0,
            metodoSaldo,
            esEfectivo ? efectivo : null));

        if (res.IsFailure)
            return Result.Fail<CobroPedidoResultadoDto?>(res.ErrorCode!, res.ErrorMessage!);

        var entregado = res.Value!;
        if (saldoAntes <= 0m || string.IsNullOrWhiteSpace(metodoSaldo))
            return Result.Ok<CobroPedidoResultadoDto?>(null);

        var etiquetaMetodo = PosMainViewModel.TraducirMetodoPago(metodoSaldo);
        var recibido = esEfectivo ? (efectivo ?? saldoAntes) : saldoAntes;
        var cambio = esEfectivo ? Math.Max(0m, Math.Round(recibido - saldoAntes, 2, MidpointRounding.AwayFromZero)) : 0m;

        var printOutcome = await _ticketPrintService.ImprimirComprobantePedidoAsync(
            entregado.FolioPedido,
            "LIQUIDACION Y ENTREGA DE PEDIDO",
            entregado.ClienteNombre,
            entregado.ClienteTelefono,
            entregado.FechaEntregaRealUtc ?? DateTime.UtcNow,
            entregado.TotalPedido,
            entregado.TotalAbonado,
            0m,
            saldoAntes,
            etiquetaMetodo,
            esEfectivo,
            recibido,
            cambio,
            esImpresionAutomatica: true,
            abrirCajonSiEfectivo: true);

        return Result.Ok<CobroPedidoResultadoDto?>(new CobroPedidoResultadoDto(
            entregado.FolioPedido,
            "LIQUIDACION Y ENTREGA DE PEDIDO",
            entregado.ClienteNombre,
            entregado.ClienteTelefono,
            entregado.FechaEntregaRealUtc ?? DateTime.UtcNow,
            entregado.TotalPedido,
            entregado.TotalAbonado,
            0m,
            saldoAntes,
            etiquetaMetodo,
            esEfectivo,
            recibido,
            cambio,
            printOutcome.TicketImpreso,
            printOutcome.AvisoImpresion));
    }

    public async Task<Result> ReimprimirComprobanteAsync(CobroPedidoResultadoDto data)
    {
        var outcome = await _ticketPrintService.ImprimirComprobantePedidoAsync(
            data.FolioPedido,
            data.TipoOperacion,
            data.ClienteNombre,
            data.ClienteTelefono,
            data.FechaUtc,
            data.TotalPedido,
            data.TotalAbonado,
            data.SaldoPendiente,
            data.MontoCobrado,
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

    public Task<Result> CancelarAsync(long pedidoId, bool reembolsarEfectivo, string? motivo) =>
        _pedidoService.CancelarPedidoAsync(new CancelarPedidoRequestDto(
            pedidoId,
            _session.UsuarioId ?? 0,
            _session.CajaId,
            reembolsarEfectivo,
            motivo));
}
