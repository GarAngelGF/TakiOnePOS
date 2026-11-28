using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Presentation.ViewModels.Suppliers;

namespace TakiOneWUI.Presentation.Views.Suppliers;

public sealed partial class PurchaseOrdersPage : Page
{
    private readonly PurchaseOrdersViewModel _vm;

    public PurchaseOrdersPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PurchaseOrdersViewModel>();
        FechaEntregaPicker.Date = DateTimeOffset.Now.AddDays(5);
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

        var list = await _vm.ListarOrdenesAsync();
        if (list.IsSuccess) OrdersList.ItemsSource = list.Value;
    }

    private async void OnCrearClick(object sender, RoutedEventArgs e)
    {
        if (ProveedorBox.SelectedItem is not ProveedorDto prov) return;
        if (!decimal.TryParse(CantidadBox.Text, out var cant) || !decimal.TryParse(CostoBox.Text, out var costo)) return;

        var res = await _vm.CrearOrdenAsync(prov.ProveedorId, CodigoBox.Text, cant, costo, DateOnly.FromDateTime(FechaEntregaPicker.Date.DateTime), ObsBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Orden {res.Value!.FolioOrden} creada.", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private async void OnEnviadaClick(object sender, RoutedEventArgs e) => await CambiarEstadoAsync("ENVIADA");
    private async void OnRecibidaClick(object sender, RoutedEventArgs e) => await CambiarEstadoAsync("RECIBIDA");
    private async void OnCancelarClick(object sender, RoutedEventArgs e) => await CambiarEstadoAsync("CANCELADA");

    private async Task CambiarEstadoAsync(string estado)
    {
        if (OrdersList.SelectedItem is not OrdenCompraDto o) return;
        var res = await _vm.CambiarEstadoAsync(o.OrdenCompraId, estado);
        if (res.IsSuccess)
        {
            ShowStatus($"Orden {o.FolioOrden} -> {estado}.", InfoBarSeverity.Success);
            await CargarAsync();
        }
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
