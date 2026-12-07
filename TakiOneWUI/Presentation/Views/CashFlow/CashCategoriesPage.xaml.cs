using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.ViewModels.CashFlow;

namespace TakiOneWUI.Presentation.Views.CashFlow;

public sealed partial class CashCategoriesPage : Page
{
    private readonly CashCategoriesViewModel _vm;

    public CashCategoriesPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CashCategoriesViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        var res = await _vm.ListarTodasAsync();
        if (res.IsSuccess)
            CategoriesList.ItemsSource = FlujoEfectivoService.FiltrarCategoriasSoloEfectivoFisico(res.Value!);
    }

    private async void OnCrearClick(object sender, RoutedEventArgs e)
    {
        var item = NaturalezaBox.SelectedItem as ComboBoxItem;
        var nat = item?.Tag?.ToString() ?? item?.Content?.ToString() ?? "GASTO_OPERATIVO";
        var res = await _vm.GuardarAsync(
            null,
            nat,
            NombreBox.Text,
            DescBox.Text,
            SoloAdminCheck.IsChecked == true,
            RequiereConceptoCheck.IsChecked == true,
            true);

        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Categoría '{res.Value!.Nombre}' guardada.", InfoBarSeverity.Success);
        NaturalezaBox.SelectedIndex = 0;
        NombreBox.Text = string.Empty;
        DescBox.Text = string.Empty;
        SoloAdminCheck.IsChecked = false;
        RequiereConceptoCheck.IsChecked = false;
        _vm.LimpiarFormulario();
        await CargarAsync();
        NombreBox.Focus(FocusState.Programmatic);
    }

    private async void OnDesactivarClick(object sender, RoutedEventArgs e)
    {
        if (CategoriesList.SelectedItem is not CategoriaMovimientoDto cat) return;
        var res = await _vm.DesactivarAsync(cat.CategoriaMovimientoId);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Categoría '{cat.Nombre}' desactivada (baja lógica).", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
