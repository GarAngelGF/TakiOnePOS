using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Auth;
using TakiOneWUI.Presentation.Views.Pos;

namespace TakiOneWUI.Presentation.Views.Auth;

public sealed partial class FirstTimeSetupPage : Page
{
    private readonly FirstTimeSetupViewModel _vm;
    private readonly INavigationService _navigation;

    public FirstTimeSetupPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<FirstTimeSetupViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    private void OnToggleExtra(object sender, RoutedEventArgs e)
    {
        ExtraUserPanel.Visibility = AgregarExtraCheck.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnExtraRolChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ExtraAdminCredsPanel is null) return;
        var rol = (ExtraRolBox.SelectedItem as ComboBoxItem)?.Content?.ToString();
        ExtraAdminCredsPanel.Visibility = rol == "ADMIN" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnGoAdminLoginClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<AdminLoginPage>();

    private async void OnGuardarClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (!decimal.TryParse(MargenBox.Text, out var margen))
            margen = 30m;

        short ancho = (AnchoPapelBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() == "58" ? (short)58 : (short)80;

        UsuarioInicialExtraDto? extra = null;
        if (AgregarExtraCheck.IsChecked == true)
        {
            var rol = (ExtraRolBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "VENDEDOR";
            extra = new UsuarioInicialExtraDto(
                ExtraNombreBox.Text,
                rol,
                ExtraPinBox.Password,
                string.IsNullOrWhiteSpace(ExtraCorreoBox.Text) ? null : ExtraCorreoBox.Text,
                string.IsNullOrWhiteSpace(ExtraPasswordBox.Password) ? null : ExtraPasswordBox.Password);
        }

        var dto = new SetupInicialDto(
            NombreComercial: NombreComercialBox.Text,
            Giro: GiroBox.Text,
            AdminNombreMostrar: AdminNombreBox.Text,
            AdminCorreo: AdminCorreoBox.Text,
            AdminPassword: AdminPasswordBox.Password,
            AdminPin: AdminPinBox.Password,
            Rfc: string.IsNullOrWhiteSpace(RfcBox.Text) ? null : RfcBox.Text,
            MargenGananciaDefault: margen,
            CodigoSucursal: SucursalCodigoBox.Text,
            NombreSucursal: SucursalNombreBox.Text,
            NombreCaja: CajaNombreBox.Text,
            AnchoPapelMm: ancho,
            UsuarioExtra: extra);

        GuardarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.GuardarSetupAsync(dto);
            if (res.IsFailure)
            {
                StatusBar.Severity = InfoBarSeverity.Error;
                StatusBar.Title = res.ErrorCode ?? "Error";
                StatusBar.Message = res.ErrorMessage;
                StatusBar.IsOpen = true;
                return;
            }

            _navigation.Navigate<PosMainPage>();
            _navigation.ClearBackStack();
        }
        finally
        {
            GuardarBtn.IsEnabled = true;
        }
    }
}
