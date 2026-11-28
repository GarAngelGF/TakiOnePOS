using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.ViewModels.Pos;

namespace TakiOneWUI.Presentation.Views.Pos;

public sealed partial class CashSessionPage : Page
{
    private readonly CashSessionViewModel _vm;
    private SesionCajaDto? _sesionActual;

    public CashSessionPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CashSessionViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarEstadoAsync();
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e) =>
        await CargarEstadoAsync();

    private async Task CargarEstadoAsync()
    {
        var res = await _vm.ObtenerActivaAsync();
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error consultando sesión.", InfoBarSeverity.Error);
            return;
        }

        _sesionActual = res.Value;
        if (_sesionActual is null)
        {
            SessionInfoText.Text = "Estado actual: CAJA CERRADA (sin turno activo).";
            OpenPanel.Visibility = Visibility.Visible;
            ClosePanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            SessionInfoText.Text =
                $"Turno #{_sesionActual.SesionCajaId} ({_sesionActual.NombreCaja}) — ABIERTA desde {_sesionActual.FechaAperturaUtc.ToLocalTime():dd/MM/yyyy HH:mm}\n" +
                $"Fondo inicial: {_sesionActual.FondoInicial:C2} | Saldo actual calculado: {_sesionActual.SaldoActualCalculado:C2}\n" +
                $"Aperturas de cajón: {_sesionActual.TotalAperturasCajon} (Manuales sin venta: {_sesionActual.AperturasManualesSinVenta})";
            OpenPanel.Visibility = Visibility.Collapsed;
            ClosePanel.Visibility = Visibility.Visible;
        }
    }

    private async void OnAbrirTurnoClick(object sender, RoutedEventArgs e)
    {
        if (!decimal.TryParse(FondoInicialBox.Text, out var fondo) || fondo < 0m)
        {
            ShowStatus("Ingresa un fondo inicial válido.", InfoBarSeverity.Warning);
            return;
        }

        var res = await _vm.AbrirAsync(fondo);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Turno #{res.Value!.SesionCajaId} abierto con fondo de {fondo:C2}.", InfoBarSeverity.Success);
        await CargarEstadoAsync();
    }

    private async void OnCerrarTurnoClick(object sender, RoutedEventArgs e)
    {
        if (_sesionActual is null) return;
        if (!decimal.TryParse(EfectivoContadoBox.Text, out var contado) || contado < 0m)
        {
            ShowStatus("Ingresa el efectivo contado.", InfoBarSeverity.Warning);
            return;
        }

        var res = await _vm.CerrarAsync(_sesionActual.SesionCajaId, contado, ObservacionesCierreBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        var cierre = res.Value!;
        ShowStatus($"Turno #{cierre.SesionCajaId} cerrado. Esperado: {cierre.EfectivoEsperadoCierre:C2} | Contado: {cierre.EfectivoContadoCierre:C2} | Diferencia: {cierre.DiferenciaCierre:C2}", InfoBarSeverity.Success);
        EfectivoContadoBox.Text = string.Empty;
        ObservacionesCierreBox.Text = string.Empty;
        await CargarEstadoAsync();
    }

    private async void OnAbrirCajonClick(object sender, RoutedEventArgs e)
    {
        if (_sesionActual is null) return;
        var res = await _vm.AbrirCajonManualAsync(_sesionActual.SesionCajaId, MotivoCajonBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Apertura manual #{res.Value} registrada en bitácora.", InfoBarSeverity.Success);
        MotivoCajonBox.Text = string.Empty;
        await CargarEstadoAsync();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
