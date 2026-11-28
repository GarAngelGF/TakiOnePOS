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

    public CheckoutAdvanceOrderPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CheckoutAdvanceOrderViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
        FechaEntregaPicker.Date = DateTimeOffset.Now.AddDays(3);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        CartList.ItemsSource = null;
        CartList.ItemsSource = _vm.Cart.Items;
        var total = Math.Max(0m, _vm.Cart.Items.Sum(i => i.Subtotal) - _vm.Cart.DescuentoRapidoGlobal);
        CartInfoText.Text = $"Artículos en carrito: {_vm.Cart.Items.Count} | Total estimado: {total:C2}";
    }

    private void OnVolverPosClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<PosMainPage>();

    private async void OnConfirmarClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (!decimal.TryParse(AnticipoBox.Text, out var anticipo) || anticipo <= 0m)
        {
            ShowStatus("Ingresa un monto de anticipo válido.", InfoBarSeverity.Warning);
            return;
        }

        var metodo = (MetodoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "EFECTIVO";
        decimal? efectivo = null;
        if (metodo == "EFECTIVO")
        {
            if (!decimal.TryParse(EfectivoRecibidoBox.Text, out var ef))
            {
                ShowStatus("Ingresa el efectivo entregado para el anticipo.", InfoBarSeverity.Warning);
                return;
            }
            efectivo = ef;
        }

        var fechaEntrega = DateOnly.FromDateTime(FechaEntregaPicker.Date.DateTime);

        ConfirmarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.RegistrarPedidoAsync(
                ClienteNombreBox.Text,
                ClienteTelefonoBox.Text,
                fechaEntrega,
                anticipo,
                metodo,
                efectivo,
                string.IsNullOrWhiteSpace(ReferenciaBox.Text) ? null : ReferenciaBox.Text,
                ObservacionesBox.Text);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var ped = res.Value!;
            ShowStatus($"Pedido {ped.FolioPedido} registrado. Total: {ped.TotalPedido:C2} | Anticipo: {ped.TotalAbonado:C2} | Saldo: {ped.SaldoPendiente:C2}", InfoBarSeverity.Success);
            CartList.ItemsSource = null;
            CartInfoText.Text = "Carrito vacío.";
        }
        finally
        {
            ConfirmarBtn.IsEnabled = true;
        }
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
