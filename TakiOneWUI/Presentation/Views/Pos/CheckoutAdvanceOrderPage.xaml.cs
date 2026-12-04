using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Pos;

namespace TakiOneWUI.Presentation.Views.Pos;

public sealed partial class CheckoutAdvanceOrderPage : Page
{
    private readonly CheckoutAdvanceOrderViewModel _vm;
    private readonly INavigationService _navigation;
    private readonly IPosCheckoutModalService _checkoutModal;
    private decimal _totalEstimado;

    public CheckoutAdvanceOrderPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CheckoutAdvanceOrderViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
        _checkoutModal = App.GetRequiredService<IPosCheckoutModalService>();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        CartList.ItemsSource = null;
        CartList.ItemsSource = _vm.Cart.Items;
        _totalEstimado = Math.Max(0m, _vm.Cart.Items.Sum(i => i.Subtotal) - _vm.Cart.DescuentoRapidoGlobal);
        CartInfoText.Text = _vm.Cart.Items.Count > 0
            ? $"Artículos en carrito: {_vm.Cart.Items.Count} | Total estimado: {_totalEstimado:C2}"
            : "El carrito está vacío. Regresa al Punto de Venta para agregar productos.";
    }

    private void OnVolverPosClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<PosMainPage>();

    private async void OnConfirmarClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;

        if (_vm.Cart.Items.Count == 0)
        {
            ShowStatus("Agrega productos desde el Punto de Venta antes de registrar un pedido.", InfoBarSeverity.Warning);
            return;
        }

        var nombre = ClienteNombreBox.Text?.Trim() ?? string.Empty;
        if (nombre.Length < 2)
        {
            ShowStatus("El nombre del cliente es obligatorio (mínimo 2 caracteres).", InfoBarSeverity.Warning);
            return;
        }

        var telefono = ClienteTelefonoBox.Text?.Trim() ?? string.Empty;
        if (telefono.Length < 7)
        {
            ShowStatus("El teléfono de contacto debe tener al menos 7 dígitos.", InfoBarSeverity.Warning);
            return;
        }

        if (!TryParseAmount(AnticipoBox.Text, out var anticipo) || anticipo <= 0m)
        {
            ShowStatus("Ingresa un monto de anticipo mayor a cero.", InfoBarSeverity.Warning);
            return;
        }

        if (_totalEstimado > 0m && anticipo > _totalEstimado)
        {
            ShowStatus($"El anticipo ({anticipo:C2}) no puede superar el total estimado ({_totalEstimado:C2}).", InfoBarSeverity.Warning);
            return;
        }

        // Abrir la MISMA ventana unificada de cobro que en Punto de Venta (sin campo de referencia externa manual)
        var pago = await _checkoutModal.ShowCheckoutAsync(new PaymentCheckoutRequest(
            anticipo,
            Titulo: "Cobrar Anticipo de Pedido",
            EtiquetaCancelar: "✕ Cancelar",
            EtiquetaConfirmar: "CONFIRMAR ANTICIPO",
            MostrarReferenciaExterna: false));

        if (pago is null)
            return;

        var descontarInventario = NoDescontarInventarioCheck.IsChecked != true;

        ConfirmarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.RegistrarPedidoAsync(
                nombre,
                telefono,
                anticipo,
                pago.MetodoPagoCodigo,
                pago.EfectivoRecibido,
                ObservacionesBox.Text,
                descontarInventario);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var data = res.Value!;
            var ped = data.Pedido;

            CartList.ItemsSource = null;
            _totalEstimado = 0m;
            CartInfoText.Text = "Carrito vacío.";
            AnticipoBox.Text = string.Empty;
            ObservacionesBox.Text = string.Empty;
            NoDescontarInventarioCheck.IsChecked = false;

            var invTag = ped.DescontarInventario ? "Stock reservado" : "Sin descontar inventario";
            var msg = $"Pedido {ped.FolioPedido} registrado ({invTag}). Total: {ped.TotalPedido:C2} | Anticipo: {ped.TotalAbonado:C2} | Saldo: {ped.SaldoPendiente:C2}";
            if (!string.IsNullOrWhiteSpace(data.AvisoImpresion))
                ShowStatus($"{msg}. {data.AvisoImpresion}", InfoBarSeverity.Warning);
            else
                ShowStatus(msg, InfoBarSeverity.Success);

            if (data.EsPagoEfectivo)
            {
                await _checkoutModal.ShowCashChangeAsync(
                    new CashChangeSummary(
                        "Anticipo en Efectivo Cobrado",
                        $"Pedido {ped.FolioPedido} · Saldo pendiente: {ped.SaldoPendiente:C2}",
                        data.MontoAnticipoCobrado,
                        data.EfectivoRecibido,
                        data.CambioEntregado,
                        data.AvisoImpresion),
                    onReprintTicketAsync: () => _vm.ReimprimirComprobanteAsync(data));
            }
        }
        finally
        {
            ConfirmarBtn.IsEnabled = true;
        }
    }

    private static bool TryParseAmount(string? raw, out decimal value)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = 0m;
            return false;
        }

        var trimmed = raw.Trim();
        return decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.InvariantCulture, out value)
            || decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.CurrentCulture, out value);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
