using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Sales.DTOs;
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

    private IReadOnlyList<ProductoDto> _catalogoActual = Array.Empty<ProductoDto>();
    private IReadOnlyList<DepartamentoDto> _departamentos = Array.Empty<DepartamentoDto>();
    private IReadOnlyList<AccesoRapidoPosDto> _accesosRapidos = Array.Empty<AccesoRapidoPosDto>();

    private decimal _promoDiscountPreview;
    private decimal _totalActual;
    private decimal _multiplicadorPendiente = 1m;
    private string _letraFiltro = "TODOS";
    private int? _deptoActivoId;
    private string _metodoPagoSeleccionado = "EFECTIVO";

    private ProductoDto? _productoMontoLibre;
    private bool _modoVentaPorMonto = true;

    public PosMainPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PosMainViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
        _dialogService = App.GetRequiredService<IDialogService>();

        ConstruirBarraAlfabetica();
        _vm.Session.SessionChanged += OnSessionChanged;
        Unloaded += (_, _) => _vm.Session.SessionChanged -= OnSessionChanged;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        AplicarReflowTactil();
        await CargarDatosInicialesAsync();
        RefrescarCarritoUi();
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            AplicarReflowTactil();
            RenderizarCuadriculaRapida();
        });
    }

    /// <summary>
    /// Reflow dinámico automático: cuando el teclado numérico o la cuadrícula rápida están ocultos,
    /// sus contenedores se colapsan a 0 px y los demás paneles ocupan el 100% sin espacios muertos.
    /// </summary>
    private void AplicarReflowTactil()
    {
        var mostrarNumPad = _vm.Session.DebeMostrarNumPadPos;
        RightPanelBorder.Visibility = mostrarNumPad ? Visibility.Visible : Visibility.Collapsed;
        RightPanelColumn.Width = mostrarNumPad ? new GridLength(340) : new GridLength(0);
        CompactActionBar.Visibility = mostrarNumPad ? Visibility.Collapsed : Visibility.Visible;

        CheckoutNumPad.Visibility = mostrarNumPad ? Visibility.Visible : Visibility.Collapsed;
        CheckoutNumPadCol.Width = mostrarNumPad ? new GridLength(320) : new GridLength(0);
        AmountSaleNumPad.Visibility = mostrarNumPad ? Visibility.Visible : Visibility.Collapsed;

        var mostrarCuadricula = _vm.Session.MostrarCuadriculaRapidaPos;
        QuickZoneBorder.Visibility = mostrarCuadricula ? Visibility.Visible : Visibility.Collapsed;
        QuickZoneRow.Height = mostrarCuadricula ? new GridLength(1.15, GridUnitType.Star) : new GridLength(0);

        ActiveUserText.Text = $"{_vm.Session.NombreUsuario} ({_vm.Session.RolCodigo}) · {_vm.Session.NombreCaja}";
    }

    private async Task CargarDatosInicialesAsync()
    {
        var deptosRes = await _vm.ListarDepartamentosAsync();
        if (deptosRes.IsSuccess)
            _departamentos = deptosRes.Value!;

        var accesosRes = await _vm.ListarAccesosRapidosAsync();
        if (accesosRes.IsSuccess)
            _accesosRapidos = accesosRes.Value!;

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

        var tiles = new List<(string Titulo, string Subtitulo, string ColorHex, Action OnClick)>();

        if (_accesosRapidos.Count > 0)
        {
            foreach (var acceso in _accesosRapidos)
            {
                var acc = acceso;
                var sub = acc.TipoAcceso switch
                {
                    EstadosConstants.TipoAccesoRapido.Producto => acc.PrecioProducto.HasValue ? $"{acc.PrecioProducto.Value:C2}" : (acc.CodigoProducto ?? "Producto"),
                    EstadosConstants.TipoAccesoRapido.Departamento => "Departamento",
                    _ => "Monto libre"
                };
                tiles.Add((acc.EtiquetaCorta, sub, acc.ColorTarjetaHex, () => _ = EjecutarAccesoRapidoAsync(acc)));
            }
        }
        else
        {
            // Si aún no hay accesos rápidos personalizados, mostrar departamentos y primeros productos frecuentes
            foreach (var depto in _departamentos.Take(cols))
            {
                var d = depto;
                tiles.Add((d.Nombre, "Departamento", d.ColorTarjetaHex, () => _ = AbrirCatalogoDepartamentoAsync(d)));
            }

            foreach (var prod in _catalogoActual.Take(Math.Max(cols, 12)))
            {
                var p = prod;
                var precio = p.PrecioVentaSucursal ?? p.PrecioVenta;
                var badge = p.PermiteVentaPorMonto ? $"{precio:C2}/{p.UnidadMedida} · $" : $"{precio:C2}";
                tiles.Add((p.Nombre, badge, p.ColorTarjetaHex, () => _ = SeleccionarProductoParaTicketAsync(p)));
            }
        }

        if (tiles.Count == 0)
        {
            QuickAccessGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var empty = new TextBlock
            {
                Text = "Sin productos todavía. Agrega productos en Menú → Alta / Edición Producto.",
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
            var btn = CrearTarjetaTactil(t.Titulo, t.Subtitulo, t.ColorHex, t.OnClick);
            Grid.SetRow(btn, i / cols);
            Grid.SetColumn(btn, i % cols);
            QuickAccessGrid.Children.Add(btn);
        }
    }

    private async Task EjecutarAccesoRapidoAsync(AccesoRapidoPosDto acceso)
    {
        if (acceso.TipoAcceso == EstadosConstants.TipoAccesoRapido.Departamento && acceso.DepartamentoId.HasValue)
        {
            var depto = _departamentos.FirstOrDefault(d => d.DepartamentoId == acceso.DepartamentoId.Value);
            if (depto is not null)
                await AbrirCatalogoDepartamentoAsync(depto);
            return;
        }

        if (acceso.TipoAcceso == EstadosConstants.TipoAccesoRapido.Producto && !string.IsNullOrWhiteSpace(acceso.CodigoProducto))
        {
            var prodRes = await _vm.ObtenerProductoPorCodigoAsync(acceso.CodigoProducto);
            if (prodRes.IsSuccess)
                await SeleccionarProductoParaTicketAsync(prodRes.Value!);
            else
                ShowStatus(prodRes.ErrorMessage ?? "Producto no disponible.", InfoBarSeverity.Warning);
            return;
        }

        // VENTA_RAPIDA: abrir catálogo completo
        await AbrirCatalogoCompletoAsync(null);
    }

    private async Task AbrirCatalogoDepartamentoAsync(DepartamentoDto depto)
    {
        _deptoActivoId = depto.DepartamentoId;
        _letraFiltro = "TODOS";
        CatalogHeaderText.Text = $"Departamento: {depto.Nombre}";
        BackToQuickGridBtn.Visibility = Visibility.Visible;
        QuickAccessScroll.Visibility = Visibility.Collapsed;
        VisualCatalogPanel.Visibility = Visibility.Visible;

        var res = await _vm.BuscarProductosAsync(null, depto.DepartamentoId);
        if (res.IsSuccess)
        {
            _catalogoActual = res.Value!;
            RenderizarCatalogoVisual();
        }
    }

    private async Task AbrirCatalogoCompletoAsync(string? termino)
    {
        _deptoActivoId = null;
        _letraFiltro = "TODOS";
        CatalogHeaderText.Text = string.IsNullOrWhiteSpace(termino) ? "Catálogo Completo" : $"Resultados: \"{termino}\"";
        BackToQuickGridBtn.Visibility = Visibility.Visible;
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
            _letraFiltro == "TODOS" ||
            (!string.IsNullOrWhiteSpace(p.Nombre) &&
             p.Nombre.TrimStart().StartsWith(_letraFiltro, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var cols = Math.Clamp((int)_vm.Session.ColumnasCuadriculaPos, 3, 6);
        for (var c = 0; c < cols; c++)
            CatalogProductsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        if (filtrados.Count == 0)
        {
            CatalogProductsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var empty = new TextBlock
            {
                Text = "No hay productos que coincidan con este filtro.",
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

            var btn = CrearTarjetaTactil(p.Nombre, sub, p.ColorTarjetaHex, () => _ = SeleccionarProductoParaTicketAsync(p));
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
                MinWidth = 44,
                MinHeight = 36,
                Padding = new Thickness(2),
                FontSize = 13,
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

    private Button CrearTarjetaTactil(string titulo, string subtitulo, string colorHex, Action onClick)
    {
        var iniciales = ObtenerIniciales(titulo);
        var bgBrush = ParseHexBrush(colorHex, Color.FromArgb(255, 241, 245, 249));

        var content = new StackPanel { Spacing = 4, HorizontalAlignment = HorizontalAlignment.Stretch };
        content.Children.Add(new Grid
        {
            Children =
            {
                new Border
                {
                    Width = 30,
                    Height = 30,
                    CornerRadius = new CornerRadius(6),
                    Background = bgBrush,
                    BorderBrush = (Brush)Application.Current.Resources["BorderStrongBrush"],
                    BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Child = new TextBlock
                    {
                        Text = iniciales,
                        FontSize = 12,
                        FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            }
        });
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
            Content = content,
            MinHeight = 84,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(10, 8, 10, 8),
            CornerRadius = new CornerRadius(10),
            Background = (Brush)Application.Current.Resources["SurfaceCardBrush"],
            BorderBrush = (Brush)Application.Current.Resources["BorderStrongBrush"],
            BorderThickness = new Thickness(1),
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
    }

    private async Task AgregarProductoAlTicketAsync(ProductoDto prod, decimal cantidad)
    {
        var precio = prod.PrecioVentaSucursal ?? prod.PrecioVenta;
        var existente = _vm.Cart.Items.FirstOrDefault(i =>
            string.Equals(i.CodigoProducto, prod.CodigoProducto, StringComparison.OrdinalIgnoreCase)
            && i.DescuentoRapidoItem == 0m
            && i.PrecioUnitario == precio);

        if (existente is not null)
        {
            existente.Cantidad = Math.Round(existente.Cantidad + cantidad, 3, MidpointRounding.AwayFromZero);
        }
        else
        {
            _vm.Cart.Items.Add(new CartLineModel
            {
                CodigoProducto = prod.CodigoProducto,
                NombreProducto = prod.Nombre,
                Cantidad = Math.Round(cantidad, 3, MidpointRounding.AwayFromZero),
                PrecioUnitario = precio,
                DescuentoRapidoItem = 0m
            });
        }

        await EvaluarPromosYActualizarAsync();
    }

    // ---------- EVENTOS DE NAVEGACIÓN DE CATÁLOGO Y BÚSQUEDA ----------

    private void OnBackToQuickGridClick(object sender, RoutedEventArgs e)
    {
        _deptoActivoId = null;
        _letraFiltro = "TODOS";
        SearchBox.Text = string.Empty;
        CatalogHeaderText.Text = "Accesos Rápidos";
        BackToQuickGridBtn.Visibility = Visibility.Collapsed;
        VisualCatalogPanel.Visibility = Visibility.Collapsed;
        QuickAccessScroll.Visibility = Visibility.Visible;
        RenderizarCuadriculaRapida();
    }

    private async void OnOpenAllCatalogClick(object sender, RoutedEventArgs e) =>
        await AbrirCatalogoCompletoAsync(string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim());

    private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        var term = SearchBox.Text?.Trim();
        if (string.IsNullOrEmpty(term))
        {
            if (VisualCatalogPanel.Visibility == Visibility.Visible)
                await AbrirCatalogoCompletoAsync(null);
            return;
        }

        await AbrirCatalogoCompletoAsync(term);
    }

    private async void OnSearchBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter)
            return;

        var term = SearchBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(term))
            return;

        var exacto = await _vm.ObtenerProductoPorCodigoAsync(term);
        if (exacto.IsSuccess)
        {
            await SeleccionarProductoParaTicketAsync(exacto.Value!);
            SearchBox.Text = string.Empty;
            e.Handled = true;
        }
    }

    // ---------- EVENTOS DEL NUMPAD Y CAPTURA DE CÓDIGOS CORTOS ----------

    private void OnNumPadKeyPressed(object? sender, string key)
    {
        CodeBufferBox.Text = (CodeBufferBox.Text ?? string.Empty) + key;
    }

    private void OnNumPadBackspace(object? sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(CodeBufferBox.Text))
            CodeBufferBox.Text = CodeBufferBox.Text[..^1];
    }

    private void OnNumPadClear(object? sender, EventArgs e)
    {
        CodeBufferBox.Text = string.Empty;
        _multiplicadorPendiente = 1m;
    }

    private void OnNumPadPlus(object? sender, EventArgs e)
    {
        if (decimal.TryParse(CodeBufferBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var qty) && qty > 0m)
        {
            _multiplicadorPendiente = qty;
            CodeBufferBox.Text = string.Empty;
            ShowStatus($"Multiplicador activo: x{qty:0.###}. Ahora captura el código o toca un producto.", InfoBarSeverity.Informational);
        }
    }

    private async void OnNumPadEnter(object? sender, EventArgs e) =>
        await ProcesarCodigoBufferAsync(CodeBufferBox);

    private async void OnCodeInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && sender is TextBox tb)
        {
            await ProcesarCodigoBufferAsync(tb);
            e.Handled = true;
        }
    }

    private async Task ProcesarCodigoBufferAsync(TextBox sourceBox)
    {
        var codigo = sourceBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(codigo))
            return;

        var prodRes = await _vm.ObtenerProductoPorCodigoAsync(codigo);
        if (prodRes.IsFailure)
        {
            ShowStatus(prodRes.ErrorMessage ?? $"Producto '{codigo}' no encontrado.", InfoBarSeverity.Warning);
            return;
        }

        sourceBox.Text = string.Empty;
        await SeleccionarProductoParaTicketAsync(prodRes.Value!);
    }

    // ---------- EVENTOS DEL TICKET ----------

    private async void OnIncreaseLineQtyClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is CartLineModel line)
        {
            line.Cantidad += 1m;
            await EvaluarPromosYActualizarAsync();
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
        }
    }

    private async void OnRemoveSingleLineClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is CartLineModel line)
        {
            _vm.Cart.Items.Remove(line);
            await EvaluarPromosYActualizarAsync();
        }
    }

    private async void OnRemoveSelectedLineClick(object sender, RoutedEventArgs e)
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
        _multiplicadorPendiente = 1m;
        CodeBufferBox.Text = string.Empty;
        RefrescarCarritoUi();
    }

    private async void OnQuickDiscountClick(object sender, RoutedEventArgs e)
    {
        var input = await _dialogService.PromptTextAsync(
            "Descuento Rápido Global ($)",
            "Ingresa el descuento en pesos para esta venta:",
            _vm.Cart.DescuentoRapidoGlobal.ToString("0.00"));

        if (input is null)
            return;

        if (!decimal.TryParse(input, out var desc) || desc < 0m)
        {
            ShowStatus("Monto de descuento inválido.", InfoBarSeverity.Warning);
            return;
        }

        _vm.Cart.DescuentoRapidoGlobal = desc;
        ActualizarResumenTotales();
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

    // ---------- OVERLAY DE COBRO DEDICADO ----------

    private void OnOpenCheckoutClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (_vm.Cart.Items.Count == 0)
        {
            ShowStatus("Agrega al menos un producto al ticket antes de cobrar.", InfoBarSeverity.Warning);
            return;
        }

        ActualizarResumenTotales();
        _metodoPagoSeleccionado = "EFECTIVO";
        CheckoutTotalText.Text = _totalActual.ToString("C2");
        CheckoutCashInput.Text = string.Empty;
        CheckoutRefBox.Text = string.Empty;
        CheckoutErrorBar.IsOpen = false;
        AplicarEstiloMetodoPago();
        RecalcularCambioCheckout();
        CheckoutOverlay.Visibility = Visibility.Visible;
        CheckoutCashInput.Focus(FocusState.Programmatic);
    }

    private void OnCloseCheckoutClick(object sender, RoutedEventArgs e) =>
        CheckoutOverlay.Visibility = Visibility.Collapsed;

    private void OnSelectPaymentMethodClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string metodo)
        {
            _metodoPagoSeleccionado = metodo;
            AplicarEstiloMetodoPago();
            RecalcularCambioCheckout();
        }
    }

    private void AplicarEstiloMetodoPago()
    {
        var primary = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];

        PayMethodCashBtn.Style = _metodoPagoSeleccionado == "EFECTIVO" ? primary : normal;
        PayMethodMpBtn.Style = _metodoPagoSeleccionado == "TARJETA_MP" ? primary : normal;
        PayMethodTransferBtn.Style = _metodoPagoSeleccionado == "TRANSFERENCIA" ? primary : normal;

        var esEfectivo = _metodoPagoSeleccionado == "EFECTIVO";
        CheckoutCashPanel.Visibility = esEfectivo ? Visibility.Visible : Visibility.Collapsed;
        CheckoutExternalRefPanel.Visibility = esEfectivo ? Visibility.Collapsed : Visibility.Visible;
        CheckoutNumPad.IsEnabled = esEfectivo;
    }

    private void OnQuickCashClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tag)
            return;

        CheckoutCashInput.Text = tag == "EXACT"
            ? _totalActual.ToString("0.00", CultureInfo.InvariantCulture)
            : tag;
    }

    private void OnCheckoutCashChanged(object sender, TextChangedEventArgs e) =>
        RecalcularCambioCheckout();

    private void OnCheckoutNumPadKey(object? sender, string key)
    {
        if (key == "." && (CheckoutCashInput.Text?.Contains('.') == true))
            return;
        CheckoutCashInput.Text = (CheckoutCashInput.Text ?? string.Empty) + key;
    }

    private void OnCheckoutNumPadBackspace(object? sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(CheckoutCashInput.Text))
            CheckoutCashInput.Text = CheckoutCashInput.Text[..^1];
    }

    private void OnCheckoutNumPadClear(object? sender, EventArgs e) =>
        CheckoutCashInput.Text = string.Empty;

    private async void OnConfirmCheckoutNumPadEnter(object? sender, EventArgs e) =>
        await ConfirmarCobroAsync();

    private async void OnConfirmCheckoutClick(object sender, RoutedEventArgs e) =>
        await ConfirmarCobroAsync();

    private void RecalcularCambioCheckout()
    {
        if (_metodoPagoSeleccionado != "EFECTIVO")
        {
            CheckoutReceivedText.Text = _totalActual.ToString("C2");
            CheckoutChangeLabel.Text = "CAMBIO";
            CheckoutChangeText.Text = "$0.00";
            CheckoutChangeText.Foreground = (Brush)Application.Current.Resources["SuccessBrush"];
            ConfirmCheckoutBtn.IsEnabled = true;
            return;
        }

        decimal.TryParse(CheckoutCashInput.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var recibido);
        CheckoutReceivedText.Text = recibido.ToString("C2");

        var diff = Math.Round(recibido - _totalActual, 2, MidpointRounding.AwayFromZero);
        if (diff < 0m)
        {
            CheckoutChangeLabel.Text = "FALTA";
            CheckoutChangeText.Text = Math.Abs(diff).ToString("C2");
            CheckoutChangeText.Foreground = (Brush)Application.Current.Resources["DangerBrush"];
            // Bloqueo estricto si el efectivo recibido es menor al total
            ConfirmCheckoutBtn.IsEnabled = false;
        }
        else
        {
            CheckoutChangeLabel.Text = "CAMBIO";
            CheckoutChangeText.Text = diff.ToString("C2");
            CheckoutChangeText.Foreground = (Brush)Application.Current.Resources["SuccessBrush"];
            ConfirmCheckoutBtn.IsEnabled = true;
        }
    }

    private async Task ConfirmarCobroAsync()
    {
        CheckoutErrorBar.IsOpen = false;
        decimal? efectivo = null;
        if (_metodoPagoSeleccionado == "EFECTIVO")
        {
            if (!decimal.TryParse(CheckoutCashInput.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var ef) || ef < _totalActual)
            {
                CheckoutErrorBar.Message = "El efectivo recibido debe ser igual o mayor al total a cobrar.";
                CheckoutErrorBar.IsOpen = true;
                return;
            }
            efectivo = ef;
        }

        ConfirmCheckoutBtn.IsEnabled = false;
        try
        {
            var refExt = string.IsNullOrWhiteSpace(CheckoutRefBox.Text) ? null : CheckoutRefBox.Text.Trim();
            var res = await _vm.CobrarAsync(_metodoPagoSeleccionado, _vm.Cart.DescuentoRapidoGlobal, efectivo, refExt);
            if (res.IsFailure)
            {
                CheckoutErrorBar.Message = $"{res.ErrorCode}: {res.ErrorMessage}";
                CheckoutErrorBar.IsOpen = true;
                return;
            }

            var v = res.Value!;
            CheckoutOverlay.Visibility = Visibility.Collapsed;
            _promoDiscountPreview = 0m;
            RefrescarCarritoUi();
            ShowStatus($"Venta {v.FolioVenta} completada · Total: {v.TotalVenta:C2} · Cambio: {v.CambioTotal:C2}", InfoBarSeverity.Success);
            await CargarDatosInicialesAsync();
        }
        finally
        {
            RecalcularCambioCheckout();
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
}
