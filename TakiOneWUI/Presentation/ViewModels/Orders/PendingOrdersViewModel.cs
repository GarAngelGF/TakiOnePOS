using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Orders;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Orders;

public sealed class PendingOrdersViewModel : ViewModelBase
{
    private readonly PedidoClienteService _pedidoService;
    private readonly ISessionContext _session;

    public PendingOrdersViewModel(PedidoClienteService pedidoService, ISessionContext session)
    {
        _pedidoService = pedidoService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<PedidoClienteDto>>> ListarPendientesAsync() =>
        _pedidoService.ListarPendientesAsync(_session.SucursalId ?? 0);

    public Task<Result<AbonoPedidoDto>> AbonarAsync(long pedidoId, decimal monto, string metodo, decimal? efectivo) =>
        _pedidoService.RegistrarAbonoOLiquidacionAsync(new RegistrarAbonoPedidoRequestDto(
            pedidoId,
            _session.CajaId ?? 0,
            _session.SesionCajaId ?? 0,
            _session.UsuarioId ?? 0,
            metodo,
            monto,
            metodo == "EFECTIVO" ? efectivo : null));

    public Task<Result<PedidoClienteDto>> EntregarAsync(long pedidoId, string? metodoSaldo, decimal? efectivo) =>
        _pedidoService.EntregarPedidoAsync(new EntregarPedidoRequestDto(
            pedidoId,
            _session.CajaId ?? 0,
            _session.SesionCajaId ?? 0,
            _session.UsuarioId ?? 0,
            metodoSaldo,
            metodoSaldo == "EFECTIVO" ? efectivo : null));

    public Task<Result> CancelarAsync(long pedidoId, bool reembolsarEfectivo, string? motivo) =>
        _pedidoService.CancelarPedidoAsync(new CancelarPedidoRequestDto(
            pedidoId,
            _session.UsuarioId ?? 0,
            _session.SesionCajaId,
            reembolsarEfectivo,
            motivo));
}
