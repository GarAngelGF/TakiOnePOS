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

    public CashFlowPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CashFlowViewModel>();
        _dialogService = App.GetRequiredService<IDialogService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarTodoAsync();
    }

    private async void OnNaturalezaChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CategoriaBox is not null)
            await CargarCategoriasAsync();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await CargarTodoAsync();

    private async Task CargarTodoAsync()
    {
        await CargarCategoriasAsync();
        await CargarMovimientosAsync();
    }

    private async Task CargarCategoriasAsync()
    {
        var nat = (NaturalezaBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "GASTO_OPERATIVO";
        var res = await _vm.ListarCategoriasAsync(nat);
        if (res.IsSuccess)
        {
            CategoriaBox.ItemsSource = res.Value;
            if (res.Value!.Count > 0)
                CategoriaBox.SelectedIndex = 0;
        }
    }

    private async Task CargarMovimientosAsync()
    {
        var res = await _vm.ListarMovimientosSesionAsync();
        if (res.IsSuccess)
            MovimientosList.ItemsSource = res.Value;
    }

    private async void OnRegistrarClick(object sender, RoutedEventArgs e)
    {
        if (CategoriaBox.SelectedItem is not CategoriaMovimientoDto cat)
        {
            ShowStatus("Selecciona una categoría.", InfoBarSeverity.Warning);
            return;
        }

        if (!decimal.TryParse(MontoBox.Text, out var monto) || monto <= 0m)
        {
            ShowStatus("Ingresa un monto mayor a cero.", InfoBarSeverity.Warning);
            return;
        }

        string? pinAdmin = null;
        if (cat.RequiereAutorizacionAdmin && !_vm.Session.EsAdministrador)
        {
            pinAdmin = await _dialogService.PromptAdminPinAsync(
                "Categoría restringida a Administrador",
                $"La categoría '{cat.Nombre}' requiere autorización de Administrador. Ingresa el PIN:");
            if (pinAdmin is null) return;
        }

        var res = await _vm.RegistrarAsync(cat, monto, ConceptoBox.Text, pinAdmin);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Movimiento #{res.Value!.MovimientoCajaId} registrado. Nuevo saldo en caja: {res.Value.SaldoPosterior:C2}", InfoBarSeverity.Success);
        MontoBox.Text = string.Empty;
        ConceptoBox.Text = string.Empty;
        await CargarMovimientosAsync();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
