using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Inventory.Calculators;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Inventory;

namespace TakiOneWUI.Presentation.Views.Inventory;

public sealed partial class ProductEditorPage : Page
{
    private sealed record SubdepartamentoOption(int? DepartamentoId, string Nombre);

    private readonly ProductEditorViewModel _vm;
    private readonly INavigationService _navigation;

    private IReadOnlyList<DepartamentoDto> _todosDepartamentos = Array.Empty<DepartamentoDto>();
    private ProductoDto? _productoEditando;
    private string? _imagenRutaActual;
    private decimal _margenDefaultNegocio = 30m;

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
            _todosDepartamentos = deptos.Value!;
            var raices = _todosDepartamentos
                .Where(d => !d.EsSubdepartamento)
                .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            DepartamentoBox.ItemsSource = raices;
            if (raices.Count > 0)
                DepartamentoBox.SelectedIndex = 0;
        }

        var cfgPrecio = await _vm.ObtenerConfigPrecioAsync();
        if (cfgPrecio.IsSuccess)
        {
            _margenDefaultNegocio = cfgPrecio.Value.MargenDefault;
            MargenBox.Text = _margenDefaultNegocio.ToString("0.##");
            MargenInfoText.Text = $"Redondeo activo: {CalculadoraMargenService.ObtenerDescripcionModoRedondeo(cfgPrecio.Value.ModoRedondeoPrecio)}";
        }

        if (e.Parameter is ProductoDto prod)
        {
            _productoEditando = prod;
            EditorTitleText.Text = "Editar Producto";
            EditorSubTitleText.Text = $"Código {prod.CodigoProducto} · {prod.DepartamentoNombre}";

            CodigoBox.Text = prod.CodigoProducto;
            CodigoBox.IsReadOnly = true;
            CodigoBox.Header = "Código";
            GenerarCodigoBtn.Visibility = Visibility.Collapsed;

            SeleccionarComboPorTexto(TipoCodigoBox, prod.TipoCodigoBarras);
            SeleccionarComboPorTexto(UnidadBox, prod.UnidadMedida);

            NombreBox.Text = prod.Nombre;
            DescripcionBox.Text = prod.Descripcion ?? string.Empty;
            EsServicioCheck.IsChecked = prod.EsServicio;
            StockPanel.Visibility = prod.EsServicio ? Visibility.Collapsed : Visibility.Visible;
            CostoBox.Text = prod.CostoCompra.ToString("0.00");
            PrecioVentaBox.Text = prod.PrecioVenta.ToString("0.00");
            StockInicialBox.Header = "Stock actual";
            StockInicialBox.IsReadOnly = true;
            StockInicialBox.Text = prod.StockActual.ToString("0.###");
            StockMinimoBox.Text = prod.StockMinimo.ToString("0.###");
            PermiteMontoLibreCheck.IsChecked = prod.PermiteVentaPorMonto;
            _imagenRutaActual = prod.ImagenRuta;
            SeleccionarJerarquiaDepartamento(prod.DepartamentoId);

            DesactivarBtn.Visibility = Visibility.Visible;
            GuardarBtn.Content = "Guardar Cambios";
        }
        else
        {
            LimpiarFormularioCaptura();
        }

        ActualizarPreviewImagen();
    }

    private static void SeleccionarComboPorTexto(ComboBox box, string valor)
    {
        for (int i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is ComboBoxItem item &&
                string.Equals(item.Content?.ToString(), valor, StringComparison.OrdinalIgnoreCase))
            {
                box.SelectedIndex = i;
                return;
            }
        }
    }

    private void SeleccionarJerarquiaDepartamento(int departamentoId)
    {
        var asignado = _todosDepartamentos.FirstOrDefault(d => d.DepartamentoId == departamentoId);
        if (asignado is null)
            return;

        if (DepartamentoBox.ItemsSource is not IReadOnlyList<DepartamentoDto> raices)
            return;

        var rootId = asignado.DepartamentoPadreId ?? asignado.DepartamentoId;
        var rootMatch = raices.FirstOrDefault(r => r.DepartamentoId == rootId);
        if (rootMatch is not null)
        {
            DepartamentoBox.SelectedItem = rootMatch;
            PoblarSubdepartamentosParaRaiz(rootMatch.DepartamentoId, asignado.EsSubdepartamento ? asignado.DepartamentoId : null);
        }
    }

    private void OnRootDepartamentoChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DepartamentoBox.SelectedItem is DepartamentoDto raiz)
            PoblarSubdepartamentosParaRaiz(raiz.DepartamentoId, null);
    }

    private void PoblarSubdepartamentosParaRaiz(int rootId, int? subdeptoSeleccionarId)
    {
        var opciones = new List<SubdepartamentoOption>
        {
            new(null, "(Ninguno — departamento principal)")
        };

        var hijos = _todosDepartamentos
            .Where(d => d.DepartamentoPadreId == rootId)
            .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase);

        foreach (var h in hijos)
            opciones.Add(new SubdepartamentoOption(h.DepartamentoId, h.Nombre));

        SubdepartamentoBox.ItemsSource = opciones;
        SubdepartamentoBox.IsEnabled = opciones.Count > 1;

        var selected = subdeptoSeleccionarId.HasValue
            ? opciones.FirstOrDefault(o => o.DepartamentoId == subdeptoSeleccionarId.Value) ?? opciones[0]
            : opciones[0];
        SubdepartamentoBox.SelectedItem = selected;
    }

    private async void OnSelectImageClick(object sender, RoutedEventArgs e)
    {
        var picked = await ImagePickerHelper.PickImageFilePathAsync();
        if (string.IsNullOrWhiteSpace(picked))
            return;

        var res = await _vm.GuardarImagenProductoAsync(picked, _imagenRutaActual);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo guardar la imagen local.", InfoBarSeverity.Error);
            return;
        }

        _imagenRutaActual = res.Value;
        ActualizarPreviewImagen();
    }

    private void OnRemoveImageClick(object sender, RoutedEventArgs e)
    {
        _vm.EliminarImagenLocal(_imagenRutaActual);
        _imagenRutaActual = null;
        ActualizarPreviewImagen();
    }

    private void ActualizarPreviewImagen()
    {
        var abs = _vm.ResolverRutaImagen(_imagenRutaActual);
        var bmp = ImagePickerHelper.TryLoadBitmapImage(abs, decodePixelWidth: 180);
        ProductImgPreview.Source = bmp;
        ProductImgPlaceholder.Visibility = bmp is null ? Visibility.Visible : Visibility.Collapsed;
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
        if (!TryParseDecimal(CostoBox.Text, out var costo) || !TryParseDecimal(MargenBox.Text, out var margen))
            return;

        var res = _vm.CalcularPrecio(costo, margen);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error en cálculo.", InfoBarSeverity.Warning);
            return;
        }

        PrecioVentaBox.Text = res.Value!.PrecioSugerido.ToString("0.00");
        var regla = CalculadoraMargenService.ObtenerDescripcionModoRedondeo(res.Value.ModoRedondeoAplicado);
        MargenInfoText.Text = $"Sugerido: {res.Value.PrecioSugerido:C2} (base: {res.Value.PrecioSinRedondear:C2}) | Utilidad: {res.Value.UtilidadUnitaria:C2} · {regla}";
    }

    private async void OnGuardarClick(object sender, RoutedEventArgs e)
    {
        if (DepartamentoBox.SelectedItem is not DepartamentoDto raiz)
        {
            ShowStatus("Crea o selecciona un Departamento en Inventario primero.", InfoBarSeverity.Warning);
            return;
        }

        var subOpt = SubdepartamentoBox.SelectedItem as SubdepartamentoOption;
        var deptoDestinoId = subOpt?.DepartamentoId ?? raiz.DepartamentoId;

        TryParseDecimal(CostoBox.Text, out var costo);
        TryParseDecimal(PrecioVentaBox.Text, out var precio);
        TryParseDecimal(StockInicialBox.Text, out var stockIni);
        TryParseDecimal(StockMinimoBox.Text, out var stockMin);

        var tipoCod = (TipoCodigoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "EAN13";
        var unidad = (UnidadBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "PZA";
        var stockEnviar = _productoEditando?.StockActual ?? stockIni;
        var colorEnviar = _productoEditando?.ColorTarjetaHex ?? "#F5F7FA";
        var codigoEnviar = _productoEditando is not null ? _productoEditando.CodigoProducto : CodigoBox.Text;

        GuardarBtn.IsEnabled = false;
        DesactivarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.GuardarAsync(
                codigoEnviar,
                deptoDestinoId,
                NombreBox.Text,
                DescripcionBox.Text,
                tipoCod,
                EsServicioCheck.IsChecked == true,
                unidad,
                costo,
                precio,
                stockEnviar,
                stockMin,
                _imagenRutaActual,
                colorEnviar,
                PermiteMontoLibreCheck.IsChecked == true);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            if (_productoEditando is not null)
            {
                _navigation.Navigate<InventoryPage>();
                return;
            }

            ShowStatus($"Producto '{res.Value!.Nombre}' guardado (código {res.Value.CodigoProducto}, precio {res.Value.PrecioVenta:C2}).", InfoBarSeverity.Success);
            LimpiarFormularioCaptura();
        }
        finally
        {
            GuardarBtn.IsEnabled = true;
            DesactivarBtn.IsEnabled = true;
        }
    }

    private async void OnDesactivarClick(object sender, RoutedEventArgs e)
    {
        if (_productoEditando is null)
            return;

        GuardarBtn.IsEnabled = false;
        DesactivarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.DesactivarAsync(_productoEditando.CodigoProducto);
            if (res.IsFailure)
            {
                ShowStatus(res.ErrorMessage ?? "No se pudo desactivar el producto.", InfoBarSeverity.Error);
                return;
            }

            _navigation.Navigate<InventoryPage>();
        }
        finally
        {
            GuardarBtn.IsEnabled = true;
            DesactivarBtn.IsEnabled = true;
        }
    }

    private void LimpiarFormularioCaptura()
    {
        _productoEditando = null;
        EditorTitleText.Text = "Nuevo Producto";
        EditorSubTitleText.Text = "Configura código, departamento, margen, stock e imagen.";

        CodigoBox.Text = string.Empty;
        CodigoBox.IsReadOnly = false;
        CodigoBox.Header = "Código (vacío = autogenerar)";
        GenerarCodigoBtn.Visibility = Visibility.Visible;

        TipoCodigoBox.SelectedIndex = 0;
        if (DepartamentoBox.Items.Count > 0)
            DepartamentoBox.SelectedIndex = 0;

        NombreBox.Text = string.Empty;
        DescripcionBox.Text = string.Empty;
        EsServicioCheck.IsChecked = false;
        StockPanel.Visibility = Visibility.Visible;
        UnidadBox.SelectedIndex = 0;
        CostoBox.Text = "0";
        MargenBox.Text = _margenDefaultNegocio.ToString("0.##");
        PrecioVentaBox.Text = "0";
        StockInicialBox.Header = "Stock inicial";
        StockInicialBox.IsReadOnly = false;
        StockInicialBox.Text = "10";
        StockMinimoBox.Text = "3";
        PermiteMontoLibreCheck.IsChecked = false;
        _imagenRutaActual = null;
        DesactivarBtn.Visibility = Visibility.Collapsed;
        GuardarBtn.Content = "Guardar Producto";

        ActualizarPreviewImagen();
        _vm.LimpiarFormulario();
        CodigoBox.Focus(FocusState.Programmatic);
    }

    private void OnVolverClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<InventoryPage>();

    private static bool TryParseDecimal(string? raw, out decimal value) =>
        decimal.TryParse(raw?.Trim(), NumberStyles.Any, CultureInfo.CurrentCulture, out value) ||
        decimal.TryParse(raw?.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out value);

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
