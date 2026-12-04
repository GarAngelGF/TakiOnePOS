using System.Globalization;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Modules.Inventory.Calculators;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Inventory;
using Windows.Graphics;

namespace TakiOneWUI.Presentation.Views.Inventory;

public sealed partial class ProductEditWindow : Window
{
    private sealed record SubdepartamentoOption(int? DepartamentoId, string Nombre);

    private readonly ProductEditorViewModel _vm;
    private readonly ProductoDto _producto;
    private readonly Func<Task>? _onChangedAsync;
    private IReadOnlyList<DepartamentoDto> _todosDepartamentos = Array.Empty<DepartamentoDto>();
    private string? _imagenRutaActual;

    public ProductEditWindow(ProductoDto producto, Func<Task>? onChangedAsync = null)
    {
        InitializeComponent();
        _producto = producto;
        _onChangedAsync = onChangedAsync;
        _vm = App.GetRequiredService<ProductEditorViewModel>();

        Title = $"Editar Producto — {producto.Nombre}";
        ConfigurarVentanaSegura(820, 860);

        _ = CargarDatosAsync();
    }

    private void ConfigurarVentanaSegura(int desiredWidth, int desiredHeight)
    {
        try
        {
            var width = desiredWidth;
            var height = desiredHeight;
            var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (displayArea is not null)
            {
                width = Math.Min(desiredWidth, Math.Max(480, displayArea.WorkArea.Width - 40));
                height = Math.Min(desiredHeight, Math.Max(480, displayArea.WorkArea.Height - 40));
            }

            AppWindow.Resize(new SizeInt32(width, height));

            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            if (File.Exists(iconPath))
                AppWindow.SetIcon(iconPath);
        }
        catch
        {
            // Continuar con tamaño e icono por defecto en entornos restringidos
        }
    }

    private async Task CargarDatosAsync()
    {
        WindowHeaderText.Text = $"Editar: {_producto.Nombre}";
        WindowSubheaderText.Text = $"Código: {_producto.CodigoProducto} · Departamento actual: {_producto.DepartamentoNombre}";

        var deptos = await _vm.ListarDepartamentosAsync();
        if (deptos.IsSuccess)
        {
            _todosDepartamentos = deptos.Value!;
            var raices = _todosDepartamentos
                .Where(d => !d.EsSubdepartamento)
                .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            DepartamentoBox.ItemsSource = raices;
        }

        var cfg = await _vm.ObtenerConfigPrecioAsync();
        if (cfg.IsSuccess)
        {
            MargenBox.Text = cfg.Value.MargenDefault.ToString("0.##", CultureInfo.InvariantCulture);
            MargenInfoText.Text = $"Regla de redondeo activa: {CalculadoraMargenService.ObtenerDescripcionModoRedondeo(cfg.Value.ModoRedondeoPrecio)}";
        }

        CodigoBox.Text = _producto.CodigoProducto;
        NombreBox.Text = _producto.Nombre;
        DescripcionBox.Text = _producto.Descripcion ?? string.Empty;
        EsServicioCheck.IsChecked = _producto.EsServicio;
        CostoBox.Text = _producto.CostoCompra.ToString("0.00", CultureInfo.InvariantCulture);
        PrecioVentaBox.Text = _producto.PrecioVenta.ToString("0.00", CultureInfo.InvariantCulture);
        StockActualBox.Text = _producto.StockActual.ToString("0.###", CultureInfo.InvariantCulture);
        StockMinimoBox.Text = _producto.StockMinimo.ToString("0.###", CultureInfo.InvariantCulture);
        PermiteMontoLibreCheck.IsChecked = _producto.PermiteVentaPorMonto;
        ColorHexBox.Text = _producto.ColorTarjetaHex;
        _imagenRutaActual = _producto.ImagenRuta;

        SeleccionarComboPorTexto(TipoCodigoBox, _producto.TipoCodigoBarras);
        SeleccionarComboPorTexto(UnidadBox, _producto.UnidadMedida);
        SeleccionarJerarquiaDepartamento(_producto.DepartamentoId);
        StockPanel.Visibility = _producto.EsServicio ? Visibility.Collapsed : Visibility.Visible;
        ActualizarPreviewImagen();
    }

    private void SeleccionarJerarquiaDepartamento(int departamentoId)
    {
        var asignado = _todosDepartamentos.FirstOrDefault(d => d.DepartamentoId == departamentoId);
        if (asignado is null || DepartamentoBox.ItemsSource is not IReadOnlyList<DepartamentoDto> raices)
            return;

        var rootId = asignado.DepartamentoPadreId ?? asignado.DepartamentoId;
        var rootMatch = raices.FirstOrDefault(r => r.DepartamentoId == rootId);
        if (rootMatch is not null)
        {
            DepartamentoBox.SelectedItem = rootMatch;
            PoblarSubdepartamentos(rootMatch.DepartamentoId, asignado.EsSubdepartamento ? asignado.DepartamentoId : null);
        }
    }

