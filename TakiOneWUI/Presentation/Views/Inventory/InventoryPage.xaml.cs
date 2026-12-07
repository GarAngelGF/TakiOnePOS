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

    private IReadOnlyList<DepartamentoDto> _todosDepartamentos = Array.Empty<DepartamentoDto>();
    private DepartamentoDto? _rootSeleccionado;
    private int? _editandoDeptoId;
    private int? _editandoPadreId;
    private string? _editandoImagenRuta;
    private bool _editandoEsSubdepto;

    public InventoryPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<InventoryViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarProductosYAlertasAsync();
        await CargarDepartamentosAsync();
    }

    private void OnSelectTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tab)
            return;

        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        var esProductos = tab == "PRODUCTS";

        TabProductsBtn.Style = esProductos ? active : normal;
        TabDepartmentsBtn.Style = esProductos ? normal : active;
        ProductsSection.Visibility = esProductos ? Visibility.Visible : Visibility.Collapsed;
        DepartmentsSection.Visibility = esProductos ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---------- PRODUCTOS Y STOCK ----------

    private async void OnBuscarClick(object sender, RoutedEventArgs e) => await CargarProductosYAlertasAsync();

    private void OnNuevoProductoClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<ProductEditorPage>();

    private void OnEditarProductoClick(object sender, RoutedEventArgs e)
    {
        if (ProductsList.SelectedItem is ProductoDto prod)
            AbrirVentanaEditarProducto(prod);
    }

    private void OnProductItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ProductoDto prod)
            AbrirVentanaEditarProducto(prod);
    }

    private void AbrirVentanaEditarProducto(ProductoDto prod)
    {
        var editWindow = new ProductEditWindow(prod, () =>
        {
            DispatcherQueue.TryEnqueue(async () =>
            {
                await CargarProductosYAlertasAsync();
                ShowStatus($"Catálogo actualizado tras editar '{prod.Nombre}'.", InfoBarSeverity.Success);
            });
            return Task.CompletedTask;
        });
        editWindow.Activate();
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
        AjusteCantBox.Text = "1";
        AjusteMotivoBox.Text = string.Empty;
        AjusteCantBox.Focus(FocusState.Programmatic);
        await CargarProductosYAlertasAsync();
    }

    private async void OnDesactivarClick(object sender, RoutedEventArgs e)
    {
        if (ProductsList.SelectedItem is not ProductoDto prod) return;
        var res = await _vm.DesactivarProductoAsync(prod.CodigoProducto);
        if (res.IsSuccess)
        {
            ShowStatus($"Producto '{prod.Nombre}' desactivado.", InfoBarSeverity.Success);
            await CargarProductosYAlertasAsync();
        }
    }

    private async Task CargarProductosYAlertasAsync()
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

    // ---------- DEPARTAMENTOS Y SUBDEPARTAMENTOS (MÁX. 1 SUBNIVEL) ----------

    private async Task CargarDepartamentosAsync()
    {
        var res = await _vm.ListarDepartamentosAsync(incluirInactivos: false);
        if (res.IsFailure)
            return;

        _todosDepartamentos = res.Value!;
        var raices = _todosDepartamentos
            .Where(d => !d.EsSubdepartamento)
            .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var prevRootId = _rootSeleccionado?.DepartamentoId;
        RootDepartmentsList.ItemsSource = raices;

        if (prevRootId.HasValue)
        {
            var match = raices.FirstOrDefault(r => r.DepartamentoId == prevRootId.Value);
            if (match is not null)
                RootDepartmentsList.SelectedItem = match;
        }
        else if (raices.Count > 0)
        {
            RootDepartmentsList.SelectedIndex = 0;
        }
        else
        {
            RefrescarListaSubdepartamentos();
        }
    }

    private void OnRootDepartmentSelected(object sender, SelectionChangedEventArgs e)
    {
        _rootSeleccionado = RootDepartmentsList.SelectedItem as DepartamentoDto;
        RefrescarListaSubdepartamentos();

        if (_rootSeleccionado is not null)
            CargarEnEditorDepartamento(_rootSeleccionado);
    }

    private void OnRootDepartmentItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is DepartamentoDto depto)
        {
            _rootSeleccionado = depto;
            RefrescarListaSubdepartamentos();
            AbrirVentanaEditarDepartamento(depto);
        }
    }

    private void OnSubdepartmentItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is DepartamentoDto sub)
            AbrirVentanaEditarDepartamento(sub);
    }

    private void AbrirVentanaEditarDepartamento(DepartamentoDto depto)
    {
        var editWindow = new DepartmentEditWindow(depto, _todosDepartamentos, () =>
        {
            DispatcherQueue.TryEnqueue(async () =>
            {
                await CargarDepartamentosAsync();
                await CargarProductosYAlertasAsync();
                ShowStatus($"Departamentos actualizados tras editar '{depto.Nombre}'.", InfoBarSeverity.Success);
            });
            return Task.CompletedTask;
        });
        editWindow.Activate();
    }

    private void RefrescarListaSubdepartamentos()
    {
        if (_rootSeleccionado is null)
        {
            SubdeptParentTitleText.Text = "Selecciona un departamento raíz";
            SubdepartmentsList.ItemsSource = Array.Empty<DepartamentoDto>();
            NuevoSubdeptoBtn.IsEnabled = false;
            DesactivarSubdeptoBtn.IsEnabled = false;
            return;
        }

        var hijos = _todosDepartamentos
            .Where(d => d.DepartamentoPadreId == _rootSeleccionado.DepartamentoId)
            .OrderBy(d => d.OrdenVisual)
            .ThenBy(d => d.Nombre)
            .ToList();

        SubdeptParentTitleText.Text = $"Hijos de: {_rootSeleccionado.Nombre} ({hijos.Count})";
        SubdepartmentsList.ItemsSource = hijos;
        NuevoSubdeptoBtn.IsEnabled = true;
        DesactivarSubdeptoBtn.IsEnabled = SubdepartmentsList.SelectedItem is DepartamentoDto;
    }

    private void OnSubdepartmentSelected(object sender, SelectionChangedEventArgs e)
    {
        var sub = SubdepartmentsList.SelectedItem as DepartamentoDto;
        DesactivarSubdeptoBtn.IsEnabled = sub is not null;

        if (sub is not null)
            CargarEnEditorDepartamento(sub);
    }

    private void OnNuevoRootDeptoClick(object sender, RoutedEventArgs e)
    {
        SubdepartmentsList.SelectedItem = null;
        _editandoDeptoId = null;
        _editandoPadreId = null;
        _editandoEsSubdepto = false;
        _editandoImagenRuta = null;

        DeptEditorTitleText.Text = "Nuevo Departamento Raíz";
        SubdeptDepthNotice.IsOpen = false;
        DeptNombreBox.Text = string.Empty;
        DeptDescBox.Text = string.Empty;
        DeptColorBox.Text = "#EFF6FF";
        DeptOrdenBox.Text = "0";
        ActualizarPreviewImagenDepto();
    }

    private void OnNuevoSubdeptoClick(object sender, RoutedEventArgs e)
    {
        if (_rootSeleccionado is null || _rootSeleccionado.EsSubdepartamento)
        {
            ShowStatus("Selecciona un departamento raíz para agregar un subdepartamento.", InfoBarSeverity.Warning);
            return;
        }

        SubdepartmentsList.SelectedItem = null;
        _editandoDeptoId = null;
        _editandoPadreId = _rootSeleccionado.DepartamentoId;
        _editandoEsSubdepto = true;
        _editandoImagenRuta = null;

        DeptEditorTitleText.Text = $"Nuevo Subdepartamento en '{_rootSeleccionado.Nombre}'";
        SubdeptDepthNotice.IsOpen = true;
        DeptNombreBox.Text = string.Empty;
        DeptDescBox.Text = string.Empty;
        DeptColorBox.Text = _rootSeleccionado.ColorTarjetaHex;
        DeptOrdenBox.Text = "0";
        ActualizarPreviewImagenDepto();
    }

    private void CargarEnEditorDepartamento(DepartamentoDto depto)
    {
        _editandoDeptoId = depto.DepartamentoId;
        _editandoPadreId = depto.DepartamentoPadreId;
        _editandoEsSubdepto = depto.EsSubdepartamento;
        _editandoImagenRuta = depto.ImagenRuta;

        DeptEditorTitleText.Text = depto.EsSubdepartamento
            ? $"Editar Subdepartamento ({depto.NombreJerarquico})"
            : $"Editar Departamento Raíz: {depto.Nombre}";

        // Cuando se selecciona un subdepartamento, mostrar aviso de límite de 1 subnivel
        SubdeptDepthNotice.IsOpen = depto.EsSubdepartamento;
        DeptNombreBox.Text = depto.Nombre;
        DeptDescBox.Text = depto.Descripcion ?? string.Empty;
        DeptColorBox.Text = depto.ColorTarjetaHex;
        DeptOrdenBox.Text = depto.OrdenVisual.ToString();
        ActualizarPreviewImagenDepto();
    }

    private async void OnSelectDeptImageClick(object sender, RoutedEventArgs e)
    {
        var picked = await ImagePickerHelper.PickImageFilePathAsync();
        if (string.IsNullOrWhiteSpace(picked))
            return;

        var saveRes = await _vm.GuardarImagenDepartamentoAsync(picked, _editandoImagenRuta);
        if (saveRes.IsFailure)
        {
            ShowStatus(saveRes.ErrorMessage ?? "No se pudo guardar la imagen.", InfoBarSeverity.Error);
            return;
        }

        _editandoImagenRuta = saveRes.Value;
        ActualizarPreviewImagenDepto();
    }

    private void OnRemoveDeptImageClick(object sender, RoutedEventArgs e)
    {
        _vm.EliminarImagenLocal(_editandoImagenRuta);
        _editandoImagenRuta = null;
        ActualizarPreviewImagenDepto();
    }

    private void ActualizarPreviewImagenDepto()
    {
        var abs = _vm.ResolverRutaImagen(_editandoImagenRuta);
        var bmp = ImagePickerHelper.TryLoadBitmapImage(abs, decodePixelWidth: 160);
        DeptImgPreview.Source = bmp;
        DeptImgPlaceholder.Visibility = bmp is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnGuardarDeptoClick(object sender, RoutedEventArgs e)
    {
        int.TryParse(DeptOrdenBox.Text, out var orden);

        var res = await _vm.GuardarDepartamentoAsync(
            _editandoDeptoId,
            DeptNombreBox.Text,
            DeptDescBox.Text,
            _editandoImagenRuta,
            DeptColorBox.Text,
            orden,
            _editandoPadreId,
            activo: true);

        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        var guardado = res.Value!;
        ShowStatus(
            _editandoEsSubdepto
                ? $"Subdepartamento '{guardado.NombreJerarquico}' guardado correctamente."
                : $"Departamento '{guardado.Nombre}' guardado correctamente.",
            InfoBarSeverity.Success);

        LimpiarEditorDepartamento();
        await CargarDepartamentosAsync();
    }

    private void LimpiarEditorDepartamento()
    {
        SubdepartmentsList.SelectedItem = null;
        _editandoDeptoId = null;
        _editandoPadreId = null;
        _editandoEsSubdepto = false;
        _editandoImagenRuta = null;

        DeptEditorTitleText.Text = "Nuevo Departamento Raíz";
        SubdeptDepthNotice.IsOpen = false;
        DeptNombreBox.Text = string.Empty;
        DeptDescBox.Text = string.Empty;
        DeptColorBox.Text = "#EAF0F8";
        DeptOrdenBox.Text = "0";
        ActualizarPreviewImagenDepto();
        DeptNombreBox.Focus(FocusState.Programmatic);
    }

    private async void OnDesactivarRootDeptoClick(object sender, RoutedEventArgs e)
    {
        if (_rootSeleccionado is null) return;
        var res = await _vm.DesactivarDepartamentoAsync(_rootSeleccionado.DepartamentoId);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo desactivar el departamento.", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Departamento '{_rootSeleccionado.Nombre}' desactivado.", InfoBarSeverity.Success);
        _rootSeleccionado = null;
        await CargarDepartamentosAsync();
    }

    private async void OnDesactivarSubdeptoClick(object sender, RoutedEventArgs e)
    {
        if (SubdepartmentsList.SelectedItem is not DepartamentoDto sub) return;
        var res = await _vm.DesactivarDepartamentoAsync(sub.DepartamentoId);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo desactivar el subdepartamento.", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Subdepartamento '{sub.Nombre}' desactivado.", InfoBarSeverity.Success);
        await CargarDepartamentosAsync();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
