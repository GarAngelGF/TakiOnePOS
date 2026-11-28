using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Pos;

namespace TakiOneWUI.Presentation.Views.Pos;

public sealed partial class PosMainPage : Page
{
    private readonly PosMainViewModel _vm;
    private readonly INavigationService _navigation;
    private decimal _promoDiscountPreview;

    public PosMainPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PosMainViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarProductosAsync(null);
        RefrescarCarritoUi();
    }

    private async void OnSearchClick(object sender, RoutedEventArgs e) =>
        await CargarProductosAsync(SearchBox.Text);

    private async void OnLoadAllClick(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        await CargarProductosAsync(null);
    }

    private async Task CargarProductosAsync(string? term)
    {
        var res = await _vm.BuscarProductosAsync(term);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error cargando productos.", InfoBarSeverity.Error);
            return;
        }
        ProductsList.ItemsSource = res.Value;
    }

    private async void OnAddSelectedProductClick(object sender, RoutedEventArgs e)
    {
        if (ProductsList.SelectedItem is not ProductoDto prod)
        {
            ShowStatus("Selecciona un producto de la lista.", InfoBarSeverity.Warning);
            return;
        }

        if (!decimal.TryParse(CantidadBox.Text, out var cant) || cant <= 0m)
        {
            ShowStatus("Cantidad inválida.", InfoBarSeverity.Warning);
            return;
        }

        if (!decimal.TryParse(DescItemBox.Text, out var descItem) || descItem < 0m)
            descItem = 0m;

        var precio = prod.PrecioVentaSucursal ?? prod.PrecioVenta;
        _vm.Cart.Items.Add(new CartLineModel
        {
            CodigoProducto = prod.CodigoProducto,
            NombreProducto = prod.Nombre,
            Cantidad = cant,
            PrecioUnitario = precio,
            DescuentoRapidoItem = descItem
        });

        await EvaluarPromosYActualizarAsync();
    }

    private async void OnRemoveLineClick(object sender, RoutedEventArgs e)
    {
        if (CartList.SelectedItem is CartLineModel line)
        {
            _vm.Cart.Items.Remove(line);
            await EvaluarPromosYActualizarAsync();
        }
    }

    private void OnClearCartClick(object sender, RoutedEventArgs e)
    {
        _vm.Cart.Clear();
        _promoDiscountPreview = 0m;
        DescGlobalBox.Text = "0";
        RefrescarCarritoUi();
    }

    private async void OnEvalPromosClick(object sender, RoutedEventArgs e) =>
        await EvaluarPromosYActualizarAsync();

    private void OnTotalsInputChanged(object sender, TextChangedEventArgs e) =>
        ActualizarResumenTotales();

    private void OnMetodoChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EfectivoBox is null || ReferenciaBox is null) return;
        var metodo = (MetodoPagoBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        EfectivoBox.Visibility = metodo == "EFECTIVO" ? Visibility.Visible : Visibility.Collapsed;
        ReferenciaBox.Visibility = metodo != "EFECTIVO" ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task EvaluarPromosYActualizarAsync()
    {
        var eval = await _vm.EvaluarPromocionesAsync();
        _promoDiscountPreview = eval.TotalDescuentoPromociones;
        RefrescarCarritoUi();
    }

    private void RefrescarCarritoUi()
    {
        CartList.ItemsSource = null;
        CartList.ItemsSource = _vm.Cart.Items;
        ActualizarResumenTotales();
    }

    private void ActualizarResumenTotales()
    {
        if (TotalsSummaryText is null) return;
        var subtotal = _vm.Cart.Items.Sum(i => i.Subtotal);
        if (!decimal.TryParse(DescGlobalBox.Text, out var descGlobal) || descGlobal < 0m)
            descGlobal = 0m;
        _vm.Cart.DescuentoRapidoGlobal = descGlobal;

        var descPromo = Math.Min(_promoDiscountPreview, Math.Max(0m, subtotal - descGlobal));
        var total = Math.Max(0m, subtotal - descGlobal - descPromo);
        TotalsSummaryText.Text = $"Subtotal: {subtotal:C2} | Desc. Global: {descGlobal:C2} | Promos: {descPromo:C2} | TOTAL: {total:C2}";
    }

    private async void OnCobrarClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (_vm.Cart.Items.Count == 0)
        {
            ShowStatus("Agrega al menos un producto al carrito.", InfoBarSeverity.Warning);
            return;
        }

        var metodo = (MetodoPagoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "EFECTIVO";
        if (!decimal.TryParse(DescGlobalBox.Text, out var descGlobal) || descGlobal < 0m)
            descGlobal = 0m;

        decimal? efectivo = null;
        if (metodo == "EFECTIVO")
        {
            if (!decimal.TryParse(EfectivoBox.Text, out var efParsed))
            {
                ShowStatus("Ingresa el efectivo entregado por el cliente.", InfoBarSeverity.Warning);
                return;
            }
            efectivo = efParsed;
        }

        CobrarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.CobrarAsync(metodo, descGlobal, efectivo, string.IsNullOrWhiteSpace(ReferenciaBox.Text) ? null : ReferenciaBox.Text);
            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var v = res.Value!;
            ShowStatus($"Venta {v.FolioVenta} completada. Total: {v.TotalVenta:C2} | Cambio: {v.CambioTotal:C2}", InfoBarSeverity.Success);
            EfectivoBox.Text = string.Empty;
            ReferenciaBox.Text = string.Empty;
            DescGlobalBox.Text = "0";
            _promoDiscountPreview = 0m;
            RefrescarCarritoUi();
            await CargarProductosAsync(SearchBox.Text);
        }
        finally
        {
            CobrarBtn.IsEnabled = true;
        }
    }

    private void OnGoAdvanceOrderClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<CheckoutAdvanceOrderPage>();

    private void OnGoCashSessionClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<CashSessionPage>();

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
