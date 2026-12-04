using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Reports;
using TakiOneWUI.Presentation.Views.Pos;

namespace TakiOneWUI.Presentation.Views.Reports;

public sealed partial class CashCutReportPage : Page
{
    private readonly CashCutReportViewModel _vm;
    private readonly INavigationService _navigation;
    private ReporteCorteCajaDto? _corteSeleccionado;
    private string _periodoActual = "MES";

    public CashCutReportPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CashCutReportViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
        DesdePicker.Date = DateTimeOffset.Now.AddMonths(-1);
        HastaPicker.Date = DateTimeOffset.Now;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await AplicarPeriodoAsync("MES");
    }

    private async void OnPeriodPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string preset)
            await AplicarPeriodoAsync(preset);
    }

    private async void OnConsultarCustomClick(object sender, RoutedEventArgs e) =>
        await CargarPeriodoAsync(
            DesdePicker.Date.DateTime.Date.ToUniversalTime(),
            HastaPicker.Date.DateTime.Date.AddDays(1).AddTicks(-1).ToUniversalTime());

    private async Task AplicarPeriodoAsync(string preset)
    {
        _periodoActual = preset;
        ActualizarEstilosPeriodo();

        CustomDatePanel.Visibility = preset == "CUSTOM" ? Visibility.Visible : Visibility.Collapsed;
        if (preset == "CUSTOM")
            return;

        var hoy = DateTime.Now.Date;
        var (desdeLocal, hastaLocal) = preset switch
        {
            "HOY" => (hoy, hoy.AddDays(1).AddTicks(-1)),
            "AYER" => (hoy.AddDays(-1), hoy.AddTicks(-1)),
            "SEMANA" => (hoy.AddDays(-6), hoy.AddDays(1).AddTicks(-1)),
            "3MESES" => (hoy.AddMonths(-3), hoy.AddDays(1).AddTicks(-1)),
            _ => (hoy.AddMonths(-1), hoy.AddDays(1).AddTicks(-1))
        };

        DesdePicker.Date = new DateTimeOffset(desdeLocal);
        HastaPicker.Date = new DateTimeOffset(hastaLocal);
        await CargarPeriodoAsync(desdeLocal.ToUniversalTime(), hastaLocal.ToUniversalTime());
    }

    private void ActualizarEstilosPeriodo()
    {
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchPeriodButtonStyle"];
        PeriodHoyBtn.Style = _periodoActual == "HOY" ? active : normal;
        PeriodAyerBtn.Style = _periodoActual == "AYER" ? active : normal;
        PeriodSemanaBtn.Style = _periodoActual == "SEMANA" ? active : normal;
        PeriodMesBtn.Style = _periodoActual == "MES" ? active : normal;
        Period3MesesBtn.Style = _periodoActual == "3MESES" ? active : normal;
        PeriodCustomBtn.Style = _periodoActual == "CUSTOM" ? active : normal;
    }

    private async Task CargarPeriodoAsync(DateTime desdeUtc, DateTime hastaUtc)
    {
        PeriodoResumenText.Text = $"Periodo: {desdeUtc.ToLocalTime():dd/MM/yyyy} — {hastaUtc.ToLocalTime():dd/MM/yyyy}";

        var cortesRes = await _vm.ListarCortesAsync(desdeUtc, hastaUtc);
        if (cortesRes.IsSuccess)
        {
            CortesList.ItemsSource = cortesRes.Value!.Select(c => new CorteHistorialRowItem(c)).ToList();
            if (cortesRes.Value!.Count > 0)
            {
                CortesList.SelectedIndex = 0;
            }
            else
            {
                await CargarPendienteActualAsync();
            }
        }
    }

    private async void OnCorteSelected(object sender, SelectionChangedEventArgs e)
    {
        if (CortesList.SelectedItem is not CorteHistorialRowItem item)
            return;

        var res = await _vm.GenerarPorCorteAsync(item.Resumen.CorteCajaId);
        if (res.IsSuccess)
            MostrarDetalleCorte(res.Value!);
    }

    private void OnGoCapturePendingCountClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<CashClosingPage>();

    private async void OnVerPendienteClick(object sender, RoutedEventArgs e) =>
        await CargarPendienteActualAsync();

    private async Task CargarPendienteActualAsync()
    {
        var res = await _vm.GenerarPendienteActualAsync();
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo consultar el corte pendiente.", InfoBarSeverity.Warning);
            return;
        }

        MostrarDetalleCorte(res.Value!);
    }

    private void MostrarDetalleCorte(ReporteCorteCajaDto c)
    {
        _corteSeleccionado = c;
        GoCapturePendingCountBtn.Visibility = c.EsCorteAutomatico && c.ConteoPendiente
            ? Visibility.Visible
            : Visibility.Collapsed;

        var tipoEtiqueta = c.EsPendiente
            ? $"Corte Pendiente · {c.NombreCaja}"
            : c.EsCorteAutomatico
                ? $"Corte Automático #{c.CorteCajaId} · {c.NombreCaja}" + (c.ConteoPendiente ? " (CONTEO PENDIENTE)" : " (Contado)")
                : $"Corte #{c.CorteCajaId} · {c.NombreCaja}";
        DetalleTituloText.Text = tipoEtiqueta;

        var estadoConteoLinea = c.EsCorteAutomatico
            ? (c.ConteoPendiente
                ? "\nEstado conteo: PENDIENTE DE CAPTURAR EFECTIVO CONTADO"
                : $"\nConteo capturado por: {c.UsuarioConteoNombre ?? "-"} el {(c.FechaConteoRealUtc.HasValue ? DateTime.SpecifyKind(c.FechaConteoRealUtc.Value, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm") : "-")}")
            : string.Empty;

        DetalleResumenText.Text =
            $"Responsable: {c.UsuarioCierreNombre} | Periodo: {c.FechaInicioPeriodoUtc.ToLocalTime():dd/MM HH:mm} - {(c.FechaCierreUtc?.ToLocalTime().ToString("dd/MM HH:mm") ?? "En curso")}\n" +
            $"Ventas Efec: {c.TotalVentasEfectivo:C2} | Tarjeta MP: {c.TotalVentasTarjetaMp:C2} | Transferencia: {c.TotalVentasTransf:C2}\n" +
            $"Ingresos Extra: +{c.TotalIngresosExtra:C2} | Gastos Operat: -{c.TotalGastosOperativos:C2} | Retiros: -{c.TotalRetirosSangrias:C2} | Devoluciones: -{c.TotalDevolucionesEfectivo:C2} | Compras Caja: -{c.TotalComprasCaja:C2}\n" +
            $"Esperado: {c.EfectivoEsperado:C2} | Contado: {c.EfectivoContado?.ToString("C2") ?? "-"} | Diferencia: {c.Diferencia?.ToString("C2") ?? "-"}\n" +
            $"Aperturas Cajón: {c.TotalAperturasCajon} (Manuales sin venta: {c.AperturasManualesSinVenta}){estadoConteoLinea}";

        DesgloseList.ItemsSource = c.DesglosePorCategoria;
    }

    private sealed class CorteHistorialRowItem
    {
        public CorteHistorialRowItem(ResumenCorteHistorialDto resumen)
        {
            Resumen = resumen;
            var fechaLocal = DateTime.SpecifyKind(resumen.FechaCierreUtc, DateTimeKind.Utc).ToLocalTime();
            var badge = resumen.EsCorteAutomatico
                ? (resumen.ConteoPendiente ? " · [AUTO · PENDIENTE CONTEO]" : " · [AUTO · CONTADO]")
                : string.Empty;

            TituloCaja = $"{resumen.NombreCaja} ({fechaLocal:dd/MM/yyyy}){badge}";
            SubtituloEstado = resumen.EsCorteAutomatico && !resumen.ConteoPendiente && !string.IsNullOrWhiteSpace(resumen.UsuarioConteoNombre)
                ? $"Cierre: {resumen.UsuarioCierreNombre} · Contado por: {resumen.UsuarioConteoNombre}"
                : resumen.UsuarioCierreNombre;
            ContadoTexto = resumen.ConteoPendiente ? "Pendiente" : resumen.EfectivoContado.ToString("C2");
            DiferenciaTexto = resumen.ConteoPendiente
                ? $"Esp: {resumen.EfectivoEsperado:C2}"
                : $"Dif: {resumen.DiferenciaCierre:C2}";
        }

        public ResumenCorteHistorialDto Resumen { get; }
        public string TituloCaja { get; }
        public string SubtituloEstado { get; }
        public string ContadoTexto { get; }
        public string DiferenciaTexto { get; }
    }

    private async void OnImprimirClick(object sender, RoutedEventArgs e)
    {
        if (_corteSeleccionado is null)
        {
            ShowStatus("Selecciona un corte o consulta el corte pendiente primero.", InfoBarSeverity.Warning);
            return;
        }

        var res = await _vm.ImprimirSinCajonAsync(_corteSeleccionado);
        ShowStatus(res.IsSuccess ? "Corte impreso (cajón bloqueado)." : res.ErrorMessage ?? "Error de impresión.",
            res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
