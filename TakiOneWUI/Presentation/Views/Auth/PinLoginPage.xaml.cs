using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Auth;
using TakiOneWUI.Presentation.Views.Pos;
using Windows.System;

namespace TakiOneWUI.Presentation.Views.Auth;

public sealed partial class PinLoginPage : Page
{
    private readonly PinLoginViewModel _vm;
    private readonly INavigationService _navigation;
    private UsuarioTarjetaDto? _tarjeta;
    private bool _autenticando;

    public PinLoginPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PinLoginViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _tarjeta = e.Parameter as UsuarioTarjetaDto;
        SelectedUserText.Text = _tarjeta is not null
            ? $"{_tarjeta.NombreMostrar} · {_tarjeta.RolCodigo}"
            : "Ningún usuario seleccionado";
        PinBox.Password = string.Empty;
        PinBox.Focus(FocusState.Programmatic);
    }

    private void OnPadDigitPressed(object? sender, string digit)
    {
        if (PinBox.Password.Length < 8)
            PinBox.Password += digit;
    }

    private void OnPadBackspace(object? sender, EventArgs e)
    {
        if (PinBox.Password.Length > 0)
            PinBox.Password = PinBox.Password[..^1];
    }

    private void OnPadClear(object? sender, EventArgs e) =>
        PinBox.Password = string.Empty;

    private async void OnPadEnter(object? sender, EventArgs e) =>
        await AutenticarAsync();

    private void OnVolverClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<UserSelectorPage>();

    private async void OnPinKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
            await AutenticarAsync();
    }

    private async Task AutenticarAsync()
    {
        if (_autenticando)
            return;

        StatusBar.IsOpen = false;
        if (_tarjeta is null)
        {
            _navigation.Navigate<UserSelectorPage>();
            return;
        }

        _autenticando = true;
        PinNumPad.IsEnabled = false;
        try
        {
            var res = await _vm.LoginConPinAsync(_tarjeta.UsuarioId, PinBox.Password);
            if (res.IsFailure)
            {
                StatusBar.Severity = InfoBarSeverity.Error;
                StatusBar.Title = res.ErrorCode ?? "Error";
                StatusBar.Message = res.ErrorMessage;
                StatusBar.IsOpen = true;
                PinBox.Password = string.Empty;
                return;
            }

            // Flujo directo al Punto de Venta (sin modal intermedio de apertura de sesión)
            _navigation.Navigate<PosMainPage>();
            _navigation.ClearBackStack();
        }
        finally
        {
            PinNumPad.IsEnabled = true;
            _autenticando = false;
        }
    }
}
