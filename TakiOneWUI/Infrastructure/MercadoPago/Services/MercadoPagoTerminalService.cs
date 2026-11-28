using TakiOneWUI.Infrastructure.MercadoPago.Gateway;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.MercadoPago.Services;

/// <summary>
/// Adaptador de terminal Mercado Pago Point migrado a la Orders API (/v1/orders) a través del
/// backend confidencial TakiOne.MpGateway.Api (con auto-refresh de tokens y sin secretos en desktop).
/// </summary>
public sealed class MercadoPagoTerminalService : IPaymentTerminalService
{
    private readonly MercadoPagoGatewayClient _gateway;

    public MercadoPagoTerminalService(MercadoPagoGatewayClient gateway)
    {
        _gateway = gateway;
    }

    public async Task<Result<PaymentIntentResult>> EnviarCobroAsync(
        PaymentIntentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.Monto <= 0m)
            return Result.Fail<PaymentIntentResult>(ErrorCodes.ValidationError, "El monto a enviar a la terminal debe ser mayor a cero.");

        var resp = await _gateway.CreatePointOrderAsync(
            request.CajaId,
            request.UsuarioId,
            request.OrigenTipo,
            request.Monto,
            request.Descripcion,
            request.PagoVentaId,
            request.AbonoPedidoId,
            request.ReferenciaExterna,
            null,
            cancellationToken).ConfigureAwait(false);

        if (resp.IsFailure)
        {
            return Result.Fail<PaymentIntentResult>(
                ErrorCodes.PaymentTerminalUnavailable,
                $"Error al enviar orden Point ({resp.ErrorMessage}). Puedes continuar cobrando en efectivo.");
        }

        return Result.Ok(MapOrderResult(resp.Value!));
    }

    public async Task<Result<PaymentIntentResult>> ConsultarEstadoIntencionAsync(
        Guid intencionPagoId,
        CancellationToken cancellationToken = default)
    {
        var resp = await _gateway.GetPointOrderStatusAsync(intencionPagoId, cancellationToken).ConfigureAwait(false);
        return resp.IsSuccess
            ? Result.Ok(MapOrderResult(resp.Value!))
            : Result.Fail<PaymentIntentResult>(resp.ErrorCode!, resp.ErrorMessage!);
    }

    public async Task<Result> CancelarIntencionAsync(
        Guid intencionPagoId,
        CancellationToken cancellationToken = default)
    {
        var resp = await _gateway.CancelPointOrderAsync(intencionPagoId, 0, cancellationToken).ConfigureAwait(false);
        return resp.IsSuccess
            ? Result.Ok()
            : Result.Fail(resp.ErrorCode!, resp.ErrorMessage!);
    }

    private static PaymentIntentResult MapOrderResult(MpPointOrderDto dto) => new(
        dto.IntencionPagoId,
        dto.MpOrderId,
        dto.MpPaymentId,
        dto.Estado,
        dto.TipoTarjeta,
        dto.Ultimos4Digitos,
        dto.MpOrderPaymentId,
        dto.ApiVersion);
}
