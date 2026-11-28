using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.CashFlow;
using TakiOneWUI.Shared.Constants;

namespace TakiOneWUI.Presentation.Views.CashFlow;

public sealed partial class CashFlowPage : Page
{
    private readonly CashFlowViewModel _vm;
    private readonly IDialogService _dialogService;

    private string _naturalezaActual = NaturalezasFlujoConstants.GastoOperativo;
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
        await CargarTodoAsync();
    }

    private void OnSessionChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(AplicarReflowNumPad);

    private void AplicarReflowNumPad()
    {
        CashFlowNumPad.Visibility = _vm.Session.DebeMostrarNumPadPos ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnSelectNaturalezaClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string nat)
        {
            _naturalezaActual = nat;
            ActualizarEstiloNaturaleza();
            await CargarCategoriasAsync();
        }
    }

    private void ActualizarEstiloNaturaleza()
    {
        var primary = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        NatGastoBtn.Style = _naturalezaActual == NaturalezasFlujoConstants.GastoOperativo ? primary : normal;
        NatRetiroBtn.Style = _naturalezaActual == NaturalezasFlujoConstants.RetiroCaja ? primary : normal;
        NatIngresoBtn.Style = _naturalezaActual == NaturalezasFlujoConstants.IngresoExtra ? primary : normal;
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await CargarTodoAsync();

    private async Task CargarTodoAsync()
    {
        ActualizarEstiloNaturaleza();
        await CargarCategoriasAsync();
        await CargarMovimientosAsync();
    }

    private async Task CargarCategoriasAsync()
    {
        var res = await _vm.ListarCategoriasAsync(_naturalezaActual);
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

            var sp = new StackPanel { Spacing = 2 };
            sp.Children.Add(new TextBlock { Text = cat.Nombre, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = badge, FontSize = 11, Opacity = 0.8 });

            var btn = new Button
            {
                Content = sp,
                Style = selected ? primary : normal,
                MinHeight = 64,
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

        // Mostrar concepto SOLO si la categoría lo requiere (1-tap real cuando RequiereConcepto == false)
        ConceptoBox.Visibility = _categoriaSeleccionada.RequiereConcepto ? Visibility.Visible : Visibility.Collapsed;
        if (!_categoriaSeleccionada.RequiereConcepto)
            ConceptoBox.Text = string.Empty;
    }

    private async Task CargarMovimientosAsync()
    {
        var res = await _vm.ListarMovimientosPendientesAsync();
        if (res.IsSuccess)
            MovimientosList.ItemsSource = res.Value;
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
            var res = await _vm.RegistrarAsync(_categoriaSeleccionada, monto, concepto, pinAdmin);
            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            ShowStatus($"Movimiento #{res.Value!.MovimientoCajaId} ({_categoriaSeleccionada.Nombre}) registrado. Nuevo saldo: {res.Value.SaldoPosterior:C2}", InfoBarSeverity.Success);
            MontoBox.Text = string.Empty;
            ConceptoBox.Text = string.Empty;
            await CargarMovimientosAsync();
        }
        finally
        {
            RegistrarBtn.IsEnabled = true;
        }
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
