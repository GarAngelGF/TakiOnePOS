using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.Controls;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Pos;
using TakiOneWUI.Presentation.Views.Navigation;
using TakiOneWUI.Shared.Constants;
using Windows.System;
using Windows.UI;

namespace TakiOneWUI.Presentation.Views.Pos;

public sealed partial class PosMainPage : Page
{
    private readonly PosMainViewModel _vm;
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialogService;
    private readonly IPosCheckoutModalService _checkoutModal;
    private readonly IToastNotificationService _toastService;

    private IReadOnlyList<ProductoDto> _catalogoActual = Array.Empty<ProductoDto>();
    private IReadOnlyList<DepartamentoDto> _departamentos = Array.Empty<DepartamentoDto>();
    private IReadOnlyList<BusquedaNombreItemRow> _resultadosNombreActuales = Array.Empty<BusquedaNombreItemRow>();

    private decimal _promoDiscountPreview;
    private decimal _totalActual;
    private decimal _multiplicadorPendiente = 1m;
    private string _letraFiltro = "TODOS";
    private DepartamentoDto? _deptoActivo;
    private DepartamentoDto? _deptoPadreActual;

    private ProductoDto? _productoMontoLibre;
    private bool _modoVentaPorMonto = true;

    public PosMainPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PosMainViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
        _dialogService = App.GetRequiredService<IDialogService>();
        _checkoutModal = App.GetRequiredService<IPosCheckoutModalService>();
        _toastService = App.GetRequiredService<IToastNotificationService>();

