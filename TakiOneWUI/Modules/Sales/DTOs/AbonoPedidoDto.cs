namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record RegistrarAbonoPedidoRequestDto(
    long PedidoClienteId,
    int CajaId,
    long SesionCajaId,
    int UsuarioId,
    string MetodoPagoCodigo,
    decimal MontoAbonado,
    decimal? MontoRecibido = null,
    string? ReferenciaExterna = null);

public sealed record AbonoPedidoDto(
    long AbonoPedidoId,
    long PedidoClienteId,
    long SesionCajaId,
    int UsuarioId,
    string MetodoPagoCodigo,
    string TipoAbono,
    decimal MontoAbonado,
    decimal? MontoRecibido,
    decimal CambioEntregado,
    string? ReferenciaExterna,
    DateTime FechaAbonoUtc,
    decimal SaldoPendienteRestante,
    string EstadoPedidoActual);
