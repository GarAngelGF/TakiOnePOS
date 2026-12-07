using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.CashFlow;

namespace TakiOneWUI.Presentation.Views.CashFlow;

public sealed partial class CashFlowPage : Page
{
    private readonly CashFlowViewModel _vm;
    private readonly IDialogService _dialogService;

    private string _modoActual = CashFlowViewModel.ModoSalidaEfectivo;
    private IReadOnlyList<CategoriaMovimientoDto> _categorias = Array.Empty<CategoriaMovimientoDto>();
    private CategoriaMovimientoDto? _categoriaSeleccionada;

    public CashFlowPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CashFlowViewModel>();
        _dialogService = App.GetRequiredService<IDialogService>();
        _vm.Session.SessionChanged += OnSessionChanged;
        Unloaded += (_, _) => _vm.Session.SessionChanged -= OnSessionChanged;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        AplicarReflowNumPad();
        ActualizarEstiloModo();
        await CargarResumenEfectivoAsync();
        await CargarCategoriasAsync();
    }

    private void OnSessionChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(AplicarReflowNumPad);

    private void AplicarReflowNumPad()
    {
        CashFlowNumPad.Visibility = _vm.Session.DebeMostrarNumPadPos ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnSelectModoEfectivoClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string modo)
        {
            _modoActual = modo;
            ActualizarEstiloModo();
            await CargarCategoriasAsync();
        }
    }

    private void ActualizarEstiloModo()
    {
        var primary = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        ModoSalidaBtn.Style = _modoActual == CashFlowViewModel.ModoSalidaEfectivo ? primary : normal;
        ModoEntradaBtn.Style = _modoActual == CashFlowViewModel.ModoEntradaEfectivo ? primary : normal;
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e)
    {
        await CargarResumenEfectivoAsync();
        await CargarCategoriasAsync();
    }

    private async Task CargarResumenEfectivoAsync()
    {
        var res = await _vm.ObtenerResumenEfectivoActualAsync();
        if (res.IsSuccess && res.Value is not null)
        {
            var r = res.Value;
            EfectivoActualText.Text = r.EfectivoActualEnCaja.ToString("C2");
            CajaNombreSaldoText.Text = $"{r.NombreCaja} · {r.CantidadOperacionesPeriodo} mov. en periodo";
            ResumenFlujoPeriodoText.Text =
                $"Entradas ef.: +{r.TotalEntradasEfectivoPeriodo:C2} · Retiros/salidas: -{r.TotalRetirosSalidasEfectivoPeriodo:C2}";
        }
    }

    private async Task CargarCategoriasAsync()
    {
        var res = await _vm.ListarCategoriasAsync(_modoActual);
        if (res.IsFailure)
            return;

        _categorias = res.Value!;
        _categoriaSeleccionada = _categorias.FirstOrDefault();
        RenderizarTarjetasCategorias();
        ActualizarPanelCategoriaSeleccionada();
    }

    private void RenderizarTarjetasCategorias()
    {
        CategoriesCardsGrid.Children.Clear();
        CategoriesCardsGrid.ColumnDefinitions.Clear();
        CategoriesCardsGrid.RowDefinitions.Clear();

        const int cols = 3;
        for (var c = 0; c < cols; c++)
            CategoriesCardsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var rows = Math.Max(1, (int)Math.Ceiling(_categorias.Count / (double)cols));
        for (var r = 0; r < rows; r++)
            CategoriesCardsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var primary = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];

        for (var i = 0; i < _categorias.Count; i++)
        {
            var cat = _categorias[i];
            var selected = _categoriaSeleccionada?.CategoriaMovimientoId == cat.CategoriaMovimientoId;
            var badge = cat.RequiereConcepto ? "Requiere concepto" : "Registro 1-Tap";
            if (cat.RequiereAutorizacionAdmin)
                badge += " · PIN Admin";

            var sp = new StackPanel { Spacing = 3 };
            sp.Children.Add(new TextBlock { Text = cat.Nombre, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = badge, FontSize = 12, Opacity = 0.85 });

            var btn = new Button
            {
                Content = sp,
                Style = selected ? primary : normal,
                MinHeight = 76,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left
            };
            btn.Click += (_, _) =>
            {
                _categoriaSeleccionada = cat;
                RenderizarTarjetasCategorias();
                ActualizarPanelCategoriaSeleccionada();
            };

            Grid.SetRow(btn, i / cols);
            Grid.SetColumn(btn, i % cols);
            CategoriesCardsGrid.Children.Add(btn);
        }
    }

    private void ActualizarPanelCategoriaSeleccionada()
    {
        if (_categoriaSeleccionada is null)
        {
            SelectedCategoryText.Text = "Sin categorías activas para esta naturaleza.";
            ConceptoBox.Visibility = Visibility.Collapsed;
            return;
        }

        SelectedCategoryText.Text = _categoriaSeleccionada.RequiereConcepto
            ? $"{_categoriaSeleccionada.Nombre} · Captura el concepto obligatorio"
            : $"{_categoriaSeleccionada.Nombre} · Registro rápido sin teclado alfabético";

        ConceptoBox.Visibility = _categoriaSeleccionada.RequiereConcepto ? Visibility.Visible : Visibility.Collapsed;
        if (!_categoriaSeleccionada.RequiereConcepto)
            ConceptoBox.Text = string.Empty;
    }

    private void OnNumPadKey(object? sender, string key)
    {
        if (key == "." && (MontoBox.Text?.Contains('.') == true))
            return;
        MontoBox.Text = (MontoBox.Text ?? string.Empty) + key;
    }

    private void OnNumPadBackspace(object? sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(MontoBox.Text))
            MontoBox.Text = MontoBox.Text[..^1];
    }

    private void OnNumPadClear(object? sender, EventArgs e) =>
        MontoBox.Text = string.Empty;

    private async void OnNumPadEnter(object? sender, EventArgs e) =>
        await RegistrarMovimientoAsync();

    private async void OnRegistrarClick(object sender, RoutedEventArgs e) =>
        await RegistrarMovimientoAsync();

    private async void OnAbrirCajonDirectoClick(object sender, RoutedEventArgs e)
    {
        AbrirCajonDirectoBtn.IsEnabled = false;
        try
        {
            var res = await _vm.AbrirCajonDirectoAsync(
                _categoriaSeleccionada?.NaturalezaCodigo ?? _modoActual,
                _categoriaSeleccionada?.Nombre,
                ConceptoBox.Text);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            if (res.Value!.CajonAbierto)
                ShowStatus($"Cajón abierto y auditado (#{res.Value.AperturaCajonId}).", InfoBarSeverity.Success);
            else
                ShowStatus(res.Value.AvisoCajon ?? "Apertura registrada, pero la impresora no respondió al pulso físico.", InfoBarSeverity.Warning);
        }
        finally
        {
            AbrirCajonDirectoBtn.IsEnabled = true;
            MontoBox.Focus(FocusState.Programmatic);
        }
    }

    private async Task RegistrarMovimientoAsync()
    {
        if (_categoriaSeleccionada is null)
        {
            ShowStatus("Selecciona una categoría.", InfoBarSeverity.Warning);
            return;
        }

        if (!decimal.TryParse(MontoBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var monto) || monto <= 0m)
        {
            ShowStatus("Ingresa un monto mayor a cero.", InfoBarSeverity.Warning);
            return;
        }

        string? pinAdmin = null;
        if (_categoriaSeleccionada.RequiereAutorizacionAdmin && !_vm.Session.EsAdministrador)
        {
            pinAdmin = await _dialogService.PromptAdminPinAsync(
                "Categoría restringida a Administrador",
                $"La categoría '{_categoriaSeleccionada.Nombre}' requiere autorización de Administrador. Ingresa el PIN:");
            if (pinAdmin is null) return;
        }

        RegistrarBtn.IsEnabled = false;
        try
        {
            var concepto = _categoriaSeleccionada.RequiereConcepto ? ConceptoBox.Text : null;
            var abrirCajon = AbrirCajonCheck.IsChecked == true;
            var res = await _vm.RegistrarAsync(_categoriaSeleccionada, monto, concepto, pinAdmin, abrirCajon);
            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var mov = res.Value!;
            if (!string.IsNullOrWhiteSpace(mov.AvisoCajon))
            {
                ShowStatus($"Movimiento #{mov.MovimientoCajaId} ({_categoriaSeleccionada.Nombre}) guardado. {mov.AvisoCajon}", InfoBarSeverity.Warning);
            }
            else if (mov.CajonAbierto)
            {
                ShowStatus($"Movimiento #{mov.MovimientoCajaId} ({_categoriaSeleccionada.Nombre}) registrado y cajón abierto.", InfoBarSeverity.Success);
            }
            else
            {
                ShowStatus($"Movimiento #{mov.MovimientoCajaId} ({_categoriaSeleccionada.Nombre}) registrado correctamente.", InfoBarSeverity.Success);
            }

            LimpiarFormularioCaptura();
            await CargarResumenEfectivoAsync();
        }
        finally
        {
            RegistrarBtn.IsEnabled = true;
        }
    }

    private void LimpiarFormularioCaptura()
    {
        MontoBox.Text = string.Empty;
        ConceptoBox.Text = string.Empty;
        _vm.LimpiarFormulario();
        MontoBox.Focus(FocusState.Programmatic);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
