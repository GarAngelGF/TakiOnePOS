using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Auth;
using TakiOneWUI.Presentation.Views.Pos;
using Windows.System;

namespace TakiOneWUI.Presentation.Views.Auth;

public sealed partial class AdminLoginPage : Page
{
    private readonly AdminLoginViewModel _vm;
    private readonly INavigationService _navigation;

    public AdminLoginPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<AdminLoginViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    private void OnGoPinSelectorClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<UserSelectorPage>();

    private void OnGoSetupClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<FirstTimeSetupPage>();

    private async void OnPasswordKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
            await LoginAsync();
    }

    private async void OnLoginClick(object sender, RoutedEventArgs e) =>
        await LoginAsync();

    private async Task LoginAsync()
    {
        StatusBar.IsOpen = false;
        LoginBtn.IsEnabled = false;
        try
        {
            var res = await _vm.LoginCorreoAsync(CorreoBox.Text, PasswordBox.Password);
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
            LoginBtn.IsEnabled = true;
        }
    }
}
