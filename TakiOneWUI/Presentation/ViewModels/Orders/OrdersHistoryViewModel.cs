using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Orders;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Orders;

public sealed class OrdersHistoryViewModel : ViewModelBase
{
    private readonly PedidoClienteService _pedidoService;
    private readonly ISessionContext _session;

    public OrdersHistoryViewModel(PedidoClienteService pedidoService, ISessionContext session)
    {
        _pedidoService = pedidoService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<PedidoClienteDto>>> ConsultarHistorialAsync(
        PeriodoHistorialPedidos periodo,
        DateTime? desde,
        DateTime? hasta) =>
        _pedidoService.ObtenerHistorialAsync(_session.SucursalId ?? 0, periodo, desde, hasta);
}