    private void OnRootDepartamentoChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DepartamentoBox.SelectedItem is DepartamentoDto raiz)
            PoblarSubdepartamentos(raiz.DepartamentoId, null);
    }

    private void PoblarSubdepartamentos(int rootId, int? subId)
    {
        var opciones = new List<SubdepartamentoOption>
        {
            new(null, "(Sin subdepartamento — departamento raíz)")
        };

        var hijos = _todosDepartamentos
            .Where(d => d.DepartamentoPadreId == rootId)
            .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase);

        foreach (var h in hijos)
            opciones.Add(new SubdepartamentoOption(h.DepartamentoId, h.Nombre));

        SubdepartamentoBox.ItemsSource = opciones;
        SubdepartamentoBox.IsEnabled = opciones.Count > 1;
        SubdepartamentoBox.SelectedItem = subId.HasValue
            ? opciones.FirstOrDefault(o => o.DepartamentoId == subId.Value) ?? opciones[0]
            : opciones[0];
    }

    private void OnServicioToggled(object sender, RoutedEventArgs e)
    {
        if (StockPanel is null) return;
        var esSrv = EsServicioCheck.IsChecked == true;
        StockPanel.Visibility = esSrv ? Visibility.Collapsed : Visibility.Visible;
        if (esSrv) UnidadBox.SelectedIndex = 5;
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

        PrecioVentaBox.Text = res.Value!.PrecioSugerido.ToString("0.00", CultureInfo.InvariantCulture);
        MargenInfoText.Text = $"Sugerido: {res.Value.PrecioSugerido:C2} (base: {res.Value.PrecioSinRedondear:C2}) · Utilidad: {res.Value.UtilidadUnitaria:C2}";
    }

    private async void OnSelectImageClick(object sender, RoutedEventArgs e)
    {
        var picked = await ImagePickerHelper.PickImageFilePathAsync(this);
        if (string.IsNullOrWhiteSpace(picked))
            return;

        var res = await _vm.GuardarImagenProductoAsync(picked, _imagenRutaActual);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo guardar la imagen.", InfoBarSeverity.Error);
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
        var bmp = ImagePickerHelper.TryLoadBitmapImage(abs, decodePixelWidth: 160);
        ProductImgPreview.Source = bmp;
        ProductImgPlaceholder.Visibility = bmp is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnGuardarClick(object sender, RoutedEventArgs e)
    {
        if (DepartamentoBox.SelectedItem is not DepartamentoDto raiz)
        {
            ShowStatus("Selecciona un departamento válido.", InfoBarSeverity.Warning);
            return;
        }

        var subOpt = SubdepartamentoBox.SelectedItem as SubdepartamentoOption;
        var deptoDestinoId = subOpt?.DepartamentoId ?? raiz.DepartamentoId;

        TryParseDecimal(CostoBox.Text, out var costo);
        TryParseDecimal(PrecioVentaBox.Text, out var precio);
        TryParseDecimal(StockMinimoBox.Text, out var stockMin);

        var tipoCod = (TipoCodigoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "EAN13";
        var unidad = (UnidadBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "PZA";

        GuardarBtn.IsEnabled = false;
        DesactivarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.GuardarAsync(
                _producto.CodigoProducto,
                deptoDestinoId,
                NombreBox.Text,
                DescripcionBox.Text,
                tipoCod,
                EsServicioCheck.IsChecked == true,
                unidad,
                costo,
                precio,
                _producto.StockActual,
                stockMin,
                _imagenRutaActual,
                ColorHexBox.Text,
                PermiteMontoLibreCheck.IsChecked == true);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            if (_onChangedAsync is not null)
                await _onChangedAsync();

            Close();
        }
        finally
        {
            GuardarBtn.IsEnabled = true;
            DesactivarBtn.IsEnabled = true;
        }
    }

    private async void OnDesactivarClick(object sender, RoutedEventArgs e)
    {
        GuardarBtn.IsEnabled = false;
        DesactivarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.DesactivarAsync(_producto.CodigoProducto);
            if (res.IsFailure)
            {
                ShowStatus(res.ErrorMessage ?? "No se pudo desactivar el producto.", InfoBarSeverity.Error);
                return;
            }

            if (_onChangedAsync is not null)
                await _onChangedAsync();

            Close();
        }
        finally
        {
            GuardarBtn.IsEnabled = true;
            DesactivarBtn.IsEnabled = true;
        }
    }

    private void OnCancelarClick(object sender, RoutedEventArgs e) => Close();

    private static void SeleccionarComboPorTexto(ComboBox box, string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return;
        for (var i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is ComboBoxItem item &&
                string.Equals(item.Content?.ToString(), valor, StringComparison.OrdinalIgnoreCase))
            {
                box.SelectedIndex = i;
                return;
            }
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
}
