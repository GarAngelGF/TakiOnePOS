using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Presentation.ViewModels.PurchasesReturns;

namespace TakiOneWUI.Presentation.Views.PurchasesReturns;

public sealed partial class PurchasesReturnsPage : Page
{
    private readonly PurchasesReturnsViewModel _vm;

    public PurchasesReturnsPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PurchasesReturnsViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        var provs = await _vm.ListarProveedoresAsync();
        if (provs.IsSuccess)
        {
            ProveedorBox.ItemsSource = provs.Value;
            if (provs.Value!.Count > 0) ProveedorBox.SelectedIndex = 0;
        }

        var compras = await _vm.ListarComprasAsync();
        if (compras.IsSuccess) ComprasList.ItemsSource = compras.Value;

        var devs = await _vm.ListarDevolucionesAsync();
        if (devs.IsSuccess) DevolucionesList.ItemsSource = devs.Value;
    }

    private async void OnRegistrarCompraClick(object sender, RoutedEventArgs e)
    {
        if (ProveedorBox.SelectedItem is not ProveedorDto prov)
        {
            ShowStatus("Crea o selecciona un proveedor primero.", InfoBarSeverity.Warning);
            return;
        }

        if (!decimal.TryParse(CompraCantBox.Text, out var cant) || !decimal.TryParse(CompraCostoBox.Text, out var costo))
            return;

        var res = await _vm.RegistrarCompraAsync(prov.ProveedorId, CompraCodigoBox.Text, cant, costo, PagadaCajaCheck.IsChecked == true, CompraFolioBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Compra #{res.Value!.CompraId} registrada por {res.Value.TotalCompra:C2}.", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private async void OnRegistrarDevolucionClick(object sender, RoutedEventArgs e)
    {
        var tipo = (TipoDevBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "CLIENTE_VENTA";
        if (!long.TryParse(DevDocIdBox.Text, out var docId) || !decimal.TryParse(DevCantBox.Text, out var cant) || !decimal.TryParse(DevMontoBox.Text, out var monto))
        {
            ShowStatus("Verifica el ID de documento, cantidad y monto unitario.", InfoBarSeverity.Warning);
            return;
        }

        var res = await _vm.RegistrarDevolucionAsync(tipo, docId, DevCodigoBox.Text, cant, monto, ReingresaCheck.IsChecked == true, AfectaCajaCheck.IsChecked == true, DevMotivoBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Devolución #{res.Value!.DevolucionId} registrada por {res.Value.MontoReembolsado:C2}.", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
