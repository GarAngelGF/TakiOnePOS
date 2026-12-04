using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.PurchasesReturns;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.PurchasesReturns;

public sealed class ReturnsViewModel : ViewModelBase
{
    private readonly DevolucionService _devolucionService;
    private readonly ISessionContext _session;

    public ReturnsViewModel(
        DevolucionService devolucionService,
        ISessionContext session)
    {
        _devolucionService = devolucionService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<DevolucionDto>>> ListarDevolucionesAsync(DateTime? desdeUtc = null, DateTime? hastaUtc = null) =>
        _devolucionService.ListarAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc);

    public Task<Result<DevolucionDto>> RegistrarDevolucionAsync(
        string tipo,
        long documentoId,
        string codigoProducto,
        decimal cantidad,
        decimal montoUnitario,
        bool reingresa,
        bool afectaCaja,
        string motivo) =>
        _devolucionService.RegistrarDevolucionAsync(new RegistrarDevolucionRequestDto(
            _session.SucursalId ?? 0,
            _session.UsuarioId ?? 0,
            tipo,
            new[] { new ItemDevolucionRequestDto(codigoProducto, cantidad, montoUnitario, reingresa) },
            motivo,
            VentaId: tipo == "CLIENTE_VENTA" ? documentoId : null,
            PedidoClienteId: tipo == "CLIENTE_PEDIDO" ? documentoId : null,
            CompraId: tipo == "PROVEEDOR" ? documentoId : null,
            CajaId: afectaCaja ? _session.CajaId : null,
            AfectaCajaEfectivo: afectaCaja));
}
