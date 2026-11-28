using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Inventory;

namespace TakiOneWUI.Presentation.Views.Inventory;

public sealed partial class InventoryPage : Page
{
    private readonly InventoryViewModel _vm;
    private readonly INavigationService _navigation;

    public InventoryPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<InventoryViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async void OnBuscarClick(object sender, RoutedEventArgs e) => await CargarAsync();

    private void OnNuevoProductoClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<ProductEditorPage>();

    private void OnEditarProductoClick(object sender, RoutedEventArgs e)
    {
        if (ProductsList.SelectedItem is ProductoDto prod)
            _navigation.Navigate<ProductEditorPage>(prod);
    }

    private async void OnCrearDeptoClick(object sender, RoutedEventArgs e)
    {
        var res = await _vm.CrearDepartamentoAsync(NuevoDeptoBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }
        ShowStatus($"Departamento '{res.Value!.Nombre}' creado (ID #{res.Value.DepartamentoId}).", InfoBarSeverity.Success);
        NuevoDeptoBox.Text = string.Empty;
    }

    private async void OnSumarStockClick(object sender, RoutedEventArgs e) => await AjustarAsync(true);
    private async void OnRestarStockClick(object sender, RoutedEventArgs e) => await AjustarAsync(false);

    private async Task AjustarAsync(bool incremento)
    {
        if (ProductsList.SelectedItem is not ProductoDto prod) return;
        if (!decimal.TryParse(AjusteCantBox.Text, out var cant) || cant <= 0m) return;

        var res = await _vm.AjustarStockAsync(prod.CodigoProducto, cant, incremento, AjusteMotivoBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Stock de '{prod.Nombre}' ajustado en Kardex.", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private async void OnDesactivarClick(object sender, RoutedEventArgs e)
    {
        if (ProductsList.SelectedItem is not ProductoDto prod) return;
        var res = await _vm.DesactivarProductoAsync(prod.CodigoProducto);
        if (res.IsSuccess)
        {
            ShowStatus($"Producto '{prod.Nombre}' desactivado.", InfoBarSeverity.Success);
            await CargarAsync();
        }
    }

    private async Task CargarAsync()
    {
        var prods = await _vm.BuscarProductosAsync(SearchBox.Text);
        if (prods.IsSuccess) ProductsList.ItemsSource = prods.Value;

        var alertas = await _vm.ObtenerAlertasAsync();
        if (alertas.IsSuccess)
        {
            var list = alertas.Value!;
            AlertasText.Text = list.Count == 0
                ? "Alertas de stock bajo: 0"
                : $"Alertas de stock bajo/agotado ({list.Count}): " + string.Join(" | ", list.Take(5).Select(a => $"{a.ProductoNombre} ({a.NivelAlerta}: {a.StockDisponible:0.###})"));
        }
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
