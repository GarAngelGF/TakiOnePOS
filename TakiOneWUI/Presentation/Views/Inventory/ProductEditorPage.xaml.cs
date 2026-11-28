using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Inventory;

namespace TakiOneWUI.Presentation.Views.Inventory;

public sealed partial class ProductEditorPage : Page
{
    private readonly ProductEditorViewModel _vm;
    private readonly INavigationService _navigation;

    public ProductEditorPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<ProductEditorViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var deptos = await _vm.ListarDepartamentosAsync();
        if (deptos.IsSuccess)
        {
            DepartamentoBox.ItemsSource = deptos.Value;
            if (deptos.Value!.Count > 0) DepartamentoBox.SelectedIndex = 0;
        }

        var margen = await _vm.ObtenerMargenDefaultAsync();
        if (margen.IsSuccess)
            MargenBox.Text = margen.Value.ToString("0.##");

        if (e.Parameter is ProductoDto prod)
        {
            CodigoBox.Text = prod.CodigoProducto;
            NombreBox.Text = prod.Nombre;
            DescripcionBox.Text = prod.Descripcion ?? string.Empty;
            EsServicioCheck.IsChecked = prod.EsServicio;
            CostoBox.Text = prod.CostoCompra.ToString("0.00");
            PrecioVentaBox.Text = prod.PrecioVenta.ToString("0.00");
            StockInicialBox.Text = prod.StockActual.ToString("0.###");
            StockMinimoBox.Text = prod.StockMinimo.ToString("0.###");
            PermiteMontoLibreCheck.IsChecked = prod.PermiteVentaPorMonto;
            ColorHexBox.Text = prod.ColorTarjetaHex;
            ImagenRutaBox.Text = prod.ImagenRuta ?? string.Empty;
        }
    }

    private void OnServicioToggled(object sender, RoutedEventArgs e)
    {
        if (StockPanel is null) return;
        var esSrv = EsServicioCheck.IsChecked == true;
        StockPanel.Visibility = esSrv ? Visibility.Collapsed : Visibility.Visible;
        if (esSrv) UnidadBox.SelectedIndex = 5; // SRV
    }

    private void OnGenerarCodigoClick(object sender, RoutedEventArgs e)
    {
        var fmt = (TipoCodigoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "EAN13";
        CodigoBox.Text = _vm.GenerarCodigo(fmt);
    }

    private void OnCalcularMargenClick(object sender, RoutedEventArgs e)
    {
        if (!decimal.TryParse(CostoBox.Text, out var costo) || !decimal.TryParse(MargenBox.Text, out var margen))
            return;

        var res = _vm.CalcularPrecio(costo, margen);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error en cálculo.", InfoBarSeverity.Warning);
            return;
        }

        PrecioVentaBox.Text = res.Value!.PrecioSugerido.ToString("0.00");
        MargenInfoText.Text = $"Precio sugerido: {res.Value.PrecioSugerido:C2} | Utilidad unitaria: {res.Value.UtilidadUnitaria:C2}";
    }

    private async void OnGuardarClick(object sender, RoutedEventArgs e)
    {
        if (DepartamentoBox.SelectedItem is not DepartamentoDto depto)
        {
            ShowStatus("Crea o selecciona un Departamento en la pantalla de Inventario primero.", InfoBarSeverity.Warning);
            return;
        }

        decimal.TryParse(CostoBox.Text, out var costo);
        decimal.TryParse(PrecioVentaBox.Text, out var precio);
        decimal.TryParse(StockInicialBox.Text, out var stockIni);
        decimal.TryParse(StockMinimoBox.Text, out var stockMin);

        var tipoCod = (TipoCodigoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "EAN13";
        var unidad = (UnidadBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "PZA";

        var res = await _vm.GuardarAsync(
            CodigoBox.Text,
            depto.DepartamentoId,
            NombreBox.Text,
            DescripcionBox.Text,
            tipoCod,
            EsServicioCheck.IsChecked == true,
            unidad,
            costo,
            precio,
            stockIni,
            stockMin,
            ImagenRutaBox.Text,
            ColorHexBox.Text,
            PermiteMontoLibreCheck.IsChecked == true);

        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Producto '{res.Value!.Nombre}' guardado con código {res.Value.CodigoProducto}.", InfoBarSeverity.Success);
        CodigoBox.Text = res.Value.CodigoProducto;
    }

    private void OnVolverClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<InventoryPage>();

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
