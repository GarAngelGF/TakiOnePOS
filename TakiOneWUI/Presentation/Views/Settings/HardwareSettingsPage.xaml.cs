using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Presentation.ViewModels.Settings;

namespace TakiOneWUI.Presentation.Views.Settings;

public sealed partial class HardwareSettingsPage : Page
{
    private readonly HardwareSettingsViewModel _vm;
    private CajaConfigDto? _cajaActual;

    public HardwareSettingsPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<HardwareSettingsViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        StartupCheck.IsChecked = _vm.InicioAutomaticoHabilitado;
        HuellaText.Text = $"Huella hardware: {_vm.HuellaHardware}";

        var cajaRes = await _vm.ObtenerCajaLocalAsync();
        if (cajaRes.IsSuccess)
        {
            _cajaActual = cajaRes.Value!;
            NombreCajaBox.Text = _cajaActual.NombreCaja;
            ImpresoraNombreBox.Text = _cajaActual.ImpresoraNombre ?? string.Empty;
            PuertoOIpBox.Text = _cajaActual.ImpresoraPuertoOIp ?? string.Empty;
            CajonHexBox.Text = _cajaActual.ComandoAbrirCajonHex;
            AutoPrintCheck.IsChecked = _cajaActual.ImprimirTicketAutomatico;
            AnchoPapelBox.SelectedIndex = _cajaActual.AnchoPapelMm == 58 ? 0 : 1;
        }

        var lic = await _vm.ValidarLicenciaAsync();
        if (lic.IsSuccess)
            LicenciaText.Text = $"Licencia: {lic.Value!.PlanTipo} ({lic.Value.Estado}) — {lic.Value.Mensaje}";
    }

    private async void OnGuardarCajaClick(object sender, RoutedEventArgs e)
    {
        if (_cajaActual is null) return;
        var modo = (ModoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "SPOOLER";
        short ancho = AnchoPapelBox.SelectedIndex == 0 ? (short)58 : (short)80;

        var updated = _cajaActual with
        {
            NombreCaja = NombreCajaBox.Text,
            ImpresoraModo = modo,
            ImpresoraNombre = ImpresoraNombreBox.Text,
            ImpresoraPuertoOIp = PuertoOIpBox.Text,
            AnchoPapelMm = ancho,
            ComandoAbrirCajonHex = CajonHexBox.Text,
            ImprimirTicketAutomatico = AutoPrintCheck.IsChecked == true
        };

        var res = await _vm.GuardarCajaAsync(updated);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        _cajaActual = res.Value;
        ShowStatus("Configuración de caja y hardware guardada.", InfoBarSeverity.Success);
    }

    private void OnStartupToggleClick(object sender, RoutedEventArgs e)
    {
        var res = _vm.ConfigurarInicioAutomatico(StartupCheck.IsChecked == true);
        ShowStatus(res.IsSuccess ? "Configuración de inicio con Windows actualizada." : res.ErrorMessage ?? "Error.",
            res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        var res = await _vm.VerificarActualizacionesAsync();
        ShowStatus(res.IsSuccess ? $"Versión actual {res.Value!.VersionActual}: {res.Value.Notas}" : res.ErrorMessage ?? "Error",
            res.IsSuccess ? InfoBarSeverity.Informational : InfoBarSeverity.Warning);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
