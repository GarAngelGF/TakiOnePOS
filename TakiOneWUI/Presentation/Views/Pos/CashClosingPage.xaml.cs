using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.ViewModels.Pos;

namespace TakiOneWUI.Presentation.Views.Pos;

public sealed partial class CashClosingPage : Page
{
    private readonly CashClosingViewModel _vm;
    private PendienteCorteCajaDto? _pendiente;

    public CashClosingPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CashClosingViewModel>();
        _vm.Session.SessionChanged += OnSessionChanged;
        Unloaded += (_, _) => _vm.Session.SessionChanged -= OnSessionChanged;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        AplicarReflowNumPad();
        await CargarPendienteAsync();
    }

    private void OnSessionChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(AplicarReflowNumPad);

    private void AplicarReflowNumPad()
    {
        ClosingNumPad.Visibility = _vm.Session.DebeMostrarNumPadPos ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e) =>
        await CargarPendienteAsync();

    private async Task CargarPendienteAsync()
    {
        var res = await _vm.ObtenerPendienteAsync();
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo consultar el corte pendiente.", InfoBarSeverity.Error);
            return;
        }

        _pendiente = res.Value!;
        PeriodoText.Text = $"{_pendiente.NombreCaja} · Pendiente desde {_pendiente.FechaInicioPeriodoUtc.ToLocalTime():dd/MM/yyyy HH:mm}";
        EsperadoText.Text = _pendiente.EfectivoEsperado.ToString("C2");
        OperacionesText.Text = $"{_pendiente.OperacionesPendientes} operaciones pendientes";
        AperturasText.Text = $"Aperturas cajón: {_pendiente.TotalAperturasCajon} (Manuales: {_pendiente.AperturasManualesSinVenta})";

        VentasEfText.Text = _pendiente.TotalVentasEfectivo.ToString("C2");
        VentasMpText.Text = _pendiente.TotalVentasTarjetaMp.ToString("C2");
        VentasTransfText.Text = _pendiente.TotalVentasTransf.ToString("C2");
        IngresosExtraText.Text = _pendiente.TotalIngresosExtra.ToString("C2");
        GastosText.Text = $"-{_pendiente.TotalGastosOperativos:C2}";
        RetirosText.Text = $"-{_pendiente.TotalRetirosCaja:C2}";
        DevolucionesComprasText.Text = $"-{(_pendiente.TotalDevolucionesEf + _pendiente.TotalComprasCaja):C2}";

        ActualizarDiferencia();
    }

    private void OnContadoTextChanged(object sender, TextChangedEventArgs e) =>
        ActualizarDiferencia();

    private void OnNumPadKey(object? sender, string key)
    {
        if (key == "." && (EfectivoContadoBox.Text?.Contains('.') == true))
            return;
        EfectivoContadoBox.Text = (EfectivoContadoBox.Text ?? string.Empty) + key;
    }

    private void OnNumPadBackspace(object? sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(EfectivoContadoBox.Text))
            EfectivoContadoBox.Text = EfectivoContadoBox.Text[..^1];
    }

    private void OnNumPadClear(object? sender, EventArgs e) =>
        EfectivoContadoBox.Text = string.Empty;

    private async void OnNumPadEnter(object? sender, EventArgs e) =>
        await ConfirmarCorteAsync();

    private async void OnConfirmarCorteClick(object sender, RoutedEventArgs e) =>
        await ConfirmarCorteAsync();

    private void ActualizarDiferencia()
    {
        var esperado = _pendiente?.EfectivoEsperado ?? 0m;
        decimal.TryParse(EfectivoContadoBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var contado);
        var diff = _vm.CalcularDiferencia(esperado, contado);

        if (diff == 0m)
        {
            DiferenciaLabel.Text = "Cuadrado exacto";
            DiferenciaValueText.Text = "$0.00";
            DiferenciaValueText.Foreground = (Brush)Application.Current.Resources["SuccessBrush"];
        }
        else if (diff > 0m)
        {
            DiferenciaLabel.Text = "Sobrante";
            DiferenciaValueText.Text = $"+{diff:C2}";
            DiferenciaValueText.Foreground = (Brush)Application.Current.Resources["SuccessBrush"];
        }
        else
        {
            DiferenciaLabel.Text = "Faltante";
            DiferenciaValueText.Text = diff.ToString("C2");
            DiferenciaValueText.Foreground = (Brush)Application.Current.Resources["DangerBrush"];
        }
    }

    private async Task ConfirmarCorteAsync()
    {
        if (!decimal.TryParse(EfectivoContadoBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out var contado) || contado < 0m)
        {
            ShowStatus("Captura el monto de efectivo contado físicamente en cajón.", InfoBarSeverity.Warning);
            return;
        }

        ConfirmarCorteBtn.IsEnabled = false;
        try
        {
            var res = await _vm.EjecutarCorteAsync(contado, ObservacionesBox.Text);
            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var c = res.Value!;
            ShowStatus($"Corte de Caja #{c.CorteCajaId} registrado. Esperado: {c.EfectivoEsperado:C2} | Contado: {c.EfectivoContado:C2} | Diferencia: {c.DiferenciaCierre:C2}", InfoBarSeverity.Success);
            EfectivoContadoBox.Text = string.Empty;
            ObservacionesBox.Text = string.Empty;
            await CargarPendienteAsync();
        }
        finally
        {
            ConfirmarCorteBtn.IsEnabled = true;
        }
    }

    private async void OnAbrirCajonManualClick(object sender, RoutedEventArgs e)
    {
        var res = await _vm.AbrirCajonManualAsync(MotivoCajonBox.Text);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo abrir el cajón.", InfoBarSeverity.Warning);
            return;
        }

        ShowStatus($"Apertura manual registrada (#{res.Value}).", InfoBarSeverity.Success);
        MotivoCajonBox.Text = string.Empty;
        await CargarPendienteAsync();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
