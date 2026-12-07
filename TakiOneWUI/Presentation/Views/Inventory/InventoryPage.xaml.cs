using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Inventory;
using Windows.UI;

namespace TakiOneWUI.Presentation.Views.Inventory;

public sealed partial class InventoryPage : Page
{
    private sealed record DepartamentoTreeItem(
        DepartamentoDto Dto,
        string Titulo,
        string Subtitulo,
        string EtiquetaTipo,
        Thickness Margen,
        Visibility IndicadorPrincipalVisibility,
        Brush Fondo);

    private static readonly SolidColorBrush RootCardBrush = new(Color.FromArgb(255, 255, 255, 255));
    private static readonly SolidColorBrush SubCardBrush = new(Color.FromArgb(255, 245, 247, 250));

    private readonly InventoryViewModel _vm;
    private readonly INavigationService _navigation;

    private IReadOnlyList<DepartamentoDto> _todosDepartamentos = Array.Empty<DepartamentoDto>();
    private DepartamentoDto? _editandoDepto;
    private string? _editandoImagenRuta;
    private bool _editandoEsSubdepto;
    private bool _suprimirSeleccionArbol;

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

    // ---------- PRODUCTOS (NAVEGACIÓN EN MISMO FRAME) ----------

    private async void OnBuscarClick(object sender, RoutedEventArgs e) => await CargarProductosYAlertasAsync();

    private void OnNuevoProductoClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<ProductEditorPage>();

    private void OnEditarProductoClick(object sender, RoutedEventArgs e)
    {
        if (ProductsList.SelectedItem is ProductoDto prod)
        {
            _navigation.Navigate<ProductEditorPage>(prod);
            return;
        }

        ShowStatus("Selecciona un producto de la lista para editarlo.", InfoBarSeverity.Warning);
    }

