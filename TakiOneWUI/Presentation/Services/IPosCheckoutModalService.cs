using TakiOneWUI.Presentation.Controls;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.Services;

public sealed record PaymentCheckoutRequest(
    decimal TotalACobrar,
    string Titulo = "Cobrar Venta",
    string EtiquetaCancelar = "✕ Volver",
    string EtiquetaConfirmar = "CONFIRMAR COBRO",
    bool MostrarReferenciaExterna = true);

public sealed record PaymentCheckoutResult(
    string MetodoPagoCodigo,
    decimal TotalACobrar,
    decimal? EfectivoRecibido,
    decimal Cambio,
    string? ReferenciaExterna);

public sealed record CashChangeSummary(
    string Titulo,
    string? SubtituloFolio,
    decimal TotalCobrado,
    decimal EfectivoRecibido,
    decimal CambioEntregar,
    string? AvisoImpresion = null);

public interface IPosCheckoutModalService
{
    void Attach(PaymentCheckoutModal checkoutModal, CashChangeModal cashChangeModal);

    Task<PaymentCheckoutResult?> ShowCheckoutAsync(PaymentCheckoutRequest request);

    Task ShowCashChangeAsync(
        CashChangeSummary summary,
        Func<Task<Result>>? onReprintTicketAsync = null);
}

public sealed class PosCheckoutModalService : IPosCheckoutModalService
{
    private PaymentCheckoutModal? _checkoutModal;
    private CashChangeModal? _cashChangeModal;

    public void Attach(PaymentCheckoutModal checkoutModal, CashChangeModal cashChangeModal)
    {
        _checkoutModal = checkoutModal;
        _cashChangeModal = cashChangeModal;
    }

    public Task<PaymentCheckoutResult?> ShowCheckoutAsync(PaymentCheckoutRequest request)
    {
        if (_checkoutModal is null)
            return Task.FromResult<PaymentCheckoutResult?>(null);

        return _checkoutModal.ShowAsync(request);
    }

    public Task ShowCashChangeAsync(
        CashChangeSummary summary,
        Func<Task<Result>>? onReprintTicketAsync = null)
    {
        if (_cashChangeModal is null)
            return Task.CompletedTask;

        return _cashChangeModal.ShowAsync(summary, onReprintTicketAsync);
    }
}
