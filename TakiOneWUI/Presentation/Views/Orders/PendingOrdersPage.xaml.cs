using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Orders;

namespace TakiOneWUI.Presentation.Views.Orders;

public sealed partial class PendingOrdersPage : Page
{
    private readonly PendingOrdersViewModel _vm;
    private readonly IPosCheckoutModalService _checkoutModal;

    public PendingOrdersPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PendingOrdersViewModel>();
        _checkoutModal = App.GetRequiredService<IPosCheckoutModalService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await CargarAsync();

    private void OnOrderSelected(object sender, SelectionChangedEventArgs e)
    {
        if (OrdersList.SelectedItem is PendingOrderRowItem row)
        {
            var p = row.Pedido;
            SelectedOrderText.Text = $"Seleccionado: {p.FolioPedido} — {p.ClienteNombre} | Saldo pendiente: {p.SaldoPendiente:C2}";
            MontoAbonoBox.Text = p.SaldoPendiente > 0m ? p.SaldoPendiente.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty;
        }
    }

    private async Task CargarAsync()
    {
        var res = await _vm.ListarPendientesAsync();
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error cargando pedidos.", InfoBarSeverity.Error);
            return;
        }

        OrdersList.ItemsSource = res.Value!.Select(p => new PendingOrderRowItem(p)).ToList();
        SelectedOrderText.Text = "Selecciona un pedido para abonar, liquidar/entregar o cancelar.";
        MontoAbonoBox.Text = string.Empty;
    }

    private async void OnAbonarClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (OrdersList.SelectedItem is not PendingOrderRowItem row)
        {
            ShowStatus("Selecciona un pedido de la lista primero.", InfoBarSeverity.Warning);
            return;
        }

        var p = row.Pedido;
        if (p.SaldoPendiente <= 0m)
        {
            ShowStatus("Este pedido ya está liquidado. Pulsa 'Liquidar / Entregar Pedido' para entregarlo.", InfoBarSeverity.Informational);
            return;
        }

        if (!TryParseAmount(MontoAbonoBox.Text, out var monto) || monto <= 0m)
        {
            ShowStatus("Captura un monto de abono válido mayor a cero.", InfoBarSeverity.Warning);
            return;
        }

        if (monto > p.SaldoPendiente)
        {
            ShowStatus($"El abono ({monto:C2}) excede el saldo pendiente ({p.SaldoPendiente:C2}).", InfoBarSeverity.Warning);
            return;
        }

        var pago = await _checkoutModal.ShowCheckoutAsync(new PaymentCheckoutRequest(
            monto,
            Titulo: $"Cobrar Abono · {p.FolioPedido}",
            EtiquetaCancelar: "✕ Cancelar",
            EtiquetaConfirmar: "CONFIRMAR ABONO",
            MostrarReferenciaExterna: false));

        if (pago is null)
            return;

        CobrarAbonoBtn.IsEnabled = false;
        try
        {
            var res = await _vm.AbonarAsync(p, monto, pago.MetodoPagoCodigo, pago.EfectivoRecibido);
            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var cobro = res.Value!;
            var msg = $"Abono cobrado ({cobro.MontoCobrado:C2}). Saldo restante: {cobro.SaldoPendiente:C2}";
            ShowStatus(
                string.IsNullOrWhiteSpace(cobro.AvisoImpresion) ? msg : $"{msg}. {cobro.AvisoImpresion}",
                string.IsNullOrWhiteSpace(cobro.AvisoImpresion) ? InfoBarSeverity.Success : InfoBarSeverity.Warning);

            if (cobro.EsPagoEfectivo)
            {
                await _checkoutModal.ShowCashChangeAsync(
                    new CashChangeSummary(
                        "Abono en Efectivo Cobrado",
                        $"Pedido {cobro.FolioPedido} · Saldo restante: {cobro.SaldoPendiente:C2}",
                        cobro.MontoCobrado,
                        cobro.EfectivoRecibido,
                        cobro.CambioEntregado,
                        cobro.AvisoImpresion),
                    onReprintTicketAsync: () => _vm.ReimprimirComprobanteAsync(cobro));
            }

            await CargarAsync();
        }
        finally
        {
            CobrarAbonoBtn.IsEnabled = true;
        }
    }

    private async void OnEntregarClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (OrdersList.SelectedItem is not PendingOrderRowItem row)
        {
            ShowStatus("Selecciona un pedido de la lista primero.", InfoBarSeverity.Warning);
            return;
        }

        var p = row.Pedido;
        PaymentCheckoutResult? pago = null;

        if (p.SaldoPendiente > 0m)
        {
            pago = await _checkoutModal.ShowCheckoutAsync(new PaymentCheckoutRequest(
                p.SaldoPendiente,
                Titulo: $"Liquidar y Entregar · {p.FolioPedido}",
                EtiquetaCancelar: "✕ Cancelar",
                EtiquetaConfirmar: "COBRAR Y ENTREGAR",
                MostrarReferenciaExterna: false));

            if (pago is null)
                return;
        }

        EntregarPedidoBtn.IsEnabled = false;
        try
        {
            var res = await _vm.EntregarAsync(p, pago?.MetodoPagoCodigo, pago?.EfectivoRecibido);
            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var cobro = res.Value;
            var msg = $"Pedido {p.FolioPedido} liquidado y entregado correctamente.";
            ShowStatus(
                string.IsNullOrWhiteSpace(cobro?.AvisoImpresion) ? msg : $"{msg} {cobro!.AvisoImpresion}",
                string.IsNullOrWhiteSpace(cobro?.AvisoImpresion) ? InfoBarSeverity.Success : InfoBarSeverity.Warning);

            if (cobro is { EsPagoEfectivo: true })
            {
                await _checkoutModal.ShowCashChangeAsync(
                    new CashChangeSummary(
                        "Liquidación en Efectivo Cobrada",
                        $"Pedido {cobro.FolioPedido} entregado",
                        cobro.MontoCobrado,
                        cobro.EfectivoRecibido,
                        cobro.CambioEntregado,
                        cobro.AvisoImpresion),
                    onReprintTicketAsync: () => _vm.ReimprimirComprobanteAsync(cobro));
            }

            await CargarAsync();
        }
        finally
        {
            EntregarPedidoBtn.IsEnabled = true;
        }
    }

    private async void OnCancelarClick(object sender, RoutedEventArgs e)
    {
        if (OrdersList.SelectedItem is not PendingOrderRowItem row)
            return;

        var p = row.Pedido;
        var res = await _vm.CancelarAsync(p.PedidoClienteId, ReembolsarCheck.IsChecked == true, MotivoCancelBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        var invMsg = p.DescontarInventario ? "y stock reservado liberado" : "(sin afectación de inventario)";
        ShowStatus($"Pedido {p.FolioPedido} cancelado {invMsg}.", InfoBarSeverity.Success);
        MotivoCancelBox.Text = string.Empty;
        await CargarAsync();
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

    private sealed class PendingOrderRowItem
    {
        public PendingOrderRowItem(PedidoClienteDto pedido)
        {
            Pedido = pedido;
            var local = pedido.FechaCreacionUtc.Kind == DateTimeKind.Local
                ? pedido.FechaCreacionUtc
                : DateTime.SpecifyKind(pedido.FechaCreacionUtc, DateTimeKind.Utc).ToLocalTime();

            FolioPedido = pedido.FolioPedido;
            ClienteNombre = pedido.ClienteNombre;
            ClienteTelefono = pedido.ClienteTelefono;
            Estado = pedido.Estado;
            InventarioBadge = pedido.DescontarInventario ? "Stock reservado" : "Sin descontar inventario";
            TotalTexto = $"Total: {pedido.TotalPedido:C2}";
            AbonadoTexto = $"Abonado: {pedido.TotalAbonado:C2}";
            SaldoTexto = $"Saldo: {pedido.SaldoPendiente:C2}";
            FechaCreacionTexto = $"Creado: {local:dd/MM/yyyy HH:mm}";
        }

        public PedidoClienteDto Pedido { get; }
        public string FolioPedido { get; }
        public string ClienteNombre { get; }
        public string ClienteTelefono { get; }
        public string Estado { get; }
        public string InventarioBadge { get; }
        public string TotalTexto { get; }
        public string AbonadoTexto { get; }
        public string SaldoTexto { get; }
        public string FechaCreacionTexto { get; }
    }
}
