using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Shared.Abstractions;

public sealed record PaymentIntentRequest(
    int CajaId,
    int UsuarioId,
    string OrigenTipo,
    decimal Monto,
    string Descripcion,
    long? PagoVentaId = null,
    long? AbonoPedidoId = null,
    string? ReferenciaExterna = null);

public sealed record PaymentIntentResult(
    Guid IntencionPagoId,
    string? MpPaymentIntentId,
    long? MpPaymentId,
    string Estado,
    string? TipoTarjeta,
    string? Ultimos4Digitos,
    string? MpOrderPaymentId = null,
    string ApiVersion = "ORDERS_V1");

public interface IPaymentTerminalService
{
    Task<Result<PaymentIntentResult>> EnviarCobroAsync(
        PaymentIntentRequest request,
        CancellationToken cancellationToken = default);

    Task<Result<PaymentIntentResult>> ConsultarEstadoIntencionAsync(
        Guid intencionPagoId,
        CancellationToken cancellationToken = default);

    Task<Result> CancelarIntencionAsync(
        Guid intencionPagoId,
        CancellationToken cancellationToken = default);
}
