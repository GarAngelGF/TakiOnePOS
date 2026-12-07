using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Suppliers;

namespace TakiOneWUI.Presentation.Views.Suppliers;

public sealed partial class SuppliersPage : Page
{
    private readonly SuppliersViewModel _vm;
    private readonly INavigationService _navigation;

    public SuppliersPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<SuppliersViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    private void OnGoHistoryClick(object sender, RoutedEventArgs e) =>
        _navigation.NavigateByRoute("SuppliersHistory");

    private void OnLimpiarClick(object sender, RoutedEventArgs e)
    {
        LimpiarCampos();
        StatusBar.IsOpen = false;
    }

    private async void OnGuardarClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        GuardarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.GuardarAsync(
                NombreBox.Text,
                ContactoBox.Text,
                TelefonoBox.Text,
                CorreoBox.Text,
                NotasBox.Text,
                RfcBox.Text);

            if (res.IsFailure)
            {
                StatusBar.Severity = InfoBarSeverity.Error;
                StatusBar.Message = $"{res.ErrorCode}: {res.ErrorMessage}";
                StatusBar.IsOpen = true;
                return;
            }

            StatusBar.Severity = InfoBarSeverity.Success;
            StatusBar.Message = $"Proveedor '{res.Value!.NombreComercial}' registrado correctamente.";
            StatusBar.IsOpen = true;
            LimpiarCampos();
        }
        finally
        {
            GuardarBtn.IsEnabled = true;
        }
    }

    private void LimpiarCampos()
    {
        NombreBox.Text = string.Empty;
        ContactoBox.Text = string.Empty;
        TelefonoBox.Text = string.Empty;
        CorreoBox.Text = string.Empty;
        RfcBox.Text = string.Empty;
        NotasBox.Text = string.Empty;
        _vm.LimpiarFormulario();
        NombreBox.Focus(FocusState.Programmatic);
    }
}
