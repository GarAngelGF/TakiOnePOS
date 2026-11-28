using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Events;

namespace TakiOneWUI.Presentation.Services;

/// <summary>
/// Servicio ligero de notificaciones en vivo conectado al EventBus para avisos de stock bajo,
/// ventas completadas y actualizaciones de pedidos.
/// </summary>
public sealed class ToastNotificationService : IToastNotificationService, IDisposable
{
    private readonly List<IDisposable> _subscriptions = new();

    public event EventHandler<ToastNotificationItem>? NotificationRaised;

    public ToastNotificationService(IEventBus eventBus)
    {
        _subscriptions.Add(eventBus.Subscribe<StockBajoEvent>((evt, _) =>
        {
            Show(
                evt.NivelAlerta == "AGOTADO" ? "Producto Agotado" : "Stock Bajo",
                $"{evt.NombreProducto} ({evt.CodigoProducto}): disponible {evt.StockDisponible:0.###} (mín. {evt.StockMinimo:0.###})",
                evt.NivelAlerta == "AGOTADO" ? ToastSeverity.Error : ToastSeverity.Warning);
            return Task.CompletedTask;
        }));

        _subscriptions.Add(eventBus.Subscribe<VentaCompletadaEvent>((evt, _) =>
        {
            Show("Venta Registrada", $"Folio {evt.FolioVenta} por {evt.TotalVenta:C2} ({evt.MetodoPagoPrincipal})", ToastSeverity.Success);
            return Task.CompletedTask;
        }));

        _subscriptions.Add(eventBus.Subscribe<PedidoClienteActualizadoEvent>((evt, _) =>
        {
            Show("Pedido Actualizado", $"Folio {evt.FolioPedido} — Estado: {evt.EstadoActual} | Saldo: {evt.SaldoPendiente:C2}", ToastSeverity.Info);
            return Task.CompletedTask;
        }));
    }

    public void Show(string title, string message, ToastSeverity severity = ToastSeverity.Info)
    {
        NotificationRaised?.Invoke(this, new ToastNotificationItem(title, message, severity, DateTime.UtcNow));
    }

    public void Dispose()
    {
        foreach (var sub in _subscriptions)
            sub.Dispose();
        _subscriptions.Clear();
    }
}
