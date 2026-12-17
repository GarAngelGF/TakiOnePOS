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
    private CorteCajaDto? _ultimoCorteCerrado;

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
        await CargarTodoAsync();
    }

    private void OnSessionChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(AplicarReflowNumPad);

    private void AplicarReflowNumPad()
    {
        ClosingNumPad.Visibility = _vm.Session.DebeMostrarNumPadPos ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e) =>
        await CargarTodoAsync();

    private async Task CargarTodoAsync()
    {
        await CargarCortesAutomaticosPendientesAsync();
        await CargarPendienteAsync();
    }

    private async Task CargarCortesAutomaticosPendientesAsync()
    {
        var autoRes = await _vm.ListarCortesAutomaticosPendientesAsync();
        if (autoRes.IsFailure || autoRes.Value is null || autoRes.Value.Count == 0)
        {
            AutoPendingSection.Visibility = Visibility.Collapsed;
            AutoPendingList.ItemsSource = null;
            AutoPendingCaptureGrid.Visibility = Visibility.Collapsed;
            return;
        }

        var rows = autoRes.Value.Select(c => new AutoPendingCutItem(c)).ToList();
        AutoPendingHeaderText.Text = $"Cortes automáticos pendientes de conteo ({rows.Count})";
        AutoPendingList.ItemsSource = rows;
        AutoPendingSection.Visibility = Visibility.Visible;
        AutoPendingList.SelectedIndex = 0;
    }

    private void OnAutoPendingSelected(object sender, SelectionChangedEventArgs e)
    {
        if (AutoPendingList.SelectedItem is AutoPendingCutItem item)
        {
            AutoPendingCaptureGrid.Visibility = Visibility.Visible;
            AutoContadoBox.Text = string.Empty;
            AutoObsBox.Text = string.Empty;
            AutoContadoBox.PlaceholderText = item.Corte.EfectivoEsperado.ToString("0.00", CultureInfo.InvariantCulture);
        }
        else
        {
            AutoPendingCaptureGrid.Visibility = Visibility.Collapsed;
        }
    }

    private async void OnRegistrarConteoAutoClick(object sender, RoutedEventArgs e)
    {
        if (AutoPendingList.SelectedItem is not AutoPendingCutItem item)
            return;

        if (!TryParseAmount(AutoContadoBox.Text, out var contado) || contado < 0m)
        {
            ShowStatus("Captura el monto de efectivo contado ese día (mayor o igual a cero).", InfoBarSeverity.Warning);
            return;
        }

        GuardarConteoAutoBtn.IsEnabled = false;
        try
        {
            var res = await _vm.RegistrarConteoAutomaticoAsync(item.Corte.CorteCajaId, contado, AutoObsBox.Text);
            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var c = res.Value!;
            ShowStatus(
                $"Conteo del corte automático #{c.CorteCajaId} registrado. Esperado: {c.EfectivoEsperado:C2} | Contado: {c.EfectivoContado:C2} | Diferencia: {c.DiferenciaCierre:C2}",
                InfoBarSeverity.Success);

            AutoContadoBox.Text = string.Empty;
            AutoObsBox.Text = string.Empty;
            await CargarCortesAutomaticosPendientesAsync();
        }
        finally
        {
            GuardarConteoAutoBtn.IsEnabled = true;
        }
    }

    private async Task CargarPendienteAsync()
    {
        var res = await _vm.ObtenerPendienteAsync();
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo consultar el corte pendiente.", InfoBarSeverity.Error);
            return;
        }

        _pendiente = res.Value!;
        if (_pendiente.OperacionesPendientes > 0)
            _ultimoCorteCerrado = null;

        var tot = _vm.AplicarResumenPendiente(_pendiente);
        var inicioLocal = _pendiente.FechaInicioPeriodoUtc.Kind == DateTimeKind.Local
            ? _pendiente.FechaInicioPeriodoUtc
            : DateTime.SpecifyKind(_pendiente.FechaInicioPeriodoUtc, DateTimeKind.Utc).ToLocalTime();

        PeriodoText.Text = $"{_pendiente.NombreCaja} · Pendiente desde {inicioLocal:dd/MM/yyyy HH:mm}";

        IngresosEfectivoTotalText.Text = tot.IngresosEfectivo.ToString("C2");
        IngresosEfectivoDetalleText.Text = $"Ventas: {tot.VentasEfectivo:C2} · Entradas: {tot.EntradasEfectivoCaja:C2}";

        TarjetaTransferenciaTotalText.Text = tot.TarjetaYTransferencia.ToString("C2");
        TarjetaTransferenciaDetalleText.Text = $"MP Point: {tot.VentasTarjetaMp:C2} · Transferencia: {tot.VentasTransferencia:C2}";

        RetirosSalidasTotalText.Text = tot.TotalRetirosYSalidasEfectivo > 0m
            ? $"-{tot.TotalRetirosYSalidasEfectivo:C2}"
            : "$0.00";
        RetirosSalidasDetalleText.Text =
            $"Retiros: {tot.RetirosCaja:C2} · Gastos: {tot.GastosOperativos:C2} · Dev./Compras: {tot.DevolucionesYComprasEfectivo:C2}";

        EsperadoText.Text = tot.DineroRestanteEsperado.ToString("C2");
        OperacionesYAperturasText.Text =
            $"{_pendiente.OperacionesPendientes} operaciones · Aperturas: {_pendiente.TotalAperturasCajon} (Man: {_pendiente.AperturasManualesSinVenta})";

        DesgloseVentasEfectivoText.Text = tot.VentasEfectivo.ToString("C2");
        DesgloseTarjetaMpText.Text = tot.VentasTarjetaMp.ToString("C2");
        DesgloseTransferenciasText.Text = tot.VentasTransferencia.ToString("C2");
        DesgloseIngresosCajaText.Text = tot.EntradasEfectivoCaja.ToString("C2");
        DesgloseGastosText.Text = $"-{Math.Abs(tot.GastosOperativos):C2}";
        DesgloseRetirosText.Text = $"-{Math.Abs(tot.RetirosCaja):C2}";
        DesgloseDevComprasText.Text = $"-{Math.Abs(tot.DevolucionesYComprasEfectivo):C2}";

        ActualizarDiferencia();
    }

    private async void OnImprimirCorteActualClick(object sender, RoutedEventArgs e)
    {
        ImprimirCorteActualBtn.IsEnabled = false;
        try
        {
            decimal? contado = TryParseAmount(EfectivoContadoBox.Text, out var val) && val >= 0m ? val : null;
            var res = await _vm.ImprimirCorteActualAsync(contado, ObservacionesBox.Text, _ultimoCorteCerrado);
            ShowStatus(
                res.IsSuccess
                    ? "Corte actual enviado a la impresora térmica."
                    : (res.ErrorMessage ?? "No se pudo imprimir el corte actual."),
                res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
        }
        finally
        {
            ImprimirCorteActualBtn.IsEnabled = true;
        }
    }

    private async void OnImprimirAcumuladoDiaClick(object sender, RoutedEventArgs e)
    {
        ImprimirAcumuladoDiaBtn.IsEnabled = false;
        try
        {
            var res = await _vm.ImprimirAcumuladoDiaAsync();
            ShowStatus(
                res.IsSuccess
                    ? "Resumen acumulado del día enviado a la impresora térmica."
                    : (res.ErrorMessage ?? "No se pudo imprimir el acumulado del día."),
                res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
        }
        finally
        {
            ImprimirAcumuladoDiaBtn.IsEnabled = true;
        }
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
        TryParseAmount(EfectivoContadoBox.Text, out var contado);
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
        if (!TryParseAmount(EfectivoContadoBox.Text, out var contado) || contado < 0m)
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
            _ultimoCorteCerrado = c;
            ShowStatus($"Corte de Caja #{c.CorteCajaId} registrado. Esperado: {c.EfectivoEsperado:C2} | Contado: {c.EfectivoContado:C2} | Diferencia: {c.DiferenciaCierre:C2}", InfoBarSeverity.Success);
            EfectivoContadoBox.Text = string.Empty;
            ObservacionesBox.Text = string.Empty;
            await CargarTodoAsync();
        }
        finally
        {
            ConfirmarCorteBtn.IsEnabled = true;
        }
    }

    private static bool TryParseAmount(string? raw, out decimal value)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = 0m;
            return false;
        }

        var trimmed = raw.Trim();
        return decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.InvariantCulture, out value)
            || decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.CurrentCulture, out value);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }

    private sealed class AutoPendingCutItem
    {
        public AutoPendingCutItem(CorteCajaDto corte)
        {
            Corte = corte;
            var fechaDia = DateTime.SpecifyKind(corte.FechaCierreUtc, DateTimeKind.Utc).ToLocalTime();
            TituloDia = $"Corte automático #{corte.CorteCajaId} · Día {fechaDia:dd/MM/yyyy} · {corte.NombreCaja}";
            SubtituloResumen = $"Ventas Ef: {corte.TotalVentasEfectivo:C2} | Tarjeta: {corte.TotalVentasTarjetaMp:C2} | Transf: {corte.TotalVentasTransf:C2}";
            EsperadoTexto = corte.EfectivoEsperado.ToString("C2");
        }

        public CorteCajaDto Corte { get; }
        public string TituloDia { get; }
        public string SubtituloResumen { get; }
        public string EsperadoTexto { get; }
    }
}
