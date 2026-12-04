namespace TakiOneWUI.Modules.Reports.DTOs;

public sealed record LineaReportePedidoDto(
    long PedidoClienteId,
    string FolioPedido,
    string ClienteNombre,
    string ClienteTelefono,
    decimal TotalPedido,
    decimal TotalAbonado,
    decimal SaldoPendiente,
    DateTime FechaCreacionUtc,
    DateOnly? FechaEstimadaEntrega,
    DateTime? FechaEntregaRealUtc,
    string Estado,
    bool DescontarInventario = true);

public sealed record ReportePedidosDto(
    int SucursalId,
    int TotalPedidos,
    int PedidosPendientes,
    int PedidosEntregados,
    decimal SumaTotalPedidos,
    decimal SumaTotalAbonado,
    decimal SumaSaldoPendiente,
    IReadOnlyList<LineaReportePedidoDto> Lineas);
