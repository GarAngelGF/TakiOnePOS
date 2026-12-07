using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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
    private ReporteCorteCajaDto? _resumenGeneralActual;
    private bool _modoResumenGeneral;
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
        var resumenRes = await _vm.GenerarResumenGeneralPeriodoAsync(desdeUtc, hastaUtc);
        _resumenGeneralActual = resumenRes.IsSuccess ? resumenRes.Value : null;

        if (cortesRes.IsSuccess)
        {
            var lista = cortesRes.Value!;
            CortesList.ItemsSource = lista.Select(c => new CorteHistorialRowItem(c)).ToList();

            var count = lista.Count;
            ResumenGeneralBtnTitulo.Text = $"Resumen General ({count} {(count == 1 ? "corte" : "cortes")})";
            ResumenGeneralBtnSub.Text = count > 0
                ? "Toca para ver la suma acumulada del periodo"
                : "Sin cortes ejecutados en este rango";
            ResumenGeneralBtnTotal.Text = _resumenGeneralActual is not null
                ? (_resumenGeneralActual.EfectivoContado ?? _resumenGeneralActual.EfectivoEsperado).ToString("C2")
                : "$0.00";
            ResumenGeneralBtn.IsEnabled = _resumenGeneralActual is not null && count > 0;

            if (count > 0 && _resumenGeneralActual is not null)
            {
                ActivarResumenGeneral();
            }
            else
            {
                _modoResumenGeneral = false;
                ActualizarEstadoBotonResumen();
                await CargarPendienteActualAsync();
            }
        }
    }

    private void ActivarResumenGeneral()
    {
        if (_resumenGeneralActual is null)
            return;

        _modoResumenGeneral = true;
        CortesList.SelectedItem = null;
        ActualizarEstadoBotonResumen();
        MostrarDetalleCorte(_resumenGeneralActual);
    }

    private void OnVerResumenGeneralClick(object sender, RoutedEventArgs e)
    {
        ActivarResumenGeneral();
    }

    private async void OnCorteSelected(object sender, SelectionChangedEventArgs e)
    {
        if (CortesList.SelectedItem is not CorteHistorialRowItem item)
            return;

        _modoResumenGeneral = false;
        ActualizarEstadoBotonResumen();

        var res = await _vm.GenerarPorCorteAsync(item.Resumen.CorteCajaId);
        if (res.IsSuccess)
            MostrarDetalleCorte(res.Value!);
    }

    private void ActualizarEstadoBotonResumen()
    {
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        ResumenGeneralBtn.Style = _modoResumenGeneral ? active : normal;
        ImprimirBtn.Content = _modoResumenGeneral ? "🖨 Imprimir Resumen" : "🖨 Imprimir Corte";
    }

    private void OnGoCapturePendingCountClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<CashClosingPage>();

    private async void OnVerPendienteClick(object sender, RoutedEventArgs e)
    {
        _modoResumenGeneral = false;
        CortesList.SelectedItem = null;
        ActualizarEstadoBotonResumen();
        await CargarPendienteActualAsync();
    }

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
        var tot = _vm.CalcularTotalesKpi(c);

        GoCapturePendingCountBtn.Visibility = c.EsCorteAutomatico && c.ConteoPendiente
            ? Visibility.Visible
            : Visibility.Collapsed;

        var inicioLocal = c.FechaInicioPeriodoUtc.Kind == DateTimeKind.Local
            ? c.FechaInicioPeriodoUtc
            : DateTime.SpecifyKind(c.FechaInicioPeriodoUtc, DateTimeKind.Utc).ToLocalTime();

        var cierreLocalTexto = c.FechaCierreUtc.HasValue
            ? (c.FechaCierreUtc.Value.Kind == DateTimeKind.Local
                ? c.FechaCierreUtc.Value
                : DateTime.SpecifyKind(c.FechaCierreUtc.Value, DateTimeKind.Utc).ToLocalTime()).ToString("dd/MM/yyyy HH:mm")
            : "En curso";

        if (c.CantidadCortesConsolidados.HasValue)
        {
            var n = c.CantidadCortesConsolidados.Value;
            DetalleTituloText.Text = $"Resumen General ({n} {(n == 1 ? "corte" : "cortes")})";
            DetalleSubtituloText.Text = $"{c.UsuarioCierreNombre} · Del {inicioLocal:dd/MM/yyyy HH:mm} al {cierreLocalTexto}";
        }
        else if (c.EsPendiente)
        {
            DetalleTituloText.Text = $"Corte Pendiente · {c.NombreCaja}";
            DetalleSubtituloText.Text = $"Desde {inicioLocal:dd/MM/yyyy HH:mm} · Periodo en curso";
        }
        else if (c.EsCorteAutomatico)
        {
            DetalleTituloText.Text = $"Corte Automático #{c.CorteCajaId} · {c.NombreCaja}" + (c.ConteoPendiente ? " (CONTEO PENDIENTE)" : " (Contado)");
            var conteoTxt = c.ConteoPendiente
                ? "Pendiente capturar conteo físico"
                : $"Contado por {c.UsuarioConteoNombre ?? "-"} el {(c.FechaConteoRealUtc.HasValue ? DateTime.SpecifyKind(c.FechaConteoRealUtc.Value, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm") : "-")}";
            DetalleSubtituloText.Text = $"Cierre: {c.UsuarioCierreNombre} · {inicioLocal:dd/MM HH:mm} - {cierreLocalTexto} · {conteoTxt}";
        }
        else
        {
            DetalleTituloText.Text = $"Corte #{c.CorteCajaId} · {c.NombreCaja}";
            DetalleSubtituloText.Text = $"Responsable: {c.UsuarioCierreNombre} · {inicioLocal:dd/MM/yyyy HH:mm} - {cierreLocalTexto}";
        }

        DetalleEsperadoText.Text = tot.DineroRestanteEsperado.ToString("C2");
        DetalleContadoText.Text = c.EfectivoContado.HasValue ? c.EfectivoContado.Value.ToString("C2") : "-";

        if (c.Diferencia.HasValue)
        {
            var dif = c.Diferencia.Value;
            DetalleDiferenciaText.Text = dif > 0m ? $"+{dif:C2}" : dif.ToString("C2");
            DetalleDiferenciaText.Foreground = dif >= 0m
                ? (Brush)Application.Current.Resources["SuccessBrush"]
                : (Brush)Application.Current.Resources["DangerBrush"];
        }
        else
        {
            DetalleDiferenciaText.Text = "-";
            DetalleDiferenciaText.Foreground = (Brush)Application.Current.Resources["TextMutedBrush"];
        }

        DetalleEfectivoText.Text = tot.IngresosEfectivo.ToString("C2");
        DetalleEfectivoSubText.Text = $"Ventas ef.: {tot.VentasEfectivo:C2} · Entradas: {tot.EntradasEfectivoCaja:C2}";

        DetalleTarjetaTransfText.Text = tot.TarjetaYTransferencia.ToString("C2");
        DetalleTarjetaTransfSubText.Text = $"MP Point: {tot.VentasTarjetaMp:C2} · Transf.: {tot.VentasTransferencia:C2}";

        DetalleRetirosText.Text = tot.RetirosCaja > 0m ? $"-{tot.RetirosCaja:C2}" : "$0.00";

        var gastosYDev = tot.GastosOperativos + tot.DevolucionesYComprasEfectivo;
        DetalleGastosDevText.Text = gastosYDev > 0m ? $"-{gastosYDev:C2}" : "$0.00";
        DetalleGastosDevSubText.Text = $"Gastos: {tot.GastosOperativos:C2} · Dev./Compras: {tot.DevolucionesYComprasEfectivo:C2}";

        DetalleAperturasText.Text = $"{c.TotalAperturasCajon} aperturas ({c.AperturasManualesSinVenta} manuales)";
        DetalleObservacionesText.Text = string.IsNullOrWhiteSpace(c.ObservacionesCierre)
            ? string.Empty
            : $"Obs: {c.ObservacionesCierre}";

        DesgloseList.ItemsSource = c.DesglosePorCategoria;
        DesgloseSection.Visibility = c.DesglosePorCategoria.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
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
        var okMsg = _corteSeleccionado.CantidadCortesConsolidados.HasValue
            ? "Resumen general acumulado impreso (cajón bloqueado)."
            : "Corte impreso (cajón bloqueado).";
        ShowStatus(res.IsSuccess ? okMsg : res.ErrorMessage ?? "Error de impresión.",
            res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
