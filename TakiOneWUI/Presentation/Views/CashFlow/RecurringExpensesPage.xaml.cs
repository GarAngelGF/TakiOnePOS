using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.ViewModels.CashFlow;

namespace TakiOneWUI.Presentation.Views.CashFlow;

public sealed partial class RecurringExpensesPage : Page
{
    private readonly RecurringExpensesViewModel _vm;

    public RecurringExpensesPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<RecurringExpensesViewModel>();
        ProximoPagoPicker.Date = DateTimeOffset.Now.AddDays(2);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        var cats = await _vm.ListarCategoriasGastoAsync();
        if (cats.IsSuccess)
        {
            CategoriaBox.ItemsSource = cats.Value;
            if (cats.Value!.Count > 0) CategoriaBox.SelectedIndex = 0;
        }

        var alertas = await _vm.ListarAlertasAsync();
        if (alertas.IsSuccess) AlertasList.ItemsSource = alertas.Value;

        var lista = await _vm.ListarAsync();
        if (lista.IsSuccess) GastosList.ItemsSource = lista.Value;
    }

    private async void OnGuardarClick(object sender, RoutedEventArgs e)
    {
        if (CategoriaBox.SelectedItem is not CategoriaMovimientoDto cat) return;
        if (!decimal.TryParse(MontoBox.Text, out var monto) || monto <= 0m) return;

        var freq = (FrecuenciaBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "MENSUAL";
        var prox = DateOnly.FromDateTime(ProximoPagoPicker.Date.DateTime);
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var inicio = prox < hoy ? prox : hoy;

        var res = await _vm.CrearAsync(cat.CategoriaMovimientoId, ConceptoBox.Text, monto, freq, inicio, prox);
        if (res.IsFailure)
        {
            StatusBar.Severity = InfoBarSeverity.Error;
            StatusBar.Message = $"{res.ErrorCode}: {res.ErrorMessage}";
            StatusBar.IsOpen = true;
            return;
        }

        StatusBar.Severity = InfoBarSeverity.Success;
        StatusBar.Message = $"Gasto recurrente '{res.Value!.ConceptoBase}' guardado.";
        StatusBar.IsOpen = true;
        ConceptoBox.Text = string.Empty;
        await CargarAsync();
    }
}
