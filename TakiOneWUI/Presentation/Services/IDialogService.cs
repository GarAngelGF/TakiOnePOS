using Microsoft.UI.Xaml;

namespace TakiOneWUI.Presentation.Services;

public interface IDialogService
{
    void SetXamlRoot(XamlRoot xamlRoot);

    Task ShowMessageAsync(string title, string message);

    Task<bool> ShowConfirmAsync(string title, string message, string confirmText = "Aceptar", string cancelText = "Cancelar");

    Task<string?> PromptAdminPinAsync(string title = "Autorización de Administrador", string prompt = "Ingresa el PIN de un Administrador (4-8 dígitos):");

    Task<string?> PromptTextAsync(string title, string prompt, string defaultValue = "");
}
