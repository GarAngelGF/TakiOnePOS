using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Presentation.ViewModels.Settings;

namespace TakiOneWUI.Presentation.Views.Settings;

public sealed partial class UsersSettingsPage : Page
{
    private readonly UsersSettingsViewModel _vm;

    public UsersSettingsPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<UsersSettingsViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        var res = await _vm.ListarAsync();
        if (res.IsSuccess) UsersList.ItemsSource = res.Value;
    }

    private async void OnCrearClick(object sender, RoutedEventArgs e)
    {
        var rol = (RolBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "VENDEDOR";
        var res = await _vm.CrearAsync(rol, NombreBox.Text, PinBox.Password, CorreoBox.Text, PasswordBox.Password, ColorBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Usuario '{res.Value!.NombreMostrar}' ({res.Value.RolCodigo}) creado.", InfoBarSeverity.Success);
        RolBox.SelectedIndex = 0;
        NombreBox.Text = string.Empty;
        CorreoBox.Text = string.Empty;
        PinBox.Password = string.Empty;
        PasswordBox.Password = string.Empty;
        ColorBox.Text = "#0F2744";
        _vm.LimpiarFormulario();
        await CargarAsync();
        NombreBox.Focus(FocusState.Programmatic);
    }

    private async void OnActivarClick(object sender, RoutedEventArgs e) => await CambiarEstadoAsync(true);
    private async void OnDesactivarClick(object sender, RoutedEventArgs e) => await CambiarEstadoAsync(false);

    private async Task CambiarEstadoAsync(bool activo)
    {
        if (UsersList.SelectedItem is not UsuarioDto u) return;
        var res = await _vm.CambiarEstadoAsync(u.UsuarioId, activo);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }
        ShowStatus($"Usuario '{u.NombreMostrar}' actualizado (Activo={activo}).", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
