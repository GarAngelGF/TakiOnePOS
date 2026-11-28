using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Auth;

namespace TakiOneWUI.Presentation.Views.Auth;

public sealed partial class UserSelectorPage : Page
{
    private readonly UserSelectorViewModel _vm;
    private readonly INavigationService _navigation;

    public UserSelectorPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<UserSelectorViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarUsuariosAsync();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) =>
        await CargarUsuariosAsync();

    private void OnGoAdminLoginClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<AdminLoginPage>();

    private void OnUserCardClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is UsuarioTarjetaDto tarjeta)
            _navigation.Navigate<PinLoginPage>(tarjeta);
    }

    private async Task CargarUsuariosAsync()
    {
        StatusBar.IsOpen = false;
        var res = await _vm.CargarTarjetasAsync();
        if (res.IsFailure)
        {
            StatusBar.Severity = InfoBarSeverity.Warning;
            StatusBar.Message = res.ErrorMessage;
            StatusBar.IsOpen = true;
            return;
        }

        UsersList.ItemsSource = res.Value;
    }
}