    private void OnProductItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ProductoDto prod)
            _navigation.Navigate<ProductEditorPage>(prod);
    }

    private async void OnDesactivarClick(object sender, RoutedEventArgs e)
    {
        if (ProductsList.SelectedItem is not ProductoDto prod)
        {
            ShowStatus("Selecciona un producto de la lista para desactivarlo.", InfoBarSeverity.Warning);
            return;
        }

        var res = await _vm.DesactivarProductoAsync(prod.CodigoProducto);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo desactivar el producto.", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Producto '{prod.Nombre}' desactivado.", InfoBarSeverity.Success);
        await CargarProductosYAlertasAsync();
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
                : $"Alertas de stock bajo ({list.Count}): " + string.Join(" | ", list.Take(5).Select(a => $"{a.ProductoNombre} ({a.StockDisponible:0.###})"));
        }
    }

    // ---------- DEPARTAMENTOS Y SUBDEPARTAMENTOS (MAESTRO-DETALLE EN LA MISMA VISTA) ----------

    private async Task CargarDepartamentosAsync()
    {
        var res = await _vm.ListarDepartamentosAsync(incluirInactivos: false);
        if (res.IsFailure)
            return;

        _todosDepartamentos = res.Value!;
        var items = ConstruirArbolDepartamentos(_todosDepartamentos);

        _suprimirSeleccionArbol = true;
        try
        {
            var prevId = _editandoDepto?.DepartamentoId;
            DepartmentsTreeList.ItemsSource = items;

            if (prevId.HasValue)
            {
                var match = items.FirstOrDefault(i => i.Dto.DepartamentoId == prevId.Value);
                if (match is not null)
                {
                    DepartmentsTreeList.SelectedItem = match;
                    CargarEnEditorDepartamento(match.Dto);
                    return;
                }
            }

            PrepararNuevoDepartamento();
        }
        finally
        {
            _suprimirSeleccionArbol = false;
        }
    }

    private static List<DepartamentoTreeItem> ConstruirArbolDepartamentos(IReadOnlyList<DepartamentoDto> todos)
    {
        var result = new List<DepartamentoTreeItem>();
        var raices = todos
            .Where(d => !d.EsSubdepartamento)
            .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        foreach (var root in raices)
        {
            var subHijos = todos
                .Where(d => d.DepartamentoPadreId == root.DepartamentoId)
                .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            var subLabel = subHijos.Count == 1
                ? "1 subdepartamento"
                : $"{subHijos.Count} subdepartamentos";

            result.Add(new DepartamentoTreeItem(
                root,
                root.Nombre,
                string.IsNullOrWhiteSpace(root.Descripcion) ? subLabel : $"{root.Descripcion} · {subLabel}",
                "Principal",
                new Thickness(0, 4, 0, 2),
                Visibility.Visible,
                RootCardBrush));

            foreach (var sub in subHijos)
            {
                result.Add(new DepartamentoTreeItem(
                    sub,
                    $"↳ {sub.Nombre}",
                    $"De: {root.Nombre}",
                    "Subdepto",
                    new Thickness(24, 2, 0, 2),
                    Visibility.Collapsed,
                    SubCardBrush));
            }
        }

        return result;
    }

    private void OnDepartmentTreeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suprimirSeleccionArbol)
            return;

        if (DepartmentsTreeList.SelectedItem is DepartamentoTreeItem item)
            CargarEnEditorDepartamento(item.Dto);
    }

    private void OnNuevoDeptoClick(object sender, RoutedEventArgs e)
    {
        _suprimirSeleccionArbol = true;
        try
        {
            DepartmentsTreeList.SelectedItem = null;
        }
        finally
        {
            _suprimirSeleccionArbol = false;
        }

        PrepararNuevoDepartamento();
    }

    private void PrepararNuevoDepartamento()
    {
        _editandoDepto = null;
        _editandoImagenRuta = null;
        _editandoEsSubdepto = false;

        DeptEditorTitleText.Text = "Nuevo Departamento";
        DeptNombreBox.Text = string.Empty;
        DeptDescBox.Text = string.Empty;
        DesactivarDeptoBtn.Visibility = Visibility.Collapsed;
        SubdeptDepthNotice.IsOpen = false;
        TipoSubdeptoBtn.IsEnabled = true;

        AplicarModoTipoDepartamento(esSubdepartamento: false, padreSeleccionarId: null);
        ActualizarPreviewImagenDepto();
        DeptNombreBox.Focus(FocusState.Programmatic);
    }

    private void CargarEnEditorDepartamento(DepartamentoDto depto)
    {
        _editandoDepto = depto;
        _editandoImagenRuta = depto.ImagenRuta;
        _editandoEsSubdepto = depto.EsSubdepartamento;

        DeptEditorTitleText.Text = depto.EsSubdepartamento
            ? $"Editar Subdepartamento"
            : $"Editar Departamento";

        DeptNombreBox.Text = depto.Nombre;
        DeptDescBox.Text = depto.Descripcion ?? string.Empty;
        DesactivarDeptoBtn.Visibility = Visibility.Visible;

        if (!depto.EsSubdepartamento && depto.TotalSubdepartamentos > 0)
        {
            TipoSubdeptoBtn.IsEnabled = false;
            SubdeptDepthNotice.Title = "Departamento principal con subdepartamentos";
            SubdeptDepthNotice.Message = $"Tiene {depto.TotalSubdepartamentos} subdepartamento(s) asociado(s); debe mantenerse como principal.";
            SubdeptDepthNotice.IsOpen = true;
        }
        else
        {
            TipoSubdeptoBtn.IsEnabled = true;
            SubdeptDepthNotice.IsOpen = false;
        }

        AplicarModoTipoDepartamento(depto.EsSubdepartamento, depto.DepartamentoPadreId);
        ActualizarPreviewImagenDepto();
    }

    private void OnTipoDeptoClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tipo)
            return;

        var quiereSubdepto = tipo == "SUBDEPTO";
        if (quiereSubdepto && _editandoDepto is not null && _editandoDepto.TotalSubdepartamentos > 0)
            return;

        if (quiereSubdepto)
        {
            var padres = ObtenerPadresElegibles();
            if (padres.Count == 0)
            {
                ShowStatus("Crea primero un departamento principal para poder asignarle subdepartamentos.", InfoBarSeverity.Warning);
                return;
            }
        }

        AplicarModoTipoDepartamento(quiereSubdepto, _editandoDepto?.DepartamentoPadreId);
    }

    private List<DepartamentoDto> ObtenerPadresElegibles() =>
        _todosDepartamentos
            .Where(d => !d.EsSubdepartamento && (_editandoDepto is null || d.DepartamentoId != _editandoDepto.DepartamentoId))
            .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    private void AplicarModoTipoDepartamento(bool esSubdepartamento, int? padreSeleccionarId)
    {
        _editandoEsSubdepto = esSubdepartamento;

        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];

        TipoPrincipalBtn.Style = esSubdepartamento ? normal : active;
        TipoSubdeptoBtn.Style = esSubdepartamento ? active : normal;

        if (!esSubdepartamento)
        {
            DeptPadreBox.Visibility = Visibility.Collapsed;
            DeptPadreBox.ItemsSource = null;
            return;
        }

        var padres = ObtenerPadresElegibles();
        DeptPadreBox.ItemsSource = padres;
        DeptPadreBox.Visibility = Visibility.Visible;

        if (padres.Count > 0)
        {
            var match = padreSeleccionarId.HasValue
                ? padres.FirstOrDefault(p => p.DepartamentoId == padreSeleccionarId.Value) ?? padres[0]
                : padres[0];
            DeptPadreBox.SelectedItem = match;
        }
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
        int? padreId = null;
        if (_editandoEsSubdepto)
        {
            if (DeptPadreBox.SelectedItem is not DepartamentoDto padre)
            {
                ShowStatus("Selecciona el departamento padre para este subdepartamento.", InfoBarSeverity.Warning);
                return;
            }
            padreId = padre.DepartamentoId;
        }

        var colorPreservado = _editandoDepto?.ColorTarjetaHex ?? "#EAF0F8";
        var ordenPreservado = _editandoDepto?.OrdenVisual ?? 0;

        var res = await _vm.GuardarDepartamentoAsync(
            _editandoDepto?.DepartamentoId,
            DeptNombreBox.Text,
            DeptDescBox.Text,
            _editandoImagenRuta,
            colorPreservado,
            ordenPreservado,
            padreId,
            activo: true);

        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        var guardado = res.Value!;
        ShowStatus(
            guardado.EsSubdepartamento
                ? $"Subdepartamento '{guardado.NombreJerarquico}' guardado."
                : $"Departamento '{guardado.Nombre}' guardado.",
            InfoBarSeverity.Success);

        _editandoDepto = null;
        await CargarDepartamentosAsync();
        await CargarProductosYAlertasAsync();
    }

    private async void OnDesactivarDeptoClick(object sender, RoutedEventArgs e)
    {
        if (_editandoDepto is null)
            return;

        var nombre = _editandoDepto.Nombre;
        var res = await _vm.DesactivarDepartamentoAsync(_editandoDepto.DepartamentoId);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo desactivar el departamento.", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"'{nombre}' desactivado.", InfoBarSeverity.Success);
        _editandoDepto = null;
        await CargarDepartamentosAsync();
        await CargarProductosYAlertasAsync();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
