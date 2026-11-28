using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TakiOneWUI.Presentation.Services;

public sealed class DialogService : IDialogService
{
    private XamlRoot? _xamlRoot;

    public void SetXamlRoot(XamlRoot xamlRoot)
    {
        _xamlRoot = xamlRoot;
    }

    public async Task ShowMessageAsync(string title, string message)
    {
        if (_xamlRoot is null)
            return;

        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = "Cerrar",
            XamlRoot = _xamlRoot
        };

        await dialog.ShowAsync();
    }

    public async Task<bool> ShowConfirmAsync(string title, string message, string confirmText = "Aceptar", string cancelText = "Cancelar")
    {
        if (_xamlRoot is null)
            return false;

        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            PrimaryButtonText = confirmText,
            CloseButtonText = cancelText,
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = _xamlRoot
        };

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary;
    }

    public async Task<string?> PromptAdminPinAsync(
        string title = "Autorización de Administrador",
        string prompt = "Ingresa el PIN de un Administrador (4-8 dígitos):")
    {
        if (_xamlRoot is null)
            return null;

        var pinBox = new PasswordBox { PlaceholderText = "PIN (4-8 dígitos)", MaxLength = 8 };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(pinBox);

        var dialog = new ContentDialog
        {
            Title = title,
            Content = panel,
            PrimaryButtonText = "Autorizar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = _xamlRoot
        };

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary ? pinBox.Password : null;
    }

    public async Task<string?> PromptTextAsync(string title, string prompt, string defaultValue = "")
    {
        if (_xamlRoot is null)
            return null;

        var inputBox = new TextBox { Text = defaultValue, MinHeight = 48 };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(inputBox);

        var dialog = new ContentDialog
        {
            Title = title,
            Content = panel,
            PrimaryButtonText = "Aceptar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = _xamlRoot
        };

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary ? inputBox.Text : null;
    }
}
