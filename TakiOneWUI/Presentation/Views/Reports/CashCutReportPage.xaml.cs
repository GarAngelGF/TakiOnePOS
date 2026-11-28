using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Presentation.ViewModels.Reports;

namespace TakiOneWUI.Presentation.Views.Reports;

public sealed partial class CashCutReportPage : Page
{
    private readonly CashCutReportViewModel _vm;
    private ReporteCorteCajaDto? _corteSeleccionado;
    private string _periodoActual = "MES";
    private string _tabActual = "CORTES";

    public CashCutReportPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CashCutReportViewModel>();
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
            CortesList.ItemsSource = cortesRes.Value;
            if (cortesRes.Value!.Count > 0)
            {
                CortesList.SelectedIndex = 0;
            }
            else
            {
                await CargarPendienteActualAsync();
            }
        }

        var flujoRes = await _vm.GenerarFlujoEfectivoAsync(desdeUtc, hastaUtc);
        if (flujoRes.IsSuccess)
        {
            var f = flujoRes.Value!;
            KpiGastosOp.Text = f.TotalGastosOperativos.ToString("C2");
            KpiRetiros.Text = f.TotalRetirosSangrias.ToString("C2");
            KpiIngresosExtra.Text = f.TotalIngresosExtra.ToString("C2");
            FlujoMovsList.ItemsSource = f.Movimientos;
        }
    }

    private async void OnCorteSelected(object sender, SelectionChangedEventArgs e)
    {
        if (CortesList.SelectedItem is not ResumenCorteHistorialDto item)
            return;

        var res = await _vm.GenerarPorCorteAsync(item.CorteCajaId);
        if (res.IsSuccess)
            MostrarDetalleCorte(res.Value!);
    }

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
        DetalleTituloText.Text = c.EsPendiente
            ? $"Corte Pendiente · {c.NombreCaja}"
            : $"Corte #{c.CorteCajaId} · {c.NombreCaja}";

        DetalleResumenText.Text =
            $"Responsable: {c.UsuarioCierreNombre} | Periodo: {c.FechaInicioPeriodoUtc.ToLocalTime():dd/MM HH:mm} - {(c.FechaCierreUtc?.ToLocalTime().ToString("dd/MM HH:mm") ?? "En curso")}\n" +
            $"Ventas Efec: {c.TotalVentasEfectivo:C2} | Tarjeta MP: {c.TotalVentasTarjetaMp:C2} | Transferencia: {c.TotalVentasTransf:C2}\n" +
            $"Ingresos Extra: +{c.TotalIngresosExtra:C2} | Gastos Operat: -{c.TotalGastosOperativos:C2} | Retiros: -{c.TotalRetirosSangrias:C2} | Devoluciones: -{c.TotalDevolucionesEfectivo:C2} | Compras Caja: -{c.TotalComprasCaja:C2}\n" +
            $"Esperado: {c.EfectivoEsperado:C2} | Contado: {c.EfectivoContado?.ToString("C2") ?? "-"} | Diferencia: {c.Diferencia?.ToString("C2") ?? "-"}\n" +
            $"Aperturas Cajón: {c.TotalAperturasCajon} (Manuales sin venta: {c.AperturasManualesSinVenta})";

        DesgloseList.ItemsSource = c.DesglosePorCategoria;
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tab)
            return;

        _tabActual = tab;
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        TabCortesBtn.Style = _tabActual == "CORTES" ? active : normal;
        TabFlujoBtn.Style = _tabActual == "FLUJO" ? active : normal;

        CortesSection.Visibility = _tabActual == "CORTES" ? Visibility.Visible : Visibility.Collapsed;
        FlujoSection.Visibility = _tabActual == "FLUJO" ? Visibility.Visible : Visibility.Collapsed;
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
