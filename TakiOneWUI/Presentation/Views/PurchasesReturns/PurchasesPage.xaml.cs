using System.Collections.ObjectModel;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.PurchasesReturns;

namespace TakiOneWUI.Presentation.Views.PurchasesReturns;

public sealed partial class PurchasesPage : Page
{
    private readonly PurchasesViewModel _vm;
    private readonly INavigationService _navigation;
    private readonly ObservableCollection<PartidaCompraRow> _partidas = new();
    private IReadOnlyList<ProductoDto> _catalogo = Array.Empty<ProductoDto>();

    public PurchasesPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PurchasesViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
        PartidasList.ItemsSource = _partidas;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await CargarAsync();

    private void OnGoHistoryClick(object sender, RoutedEventArgs e) =>
        _navigation.NavigateByRoute("PurchasesHistory");

    private async Task CargarAsync()
    {
        var provs = await _vm.ListarProveedoresAsync();
        if (provs.IsSuccess)
        {
            ProveedorBox.ItemsSource = provs.Value;
            if (provs.Value!.Count > 0 && ProveedorBox.SelectedIndex < 0)
                ProveedorBox.SelectedIndex = 0;
        }

        var prods = await _vm.BuscarProductosAsync(null);
        if (prods.IsSuccess)
            _catalogo = prods.Value!;
    }

    private async void OnSearchProductChanged(object sender, TextChangedEventArgs e)
    {
        await FiltrarProductosAsync(SearchProductBox.Text);
    }

    private async void OnBuscarProductosClick(object sender, RoutedEventArgs e)
    {
        await FiltrarProductosAsync(SearchProductBox.Text);
    }

    private async Task FiltrarProductosAsync(string? term)
    {
        var t = term?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(t))
        {
            ProductSearchResultsList.Visibility = Visibility.Collapsed;
            ProductSearchResultsList.ItemsSource = null;
            return;
        }

        if (_catalogo.Count == 0)
        {
            var res = await _vm.BuscarProductosAsync(t);
            if (res.IsSuccess)
                _catalogo = res.Value!;
        }

        var matches = _catalogo
            .Where(p => p.Activo &&
                (p.Nombre.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                 p.CodigoProducto.Contains(t, StringComparison.OrdinalIgnoreCase)))
            .Take(15)
            .ToList();