        ConstruirBarraAlfabetica();
        _vm.Session.SessionChanged += OnSessionChanged;
        Loaded += (_, _) => EnfocarCampoCodigo();
        Unloaded += (_, _) => _vm.Session.SessionChanged -= OnSessionChanged;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        AplicarReflowTactil();
        await CargarDatosInicialesAsync();
        RefrescarCarritoUi();
        EnfocarCampoCodigo();
    }

    private void EnfocarCampoCodigo(bool seleccionarTexto = false)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (CodigoBarrasTextBox is null || CodigoBarrasTextBox.Visibility != Visibility.Visible)
                return;

            if (AmountSaleOverlay.Visibility == Visibility.Visible)
                return;

            if (PosNumPad is not null && PosNumPad.IsCalculatorMode)
                return;

            CodigoBarrasTextBox.Focus(FocusState.Programmatic);
            if (seleccionarTexto && !string.IsNullOrEmpty(CodigoBarrasTextBox.Text))
                CodigoBarrasTextBox.SelectAll();
        });
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            AplicarReflowTactil();
            RenderizarCuadriculaRapida();
        });
    }

    private void OnPageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ActualizarLayoutResponsivo(e.NewSize.Width, e.NewSize.Height);
    }

    private void AplicarReflowTactil()
    {
        var mostrarNumPad = _vm.Session.DebeMostrarNumPadPos;
        RightPanelBorder.Visibility = mostrarNumPad ? Visibility.Visible : Visibility.Collapsed;
        ActualizarLayoutResponsivo(ActualWidth > 0 ? ActualWidth : 1280, ActualHeight > 0 ? ActualHeight : 800);
        CompactActionBar.Visibility = mostrarNumPad ? Visibility.Collapsed : Visibility.Visible;

        AmountSaleNumPad.Visibility = mostrarNumPad ? Visibility.Visible : Visibility.Collapsed;

        var mostrarCuadricula = _vm.Session.MostrarCuadriculaRapidaPos;
        QuickZoneBorder.Visibility = mostrarCuadricula ? Visibility.Visible : Visibility.Collapsed;
        QuickZoneRow.Height = mostrarCuadricula ? new GridLength(1.15, GridUnitType.Star) : new GridLength(0);

        ActiveUserText.Text = $"{_vm.Session.NombreUsuario} ({_vm.Session.RolCodigo}) · {_vm.Session.NombreCaja}";
    }

    private void ActualizarLayoutResponsivo(double pageWidth, double pageHeight)
    {
        var isCalc = PosNumPad is not null && PosNumPad.IsCalculatorMode;
        var m = PosMainViewModel.CalcularLayoutResponsivoPos(
            pageWidth,
            pageHeight,
            _vm.Session.DebeMostrarNumPadPos,
            isCalc);

        RightPanelColumn.Width = new GridLength(m.RightColumnWidth);

        if (RightPanelContentGrid is not null)
        {
            RightPanelContentGrid.Height = m.RightContentTargetHeight;
            RightPanelContentGrid.RowSpacing = m.IsCompactHeight ? 6 : 8;
        }

        if (SecondaryActionsGrid is not null)
        {
            SecondaryActionsGrid.Visibility = m.CollapseSecondaryActionsInCalcMode
                ? Visibility.Collapsed
                : Visibility.Visible;
            SecondaryActionsGrid.RowSpacing = m.IsCompactHeight ? 6 : 8;
            SecondaryActionsGrid.ColumnSpacing = m.IsCompactWidth ? 6 : 8;
            foreach (var child in SecondaryActionsGrid.Children)
            {
                if (child is Button btn)
                    btn.MinHeight = m.IsCompactHeight ? 40 : 48;
            }
        }

        PageRoot.Padding = new Thickness(m.IsCompactHeight || m.IsCompactWidth ? 8 : 14);
        MainPosGrid.ColumnSpacing = m.IsCompactWidth ? 8 : 14;
        RightPanelBorder.Padding = new Thickness(m.IsCompactHeight ? 10 : 14);
        TopSearchCard.Padding = m.IsCompactHeight ? new Thickness(10, 6, 10, 6) : new Thickness(12, 10, 12, 10);
        QuickZoneBorder.Padding = new Thickness(m.IsCompactHeight ? 10 : 14);
        TicketCardBorder.Padding = new Thickness(m.IsCompactHeight ? 10 : 14);

        CodigoBarrasTextBox.MinHeight = m.IsCompactHeight ? 40 : 48;
        BuscarProductoTextBox.MinHeight = m.IsCompactHeight ? 40 : 48;

        OpenCheckoutBtn.MinHeight = m.IsCompactHeight ? 46 : 60;
        OpenCheckoutBtn.FontSize = m.IsCompactHeight ? 18 : 20;

        MenuHubBtn.MinHeight = m.IsCompactHeight ? 44 : 54;
        TotalCardBorder.MinWidth = m.IsCompactWidth ? 165 : 220;
        TotalCardBorder.Padding = m.IsCompactHeight ? new Thickness(12, 6, 12, 6) : new Thickness(18, 10, 18, 10);
    }

    private async Task CargarDatosInicialesAsync()
    {
        var deptosRes = await _vm.ListarDepartamentosAsync();
        if (deptosRes.IsSuccess)
            _departamentos = deptosRes.Value!;

        var prodsRes = await _vm.BuscarProductosAsync(null);
        if (prodsRes.IsSuccess)
            _catalogoActual = prodsRes.Value!;

        RenderizarCuadriculaRapida();
    }

    private void RenderizarCuadriculaRapida()
    {
        QuickAccessGrid.Children.Clear();
        QuickAccessGrid.ColumnDefinitions.Clear();
        QuickAccessGrid.RowDefinitions.Clear();

        var cols = Math.Clamp((int)_vm.Session.ColumnasCuadriculaPos, 3, 10);
        for (var c = 0; c < cols; c++)
            QuickAccessGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var tiles = new List<(string Titulo, string Subtitulo, string ColorHex, string? ImagenRuta, Action OnClick)>();

        // Nivel raíz: mostrar ÚNICAMENTE los departamentos principales activos ordenados alfabéticamente (sin productos sueltos)
        var raices = PosMainViewModel.ObtenerDepartamentosRaizOrdenados(_departamentos);
        foreach (var depto in raices)
        {
            var d = depto;
            var sub = d.TotalSubdepartamentos > 0
                ? $"{d.TotalSubdepartamentos} subdepto(s)"
                : "Departamento";
            tiles.Add((d.Nombre, sub, d.ColorTarjetaHex, d.ImagenRuta, () => _ = AbrirCatalogoDepartamentoAsync(d)));
        }

        if (tiles.Count == 0)
        {
            QuickAccessGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var empty = new TextBlock
            {
                Text = "Sin departamentos activos todavía. Crea departamentos en Menú → Inventario y Productos.",
                Foreground = (Brush)Application.Current.Resources["TextSecondaryBrush"],
                Margin = new Thickness(8)
            };
            Grid.SetColumnSpan(empty, cols);
            QuickAccessGrid.Children.Add(empty);
            return;
        }

        var rows = (int)Math.Ceiling(tiles.Count / (double)cols);
        for (var r = 0; r < rows; r++)
            QuickAccessGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var i = 0; i < tiles.Count; i++)
        {
            var t = tiles[i];
            var btn = CrearTarjetaTactil(t.Titulo, t.Subtitulo, t.ColorHex, t.ImagenRuta, t.OnClick);
            Grid.SetRow(btn, i / cols);
            Grid.SetColumn(btn, i % cols);
            QuickAccessGrid.Children.Add(btn);
        }
    }

    private async Task AbrirCatalogoDepartamentoAsync(DepartamentoDto depto)
    {
        _deptoActivo = depto;
        _deptoPadreActual = depto.DepartamentoPadreId.HasValue
            ? _departamentos.FirstOrDefault(d => d.DepartamentoId == depto.DepartamentoPadreId.Value)
            : null;
        _letraFiltro = "TODOS";

        CatalogHeaderText.Text = depto.EsSubdepartamento
            ? $"{depto.NombreJerarquico}"
            : $"Departamento: {depto.Nombre}";

        BackToQuickGridBtn.Visibility = Visibility.Visible;
        if (_deptoPadreActual is not null)
        {
            BackToParentDeptBtn.Content = $"← {_deptoPadreActual.Nombre}";
            BackToParentDeptBtn.Visibility = Visibility.Visible;
        }
        else
        {
            BackToParentDeptBtn.Visibility = Visibility.Collapsed;
        }

        QuickAccessScroll.Visibility = Visibility.Collapsed;
        VisualCatalogPanel.Visibility = Visibility.Visible;

        // Mostrar PRIMERO subdepartamentos hijos activos ordenados alfabéticamente por Nombre
        var subdeptos = PosMainViewModel.ObtenerSubdepartamentosOrdenados(_departamentos, depto.DepartamentoId);
        RenderizarSubdepartamentos(subdeptos);

        // Mostrar DESPUÉS productos activos pertenecientes directamente a este departamento/subdepartamento, ordenados alfabéticamente
        var res = await _vm.BuscarProductosAsync(null, depto.DepartamentoId, incluirSubdepartamentos: false);
        if (res.IsSuccess)
        {
            _catalogoActual = PosMainViewModel.ObtenerProductosDirectosOrdenados(res.Value!, depto.DepartamentoId);
            RenderizarCatalogoVisual();
        }
    }

    private void RenderizarSubdepartamentos(IReadOnlyList<DepartamentoDto> subdeptos)
    {
        SubdepartmentsGrid.Children.Clear();
        SubdepartmentsGrid.ColumnDefinitions.Clear();
        SubdepartmentsGrid.RowDefinitions.Clear();

        if (subdeptos.Count == 0)
        {
            SubdepartmentsSection.Visibility = Visibility.Collapsed;
            CatalogProductsHeader.Visibility = Visibility.Collapsed;
            return;
        }

        SubdepartmentsSection.Visibility = Visibility.Visible;
        CatalogProductsHeader.Visibility = Visibility.Visible;

        var cols = Math.Clamp((int)_vm.Session.ColumnasCuadriculaPos, 3, 6);
        for (var c = 0; c < cols; c++)
            SubdepartmentsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var rows = (int)Math.Ceiling(subdeptos.Count / (double)cols);
        for (var r = 0; r < rows; r++)
            SubdepartmentsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var i = 0; i < subdeptos.Count; i++)
        {
            var sub = subdeptos[i];
            var btn = CrearTarjetaTactil(sub.Nombre, "Subdepartamento", sub.ColorTarjetaHex, sub.ImagenRuta, () => _ = AbrirCatalogoDepartamentoAsync(sub));
            Grid.SetRow(btn, i / cols);
            Grid.SetColumn(btn, i % cols);
            SubdepartmentsGrid.Children.Add(btn);
        }
    }

    private async Task AbrirCatalogoCompletoAsync(string? termino)
    {
        _deptoActivo = null;
        _deptoPadreActual = null;
        _letraFiltro = "TODOS";
        CatalogHeaderText.Text = string.IsNullOrWhiteSpace(termino) ? "Catálogo Completo" : $"Resultados: \"{termino}\"";
        BackToQuickGridBtn.Visibility = Visibility.Visible;
        BackToParentDeptBtn.Visibility = Visibility.Collapsed;
        SubdepartmentsSection.Visibility = Visibility.Collapsed;
        CatalogProductsHeader.Visibility = Visibility.Collapsed;
        QuickAccessScroll.Visibility = Visibility.Collapsed;
        VisualCatalogPanel.Visibility = Visibility.Visible;

        var res = await _vm.BuscarProductosAsync(termino, null);
        if (res.IsSuccess)
        {
            _catalogoActual = res.Value!;
            RenderizarCatalogoVisual();
        }
    }

    private void RenderizarCatalogoVisual()
    {
        CatalogProductsGrid.Children.Clear();
        CatalogProductsGrid.ColumnDefinitions.Clear();
        CatalogProductsGrid.RowDefinitions.Clear();

        var filtrados = _catalogoActual.Where(p =>
            p.Activo &&
            !string.Equals(p.CodigoProducto, ProductoSistemaConstants.CodigoGeneral, StringComparison.OrdinalIgnoreCase) &&
            (_letraFiltro == "TODOS" ||
             (!string.IsNullOrWhiteSpace(p.Nombre) &&
              p.Nombre.TrimStart().StartsWith(_letraFiltro, StringComparison.OrdinalIgnoreCase))))
            .OrderBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var cols = Math.Clamp((int)_vm.Session.ColumnasCuadriculaPos, 3, 6);
        for (var c = 0; c < cols; c++)
            CatalogProductsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        if (filtrados.Count == 0)
        {
            CatalogProductsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var empty = new TextBlock
            {
                Text = "No hay productos en este nivel o filtro.",
                Foreground = (Brush)Application.Current.Resources["TextSecondaryBrush"],
                Margin = new Thickness(8)
            };
            Grid.SetColumnSpan(empty, cols);
            CatalogProductsGrid.Children.Add(empty);
            return;
        }

        var rows = (int)Math.Ceiling(filtrados.Count / (double)cols);
        for (var r = 0; r < rows; r++)
            CatalogProductsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var i = 0; i < filtrados.Count; i++)
        {
            var p = filtrados[i];
            var precio = p.PrecioVentaSucursal ?? p.PrecioVenta;
            var sub = p.PermiteVentaPorMonto
                ? $"{precio:C2}/{p.UnidadMedida} · Monto libre"
                : $"{precio:C2} · {p.CodigoProducto}";

            var btn = CrearTarjetaTactil(p.Nombre, sub, p.ColorTarjetaHex, p.ImagenRuta, () => _ = SeleccionarProductoParaTicketAsync(p));
            Grid.SetRow(btn, i / cols);
            Grid.SetColumn(btn, i % cols);
            CatalogProductsGrid.Children.Add(btn);
        }
    }

    private void ConstruirBarraAlfabetica()
    {
        AlphaFilterStrip.Children.Clear();
        var letras = new List<string> { "TODOS" };
        for (var c = 'A'; c <= 'Z'; c++)
            letras.Add(c.ToString());

        foreach (var letra in letras)
        {
            var l = letra;
            var btn = new Button
            {
                Content = l == "TODOS" ? "★" : l,
                Style = (Style)Application.Current.Resources["TouchButtonStyle"],
                MinWidth = 48,
                MinHeight = 48,
                Padding = new Thickness(0),
                FontSize = 14,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                AllowFocusOnInteraction = false
            };
            btn.Click += (_, _) =>
            {
                _letraFiltro = l;
                RenderizarCatalogoVisual();
            };
            AlphaFilterStrip.Children.Add(btn);
        }
    }

    private Button CrearTarjetaTactil(string titulo, string subtitulo, string colorHex, string? imagenRuta, Action onClick)
    {
        var bgBrush = ParseHexBrush(colorHex, Color.FromArgb(255, 241, 245, 249));
        var resolvedImg = _vm.ResolverRutaImagen(imagenRuta);
        var bitmap = ImagePickerHelper.TryLoadBitmapImage(resolvedImg, decodePixelWidth: 140);

        FrameworkElement visualHeader;
        if (bitmap is not null)
        {
            visualHeader = new Border
            {
                Height = 52,
                CornerRadius = new CornerRadius(6),
                Background = bgBrush,
                BorderBrush = (Brush)Application.Current.Resources["BorderSubtleBrush"],
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Child = new Image
                {
                    Source = bitmap,
                    Stretch = Stretch.UniformToFill,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
        }
        else
        {
            visualHeader = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(6),
                Background = bgBrush,
                BorderBrush = (Brush)Application.Current.Resources["BorderStrongBrush"],
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock
                {
                    Text = ObtenerIniciales(titulo),
                    FontSize = 12,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
        }

        var content = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
        content.Children.Add(visualHeader);
        content.Children.Add(new TextBlock
        {
            Text = titulo,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 14,
            MaxLines = 2,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        content.Children.Add(new TextBlock
        {
            Text = subtitulo,
            FontSize = 12,
            Foreground = (Brush)Application.Current.Resources["TextSecondaryBrush"],
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var btn = new Button
        {
            Style = (Style)Application.Current.Resources["TouchButtonStyle"],
            Content = content,
            MinHeight = bitmap is not null ? 108 : 88,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(12, 10, 12, 10),
            CornerRadius = new CornerRadius(10),
            AllowFocusOnInteraction = false
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private async Task SeleccionarProductoParaTicketAsync(ProductoDto prod)
    {
        if (prod.PermiteVentaPorMonto && _multiplicadorPendiente == 1m)
        {
            AbrirModalMontoLibre(prod);
            return;
        }

        await AgregarProductoAlTicketAsync(prod, _multiplicadorPendiente);
        _multiplicadorPendiente = 1m;
        EnfocarCampoCodigo();
    }

    private async Task AgregarProductoAlTicketAsync(ProductoDto prod, decimal cantidad, string? descripcionPersonalizada = null)
    {
        _vm.AgregarLineaProductoAlCarrito(prod, cantidad, descripcionPersonalizada);
        await EvaluarPromosYActualizarAsync();
        EnfocarCampoCodigo();
    }

    // ---------- CARGO RÁPIDO "GENERAL" Y MODO CALCULADORA ----------

    private void OnNumPadCalculatorModeChanged(object? sender, bool isCalculatorMode)
    {
        ActualizarLayoutResponsivo(ActualWidth > 0 ? ActualWidth : 1280, ActualHeight > 0 ? ActualHeight : 800);
        if (!isCalculatorMode)
            EnfocarCampoCodigo();
    }

    private async void OnAddGeneralChargeRequested(object? sender, GeneralChargeRequestedEventArgs e)
    {
        await AgregarCargoGeneralAlTicketAsync(e.Amount, e.CustomDescription);
    }

    private async void OnQuickGeneralChargeClick(object sender, RoutedEventArgs e)
    {
        var montoTexto = await _dialogService.PromptTextAsync(
            "Cargo Rápido General ($)",
            "Ingresa el monto en pesos para agregar como producto 'General':",
            string.Empty);

        if (montoTexto is null)
        {
            EnfocarCampoCodigo();
            return;
        }

        if (!decimal.TryParse(montoTexto.Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var monto) &&
            !decimal.TryParse(montoTexto.Trim(), NumberStyles.Any, CultureInfo.CurrentCulture, out monto))
        {
            ShowStatus("Monto inválido para cargo General.", InfoBarSeverity.Warning);
            EnfocarCampoCodigo();
            return;
        }

        var concepto = await _dialogService.PromptTextAsync(
            "Concepto opcional",
            "Escribe una descripción corta (o deja 'General'):",
            ProductoSistemaConstants.EtiquetaCargoGeneralDefault);

        if (concepto is null)
        {
            EnfocarCampoCodigo();
            return;
        }

        await AgregarCargoGeneralAlTicketAsync(monto, concepto);
    }

    private async Task AgregarCargoGeneralAlTicketAsync(decimal monto, string? descripcionOpcional)
    {
        var lineaRes = PosMainViewModel.CrearLineaCargoGeneral(monto, descripcionOpcional);
        if (lineaRes.IsFailure)
        {
            ShowStatus(lineaRes.ErrorMessage ?? "Monto inválido.", InfoBarSeverity.Warning);
            EnfocarCampoCodigo();
            return;
        }

        // Nunca fusionar cargos General entre sí para preservar cada monto y concepto individual
        _vm.Cart.Items.Add(lineaRes.Value!);
        await EvaluarPromosYActualizarAsync();
        ShowStatus($"Agregado al ticket: {lineaRes.Value!.NombreMostrar} por {lineaRes.Value.PrecioUnitario:C2}", InfoBarSeverity.Success);
        EnfocarCampoCodigo();
    }

    // ---------- EVENTOS DE NAVEGACIÓN DE CATÁLOGO Y BÚSQUEDA DUAL ----------

    private void OnBackToQuickGridClick(object sender, RoutedEventArgs e)
    {
        _deptoActivo = null;
        _deptoPadreActual = null;
        _letraFiltro = "TODOS";
        LimpiarResultadosBusquedaNombre();
        CatalogHeaderText.Text = "Departamentos";
        BackToQuickGridBtn.Visibility = Visibility.Collapsed;
        BackToParentDeptBtn.Visibility = Visibility.Collapsed;
        SubdepartmentsSection.Visibility = Visibility.Collapsed;
        VisualCatalogPanel.Visibility = Visibility.Collapsed;
        QuickAccessScroll.Visibility = Visibility.Visible;
        RenderizarCuadriculaRapida();
        EnfocarCampoCodigo();
    }

    private async void OnBackToParentDeptClick(object sender, RoutedEventArgs e)
    {
        if (_deptoPadreActual is not null)
            await AbrirCatalogoDepartamentoAsync(_deptoPadreActual);
        else
            OnBackToQuickGridClick(sender, e);
    }

    private async void OnOpenAllCatalogClick(object sender, RoutedEventArgs e)
    {
        var term = string.IsNullOrWhiteSpace(BuscarProductoTextBox.Text) ? null : BuscarProductoTextBox.Text.Trim();
        await AbrirCatalogoCompletoAsync(term);
        EnfocarCampoCodigo();
    }

    private async void OnBuscarProductoNombreTextChanged(object sender, TextChangedEventArgs e)
    {
        var term = BuscarProductoTextBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(term))
        {
            LimpiarResultadosBusquedaNombre();
            return;
        }

        var res = await _vm.BuscarProductosPorNombreAsync(term);
        if (res.IsFailure)
        {
            LimpiarResultadosBusquedaNombre();
            return;
        }

        var rows = res.Value!
            .Select(p =>
            {
                var precio = p.PrecioVentaSucursal ?? p.PrecioVenta;
                return new BusquedaNombreItemRow(
                    p,
                    p.Nombre,
                    $"Código: {p.CodigoProducto} · Disp: {p.StockDisponible:0.###} {p.UnidadMedida}",
                    precio.ToString("C2"));
            })
            .ToList();

        _resultadosNombreActuales = rows;
        NameSearchResultsList.ItemsSource = rows;
        NameSearchResultsPanel.Visibility = rows.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnBuscarProductoNombreKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            LimpiarResultadosBusquedaNombre();
            EnfocarCampoCodigo();
            e.Handled = true;
            return;
        }

        if (e.Key == VirtualKey.Enter && _resultadosNombreActuales.Count > 0)
        {
            e.Handled = true;
            await SeleccionarResultadoBusquedaNombreAsync(_resultadosNombreActuales[0].Producto);
        }
    }

    private async void OnNameSearchItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is BusquedaNombreItemRow row)
            await SeleccionarResultadoBusquedaNombreAsync(row.Producto);
    }

    private async Task SeleccionarResultadoBusquedaNombreAsync(ProductoDto prod)
    {
        LimpiarResultadosBusquedaNombre();
        await SeleccionarProductoParaTicketAsync(prod);
        EnfocarCampoCodigo();
    }

    private void LimpiarResultadosBusquedaNombre()
    {
        BuscarProductoTextBox.Text = string.Empty;
        _resultadosNombreActuales = Array.Empty<BusquedaNombreItemRow>();
        NameSearchResultsList.ItemsSource = null;
        NameSearchResultsPanel.Visibility = Visibility.Collapsed;
    }

    // ---------- EVENTOS DEL NUMPAD Y ESCÁNER DE CÓDIGOS ----------

    private void OnNumPadKeyPressed(object? sender, string key)
    {
        CodigoBarrasTextBox.Text = (CodigoBarrasTextBox.Text ?? string.Empty) + key;
        CodigoBarrasTextBox.SelectionStart = CodigoBarrasTextBox.Text.Length;
    }

    private void OnNumPadBackspace(object? sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(CodigoBarrasTextBox.Text))
        {
            CodigoBarrasTextBox.Text = CodigoBarrasTextBox.Text[..^1];
            CodigoBarrasTextBox.SelectionStart = CodigoBarrasTextBox.Text.Length;
        }
    }

    private void OnNumPadClear(object? sender, EventArgs e)
    {
        CodigoBarrasTextBox.Text = string.Empty;
        _multiplicadorPendiente = 1m;
        EnfocarCampoCodigo();
    }

    private void OnNumPadPlus(object? sender, EventArgs e)
    {
        if (decimal.TryParse(CodigoBarrasTextBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var qty) && qty > 0m)
        {
            _multiplicadorPendiente = qty;
            CodigoBarrasTextBox.Text = string.Empty;
            ShowStatus($"Multiplicador activo: x{qty:0.###}. Ahora escanea el código o toca un producto.", InfoBarSeverity.Informational);
            EnfocarCampoCodigo();
        }
    }

    private async void OnNumPadEnter(object? sender, EventArgs e) =>
        await ProcesarCodigoEscaneadoAsync();

    private async void OnCodigoBarrasKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await ProcesarCodigoEscaneadoAsync();
        }
    }

    private async Task ProcesarCodigoEscaneadoAsync()
    {
        var entrada = CodigoBarrasTextBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(entrada))
        {
            EnfocarCampoCodigo();
            return;
        }

        var (codigoLimpio, cantidad) = PosMainViewModel.ExtraerMultiplicadorYCodigo(entrada, _multiplicadorPendiente);
        var prodRes = await _vm.ObtenerProductoPorCodigoAsync(codigoLimpio);

        if (prodRes.IsFailure ||
            prodRes.Value is null ||
            !prodRes.Value.Activo ||
            string.Equals(prodRes.Value.CodigoProducto, ProductoSistemaConstants.CodigoGeneral, StringComparison.OrdinalIgnoreCase))
        {
            var aviso = $"El código '{codigoLimpio}' no existe en el catálogo.";
            ShowStatus(aviso, InfoBarSeverity.Warning);
            _toastService.Show("Código no encontrado", aviso, ToastSeverity.Warning);
            CodigoBarrasTextBox.Text = string.Empty;
            _multiplicadorPendiente = 1m;
            EnfocarCampoCodigo();
            return;
        }

        CodigoBarrasTextBox.Text = string.Empty;
        _multiplicadorPendiente = cantidad;
        await SeleccionarProductoParaTicketAsync(prodRes.Value);
    }

    // ---------- EVENTOS DEL TICKET ----------

    private async void OnIncreaseLineQtyClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is CartLineModel line)
        {
            line.Cantidad += 1m;
            await EvaluarPromosYActualizarAsync();
            EnfocarCampoCodigo();
        }
    }

    private async void OnDecreaseLineQtyClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is CartLineModel line)
        {
            line.Cantidad -= 1m;
            if (line.Cantidad <= 0m)
                _vm.Cart.Items.Remove(line);
            await EvaluarPromosYActualizarAsync();
            EnfocarCampoCodigo();
        }
    }

    private async void OnRemoveSingleLineClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is CartLineModel line)
        {
            _vm.Cart.Items.Remove(line);
            await EvaluarPromosYActualizarAsync();
            EnfocarCampoCodigo();
        }
    }

    private async void OnRemoveSelectedLineClick(object sender, RoutedEventArgs e)
    {
        if (CartList.SelectedItem is CartLineModel line)
        {
            _vm.Cart.Items.Remove(line);
            await EvaluarPromosYActualizarAsync();
        }
        EnfocarCampoCodigo();
    }

    private void OnClearCartClick(object sender, RoutedEventArgs e)
    {
        _vm.Cart.Clear();
        _promoDiscountPreview = 0m;
        _multiplicadorPendiente = 1m;
        CodigoBarrasTextBox.Text = string.Empty;
        LimpiarResultadosBusquedaNombre();
        RefrescarCarritoUi();
        EnfocarCampoCodigo();
    }

    private async void OnQuickDiscountClick(object sender, RoutedEventArgs e)
    {
        var input = await _dialogService.PromptTextAsync(
            "Descuento Rápido Global ($)",
            "Ingresa el descuento en pesos para esta venta:",
            _vm.Cart.DescuentoRapidoGlobal.ToString("0.00"));

        if (input is null)
        {
            EnfocarCampoCodigo();
            return;
        }

        if (!decimal.TryParse(input, out var desc) || desc < 0m)
        {
            ShowStatus("Monto de descuento inválido.", InfoBarSeverity.Warning);
            EnfocarCampoCodigo();
            return;
        }

        _vm.Cart.DescuentoRapidoGlobal = desc;
        ActualizarResumenTotales();
        EnfocarCampoCodigo();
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
        var subtotal = _vm.Cart.Items.Sum(i => i.Subtotal);
        var descGlobal = _vm.Cart.DescuentoRapidoGlobal;
        var descPromo = Math.Min(_promoDiscountPreview, Math.Max(0m, subtotal - descGlobal));
        _totalActual = Math.Max(0m, Math.Round(subtotal - descGlobal - descPromo, 2, MidpointRounding.AwayFromZero));

        TicketHeaderText.Text = $"Ticket actual ({_vm.Cart.Items.Count} artículos)";
        PromoBadgeText.Text = descPromo > 0m ? $"Promo aplicada: -{descPromo:C2}" : string.Empty;
        SubtotalsDetailText.Text = $"Subtotal: {subtotal:C2} · Desc: {descGlobal:C2} · Promos: {descPromo:C2}";
        GiantTotalText.Text = _totalActual.ToString("C2");
    }

    // ---------- MODAL UNIFICADO DE COBRO Y VENTANA PERSISTENTE DE CAMBIO ----------

    private async void OnOpenCheckoutClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (_vm.Cart.Items.Count == 0)
        {
            ShowStatus("Agrega al menos un producto al ticket antes de cobrar.", InfoBarSeverity.Warning);
            return;
        }

        ActualizarResumenTotales();

        var pago = await _checkoutModal.ShowCheckoutAsync(new PaymentCheckoutRequest(
            _totalActual,
            Titulo: "Cobrar Venta",
            EtiquetaCancelar: "✕ Volver al Ticket",
            EtiquetaConfirmar: "CONFIRMAR COBRO",
            MostrarReferenciaExterna: true));

        if (pago is null)
        {
            EnfocarCampoCodigo();
            return;
        }

        OpenCheckoutBtn.IsEnabled = false;
        try
        {
            var res = await _vm.CobrarAsync(
                pago.MetodoPagoCodigo,
                _vm.Cart.DescuentoRapidoGlobal,
                pago.EfectivoRecibido,
                pago.ReferenciaExterna);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var cobro = res.Value!;
            var v = cobro.Venta;
            _promoDiscountPreview = 0m;
            RefrescarCarritoUi();

            if (!string.IsNullOrWhiteSpace(cobro.AvisoImpresion))
            {
                ShowStatus($"Venta {v.FolioVenta} ({v.TotalVenta:C2} | Cambio: {v.CambioTotal:C2}). {cobro.AvisoImpresion}", InfoBarSeverity.Warning);
            }
            else
            {
                var ticketTag = cobro.TicketImpreso ? " · Ticket impreso" : string.Empty;
                ShowStatus($"Venta {v.FolioVenta} completada · Total: {v.TotalVenta:C2} · Cambio: {v.CambioTotal:C2}{ticketTag}", InfoBarSeverity.Success);
            }

            if (cobro.EsPagoEfectivo)
            {
                await _checkoutModal.ShowCashChangeAsync(
                    new CashChangeSummary(
                        "Venta en Efectivo Completada",
                        $"Folio: {v.FolioVenta}",
                        v.TotalVenta,
                        cobro.Pagado,
                        v.CambioTotal,
                        cobro.AvisoImpresion),
                    onReprintTicketAsync: () => _vm.ReimprimirTicketAsync(cobro));
            }

            await CargarDatosInicialesAsync();
        }
        finally
        {
            OpenCheckoutBtn.IsEnabled = true;
            EnfocarCampoCodigo();
        }
    }

    // ---------- OVERLAY VENTA POR MONTO LIBRE ----------

    private void AbrirModalMontoLibre(ProductoDto prod)
    {
        _productoMontoLibre = prod;
        _modoVentaPorMonto = true;
        var precio = prod.PrecioVentaSucursal ?? prod.PrecioVenta;
        AmountSaleTitle.Text = prod.Nombre;
        AmountSaleSubtitle.Text = $"Precio: {precio:C2} / {prod.UnidadMedida}";
        AmountSaleInputBox.Text = string.Empty;
        AplicarModoMontoLibre();
        AmountSaleOverlay.Visibility = Visibility.Visible;
        AmountSaleInputBox.Focus(FocusState.Programmatic);
    }

    private void OnCloseAmountSaleClick(object sender, RoutedEventArgs e)
    {
        _productoMontoLibre = null;
        AmountSaleOverlay.Visibility = Visibility.Collapsed;
        EnfocarCampoCodigo();
    }

    private void OnAmountModeClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag)
        {
            _modoVentaPorMonto = tag == "MONTO";
            AplicarModoMontoLibre();
        }
    }

    private void AplicarModoMontoLibre()
    {
        var primary = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        AmountModePesosBtn.Style = _modoVentaPorMonto ? primary : normal;
        AmountModeQtyBtn.Style = _modoVentaPorMonto ? normal : primary;
        AmountSaleInputBox.Header = _modoVentaPorMonto ? "Monto exacto en pesos ($)" : $"Cantidad ({_productoMontoLibre?.UnidadMedida ?? "PZA"})";
        ActualizarPreviewMontoLibre();
    }

    private void OnAmountSaleInputChanged(object sender, TextChangedEventArgs e) =>
        ActualizarPreviewMontoLibre();

    private void OnAmountNumPadKey(object? sender, string key)
    {
        if (key == "." && (AmountSaleInputBox.Text?.Contains('.') == true))
            return;
        AmountSaleInputBox.Text = (AmountSaleInputBox.Text ?? string.Empty) + key;
    }

    private void OnAmountNumPadBackspace(object? sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(AmountSaleInputBox.Text))
            AmountSaleInputBox.Text = AmountSaleInputBox.Text[..^1];
    }

    private void OnAmountNumPadClear(object? sender, EventArgs e) =>
        AmountSaleInputBox.Text = string.Empty;

    private async void OnAmountNumPadEnter(object? sender, EventArgs e)
    {
        if (_productoMontoLibre is null)
            return;

        if (!decimal.TryParse(AmountSaleInputBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var val) || val <= 0m)
        {
            ShowStatus("Captura un valor mayor a cero.", InfoBarSeverity.Warning);
            return;
        }

        var prod = _productoMontoLibre;
        var precio = prod.PrecioVentaSucursal ?? prod.PrecioVenta;
        decimal cantidad;

        if (_modoVentaPorMonto)
        {
            var calc = _vm.CalcularCantidadPorMonto(precio, val);
            if (calc.IsFailure)
            {
                ShowStatus(calc.ErrorMessage ?? "No se pudo calcular la cantidad.", InfoBarSeverity.Warning);
                return;
            }
            cantidad = calc.Value;
        }
        else
        {
            cantidad = val;
        }

        _productoMontoLibre = null;
        AmountSaleOverlay.Visibility = Visibility.Collapsed;
        await AgregarProductoAlTicketAsync(prod, cantidad);
    }

    private void ActualizarPreviewMontoLibre()
    {
        if (_productoMontoLibre is null)
            return;

        var precio = _productoMontoLibre.PrecioVentaSucursal ?? _productoMontoLibre.PrecioVenta;
        if (!decimal.TryParse(AmountSaleInputBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var val) || val <= 0m)
        {
            AmountSalePreviewText.Text = string.Empty;
            return;
        }

        if (_modoVentaPorMonto)
        {
            var calc = _vm.CalcularCantidadPorMonto(precio, val);
            AmountSalePreviewText.Text = calc.IsSuccess
                ? $"Equivale a {calc.Value:0.###} {_productoMontoLibre.UnidadMedida} = {val:C2}"
                : calc.ErrorMessage ?? string.Empty;
        }
        else
        {
            var importe = Math.Round(val * precio, 2, MidpointRounding.AwayFromZero);
            AmountSalePreviewText.Text = $"{val:0.###} {_productoMontoLibre.UnidadMedida} × {precio:C2} = {importe:C2}";
        }
    }

    // ---------- NAVEGACIÓN ----------

    private void OnOpenMenuHubClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<MenuHubPage>();

    private void OnGoAdvanceOrderClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<CheckoutAdvanceOrderPage>();

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }

    private static string ObtenerIniciales(string texto)
    {
        var partes = texto.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length == 0) return "•";
        if (partes.Length == 1) return partes[0].Length >= 2 ? partes[0][..2].ToUpperInvariant() : partes[0].ToUpperInvariant();
        return $"{char.ToUpperInvariant(partes[0][0])}{char.ToUpperInvariant(partes[1][0])}";
    }

    private static SolidColorBrush ParseHexBrush(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex) || hex.Length != 7 || hex[0] != '#')
            return new SolidColorBrush(fallback);

        if (byte.TryParse(hex.AsSpan(1, 2), NumberStyles.HexNumber, null, out var r) &&
            byte.TryParse(hex.AsSpan(3, 2), NumberStyles.HexNumber, null, out var g) &&
            byte.TryParse(hex.AsSpan(5, 2), NumberStyles.HexNumber, null, out var b))
        {
            return new SolidColorBrush(Color.FromArgb(255, r, g, b));
        }

        return new SolidColorBrush(fallback);
    }

    private sealed record BusquedaNombreItemRow(
        ProductoDto Producto,
        string Nombre,
        string Subtitulo,
        string PrecioTexto);
}
