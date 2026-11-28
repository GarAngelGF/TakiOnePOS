using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Presentation.ViewModels.Suppliers;

namespace TakiOneWUI.Presentation.Views.Suppliers;

public sealed partial class SuppliersPage : Page
{
    private readonly SuppliersViewModel _vm;

    public SuppliersPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<SuppliersViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        var res = await _vm.ListarAsync();
        if (res.IsSuccess) SuppliersList.ItemsSource = res.Value;
    }

    private async void OnGuardarClick(object sender, RoutedEventArgs e)
    {
        var res = await _vm.GuardarAsync(NombreBox.Text, ContactoBox.Text, TelefonoBox.Text, CorreoBox.Text, NotasBox.Text);
        if (res.IsFailure)
        {
            StatusBar.Severity = InfoBarSeverity.Error;
            StatusBar.Message = $"{res.ErrorCode}: {res.ErrorMessage}";
            StatusBar.IsOpen = true;
            return;
        }

        StatusBar.Severity = InfoBarSeverity.Success;
        StatusBar.Message = $"Proveedor '{res.Value!.NombreComercial}' guardado.";
        StatusBar.IsOpen = true;
        NombreBox.Text = ContactoBox.Text = TelefonoBox.Text = CorreoBox.Text = NotasBox.Text = string.Empty;
        await CargarAsync();
    }

    private async void OnDesactivarClick(object sender, RoutedEventArgs e)
    {
        if (SuppliersList.SelectedItem is not ProveedorDto p) return;
        var res = await _vm.DesactivarAsync(p.ProveedorId);
        if (res.IsSuccess)
        {
            StatusBar.Severity = InfoBarSeverity.Success;
            StatusBar.Message = $"Proveedor '{p.NombreComercial}' desactivado.";
            StatusBar.IsOpen = true;
            await CargarAsync();
        }
    }
}
