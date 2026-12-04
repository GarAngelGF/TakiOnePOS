using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Presentation.ViewModels.Pos;

namespace TakiOneWUI.Presentation.Views.Pos;

public sealed partial class ManualDrawerOpenPage : Page
{
    private readonly ManualDrawerOpenViewModel _vm;

    public ManualDrawerOpenPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<ManualDrawerOpenViewModel>();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        AplicarEstadoPolitica();
    }

    private void AplicarEstadoPolitica()
    {
        StationCaptionText.Text = $"Estación: {_vm.Session.NombreCaja ?? "Caja"} · Usuario: {_vm.Session.NombreUsuario ?? "Usuario"}";
        var permitida = _vm.PermitirAperturaManual;
        DisabledPolicyBar.IsOpen = !permitida;
        ActionPanel.IsHitTestVisible = permitida;
        ActionPanel.Opacity = permitida ? 1.0 : 0.45;
        OpenDrawerBtn.IsEnabled = permitida;
        ReasonBox.IsEnabled = permitida;
    }

    private void OnQuickReasonClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string reason)
        {
            ReasonBox.Text = reason;
            StatusBar.IsOpen = false;
        }
    }

    private async void OnOpenDrawerClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        var motivo = ReasonBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(motivo) || motivo.Length < 3)
        {
            StatusBar.Severity = InfoBarSeverity.Warning;
            StatusBar.Message = "Captura un motivo de al menos 3 caracteres antes de abrir el cajón.";
            StatusBar.IsOpen = true;
            return;
        }

        OpenDrawerBtn.IsEnabled = false;
        try
        {
            var res = await _vm.AbrirCajonManualAsync(motivo);
            if (res.IsFailure)
            {
                StatusBar.Severity = InfoBarSeverity.Error;
                StatusBar.Message = res.ErrorMessage;
                StatusBar.IsOpen = true;
                return;
            }

            ReasonBox.Text = string.Empty;
            StatusBar.Severity = InfoBarSeverity.Success;
            StatusBar.Message = $"Cajón abierto y registrado en auditoría (#{res.Value}).";
            StatusBar.IsOpen = true;
        }
        finally
        {
            OpenDrawerBtn.IsEnabled = _vm.PermitirAperturaManual;
        }
    }
}