        ProductSearchResultsList.ItemsSource = matches;
        ProductSearchResultsList.Visibility = matches.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnProductSuggestionClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not ProductoDto prod)
            return;

        CompraCodigoBox.Text = prod.CodigoProducto;
        CompraCostoBox.Text = prod.CostoCompra.ToString("0.00", CultureInfo.InvariantCulture);
        SearchProductBox.Text = prod.Nombre;
        ProductSearchResultsList.Visibility = Visibility.Collapsed;
    }

    private void OnAgregarPartidaClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        var codigo = CompraCodigoBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(codigo))
        {
            ShowStatus("Ingresa o selecciona el código del producto.", InfoBarSeverity.Warning);
            return;
        }

        if (!TryParseDecimal(CompraCantBox.Text, out var cant) || cant <= 0m ||
            !TryParseDecimal(CompraCostoBox.Text, out var costo) || costo < 0m)
        {
            ShowStatus("Verifica la cantidad (> 0) y el costo unitario (>= 0).", InfoBarSeverity.Warning);
            return;
        }

        var prodMatch = _catalogo.FirstOrDefault(p =>
            string.Equals(p.CodigoProducto, codigo, StringComparison.OrdinalIgnoreCase));

        var existente = _partidas.FirstOrDefault(p =>
            string.Equals(p.CodigoProducto, codigo, StringComparison.OrdinalIgnoreCase));

        if (existente is not null)
            _partidas.Remove(existente);

        var nuevaCantidad = (existente?.Cantidad ?? 0m) + cant;
        _partidas.Add(new PartidaCompraRow(
            codigo,
            prodMatch?.Nombre ?? $"Producto {codigo}",
            nuevaCantidad,
            costo));

        CompraCodigoBox.Text = string.Empty;
        CompraCantBox.Text = "1";
        CompraCostoBox.Text = "0.00";
        SearchProductBox.Text = string.Empty;
        ProductSearchResultsList.Visibility = Visibility.Collapsed;
        ActualizarResumenPartidas();
    }

    private void OnQuitarPartidaClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is PartidaCompraRow row)
        {
            _partidas.Remove(row);
            ActualizarResumenPartidas();
        }
    }

    private void OnVaciarPartidasClick(object sender, RoutedEventArgs e)
    {
        _partidas.Clear();
        ActualizarResumenPartidas();
    }

    private void ActualizarResumenPartidas()
    {
        PartidasHeaderText.Text = $"3. Partidas de la Compra ({_partidas.Count})";
        var total = _partidas.Sum(p => p.Subtotal);
        TotalCompraText.Text = total.ToString("C2");
    }

    private async void OnRegistrarCompraClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (ProveedorBox.SelectedItem is not ProveedorDto prov)
        {
            ShowStatus("Crea o selecciona un proveedor primero.", InfoBarSeverity.Warning);
            return;
        }

        // Si el usuario llenó código pero no pulsó "+ Agregar Partida", incorporarlo automáticamente si no hay partidas
        if (_partidas.Count == 0 && !string.IsNullOrWhiteSpace(CompraCodigoBox.Text))
        {
            OnAgregarPartidaClick(sender, e);
            if (_partidas.Count == 0)
                return;
        }

        if (_partidas.Count == 0)
        {
            ShowStatus("Agrega al menos un producto a la compra.", InfoBarSeverity.Warning);
            return;
        }

        var items = _partidas
            .Select(p => new ItemCompraRequestDto(p.CodigoProducto, p.Cantidad, p.CostoUnitario))
            .ToList();

        RegistrarCompraBtn.IsEnabled = false;
        try
        {
            var res = await _vm.RegistrarCompraMultipleAsync(
                prov.ProveedorId,
                items,
                PagadaCajaCheck.IsChecked == true,
                CompraFolioBox.Text,
                CompraNotasBox.Text);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            _partidas.Clear();
            if (ProveedorBox.Items.Count > 0)
                ProveedorBox.SelectedIndex = 0;
            CompraFolioBox.Text = string.Empty;
            CompraNotasBox.Text = string.Empty;
            CompraCodigoBox.Text = string.Empty;
            CompraCantBox.Text = "1";
            CompraCostoBox.Text = "0.00";
            SearchProductBox.Text = string.Empty;
            ProductSearchResultsList.ItemsSource = null;
            ProductSearchResultsList.Visibility = Visibility.Collapsed;
            PagadaCajaCheck.IsChecked = false;
            ActualizarResumenPartidas();
            _vm.LimpiarFormulario();

            ShowStatus($"Compra #{res.Value!.CompraId} registrada por {res.Value.TotalCompra:C2}.", InfoBarSeverity.Success);
            CompraFolioBox.Focus(FocusState.Programmatic);
        }
        finally
        {
            RegistrarCompraBtn.IsEnabled = true;
        }
    }

    private static bool TryParseDecimal(string? raw, out decimal value)
    {
        var t = raw?.Trim() ?? string.Empty;
        return decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out value)
            || decimal.TryParse(t, NumberStyles.Any, CultureInfo.CurrentCulture, out value);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }

    private sealed class PartidaCompraRow
    {
        public PartidaCompraRow(string codigoProducto, string nombreProducto, decimal cantidad, decimal costoUnitario)
        {
            CodigoProducto = codigoProducto;
            NombreProducto = nombreProducto;
            Cantidad = cantidad;
            CostoUnitario = costoUnitario;
            Subtotal = Math.Round(cantidad * costoUnitario, 2, MidpointRounding.AwayFromZero);
            CantidadYCostoTexto = $"{cantidad:0.###} × {costoUnitario:C2}";
            SubtotalTexto = Subtotal.ToString("C2");
        }

        public string CodigoProducto { get; }
        public string NombreProducto { get; }
        public decimal Cantidad { get; }
        public decimal CostoUnitario { get; }
        public decimal Subtotal { get; }
        public string CantidadYCostoTexto { get; }
        public string SubtotalTexto { get; }
    }
}
