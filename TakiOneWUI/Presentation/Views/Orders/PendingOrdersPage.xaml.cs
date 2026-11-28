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
    private readonly INavigationService _navigation;

    public PendingOrdersPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PendingOrdersViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await CargarAsync();

    private void OnGoHistoryClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<OrdersHistoryPage>();

    private void OnOrderSelected(object sender, SelectionChangedEventArgs e)
    {
        if (OrdersList.SelectedItem is PedidoClienteDto p)
        {
            SelectedOrderText.Text = $"Seleccionado: {p.FolioPedido} — {p.ClienteNombre} | Saldo pendiente: {p.SaldoPendiente:C2}";
            MontoAbonoBox.Text = p.SaldoPendiente.ToString("0.00");
            EfectivoBox.Text = p.SaldoPendiente.ToString("0.00");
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
        OrdersList.ItemsSource = res.Value;
    }

    private async void OnAbonarClick(object sender, RoutedEventArgs e)
    {
        if (OrdersList.SelectedItem is not PedidoClienteDto p) return;
        if (!decimal.TryParse(MontoAbonoBox.Text, out var monto) || monto <= 0m)
        {
            ShowStatus("Monto de abono inválido.", InfoBarSeverity.Warning);
            return;
        }

        var metodo = (MetodoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "EFECTIVO";
        decimal? ef = decimal.TryParse(EfectivoBox.Text, out var efVal) ? efVal : null;

        var res = await _vm.AbonarAsync(p.PedidoClienteId, monto, metodo, ef);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Abono registrado ({res.Value!.TipoAbono}). Saldo restante: {res.Value.SaldoPendienteRestante:C2} | Cambio: {res.Value.CambioEntregado:C2}", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private async void OnEntregarClick(object sender, RoutedEventArgs e)
    {
        if (OrdersList.SelectedItem is not PedidoClienteDto p) return;
        var metodo = p.SaldoPendiente > 0m ? ((MetodoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "EFECTIVO") : null;
        decimal? ef = decimal.TryParse(EfectivoBox.Text, out var efVal) ? efVal : null;

        var res = await _vm.EntregarAsync(p.PedidoClienteId, metodo, ef);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Pedido {res.Value!.FolioPedido} entregado correctamente.", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private async void OnCancelarClick(object sender, RoutedEventArgs e)
    {
        if (OrdersList.SelectedItem is not PedidoClienteDto p) return;
        var res = await _vm.CancelarAsync(p.PedidoClienteId, ReembolsarCheck.IsChecked == true, MotivoCancelBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Pedido {p.FolioPedido} cancelado y stock reservado liberado.", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
