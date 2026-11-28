namespace TakiOneWUI.Modules.Sales.DTOs;

public enum PeriodoHistorialPedidos
{
    Dia,
    Semana,
    Mes,
    Ultimos3Meses,
    Personalizado
}

public sealed record CrearPedidoClienteRequestDto(
    int NegocioId,
    int SucursalId,
    int CajaId,
    long SesionCajaId,
    int UsuarioId,
    string ClienteNombreCompleto,
    string ClienteTelefono,
    DateOnly FechaEstimadaEntrega,
    IReadOnlyList<ItemVentaRequestDto> Items,
    decimal MontoAnticipo,
    string MetodoPagoAnticipo,
    decimal? MontoRecibidoEfectivo = null,
    string? ReferenciaExternaPago = null,
    decimal DescuentoRapidoGlobal = 0m,
    bool EvaluarPromocionesAutomaticas = true,
    string? Observaciones = null,
    string? ClienteNotas = null);

public sealed record PedidoClienteDto(
    long PedidoClienteId,
    int SucursalId,
    string FolioPedido,
    string ClienteNombre,
    string ClienteTelefono,
    decimal TotalPedido,
    decimal TotalAbonado,
    decimal SaldoPendiente,
    DateTime FechaCreacionUtc,
    DateOnly FechaEstimadaEntrega,
    DateTime? FechaEntregaRealUtc,
    string Estado);

public sealed record EntregarPedidoRequestDto(
    long PedidoClienteId,
    int CajaId,
    long SesionCajaId,
    int UsuarioEntregaId,
    string? MetodoPagoSaldoRestante = null,
    decimal? MontoRecibidoEfectivo = null,
    string? ReferenciaExterna = null);

public sealed record CancelarPedidoRequestDto(
    long PedidoClienteId,
    int UsuarioId,
    long? SesionCajaId = null,
    bool ReembolsarAbonosEnEfectivo = false,
    string? Motivo = null);
