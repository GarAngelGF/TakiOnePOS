using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Presentation.ViewModels.Reports;

namespace TakiOneWUI.Presentation.Views.Reports;

public sealed partial class CashFlowHistoryPage : Page
{
    private readonly CashFlowReportViewModel _vm;
    private ReporteGastosDto? _ultimoReporte;

    private string _periodoActual = "HOY";
    private string _naturalezaFiltro = "TODOS";
    private string _estadoCorteFiltro = "TODOS";
    private DateTime _desdeUtcActual;
    private DateTime _hastaUtcActual;

    public CashFlowHistoryPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CashFlowReportViewModel>();
        DesdePicker.Date = DateTimeOffset.Now.Date;
        HastaPicker.Date = DateTimeOffset.Now.Date;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await AplicarPeriodoAsync("HOY");
    }

    private async void OnPeriodPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string preset)
            await AplicarPeriodoAsync(preset);
    }

    private async void OnConsultarCustomClick(object sender, RoutedEventArgs e)
    {
        _desdeUtcActual = DesdePicker.Date.DateTime.Date.ToUniversalTime();
        _hastaUtcActual = HastaPicker.Date.DateTime.Date.AddDays(1).AddTicks(-1).ToUniversalTime();
        await CargarDatosAsync();
    }

    private async void OnNaturalezaFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string nat)
            return;

        _naturalezaFiltro = nat;
        ActualizarEstilosNaturaleza();
        await CargarDatosAsync();
    }

    private async void OnCorteFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string estado)
            return;

        _estadoCorteFiltro = estado;
        ActualizarEstilosCorte();
        await CargarDatosAsync();
    }

    private async void OnIncluirAutoChanged(object sender, RoutedEventArgs e)
    {
        if (_desdeUtcActual != default)
            await CargarDatosAsync();
    }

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
            "AYER" => (hoy.AddDays(-1), hoy.AddTicks(-1)),
            "SEMANA" => (hoy.AddDays(-6), hoy.AddDays(1).AddTicks(-1)),
            "MES" => (hoy.AddMonths(-1), hoy.AddDays(1).AddTicks(-1)),
            "3MESES" => (hoy.AddMonths(-3), hoy.AddDays(1).AddTicks(-1)),
            _ => (hoy, hoy.AddDays(1).AddTicks(-1))
        };

        DesdePicker.Date = new DateTimeOffset(desdeLocal);
        HastaPicker.Date = new DateTimeOffset(hastaLocal);
        _desdeUtcActual = desdeLocal.ToUniversalTime();
        _hastaUtcActual = hastaLocal.ToUniversalTime();

        await CargarDatosAsync();
    }

    private async Task CargarDatosAsync()
    {
        PeriodoResumenText.Text = $"Periodo: {_desdeUtcActual.ToLocalTime():dd/MM/yyyy} — {_hastaUtcActual.ToLocalTime():dd/MM/yyyy}";
        var res = await _vm.ConsultarAsync(
            _desdeUtcActual,
            _hastaUtcActual,
            _naturalezaFiltro,
            IncluirAutoCheck.IsChecked == true,
            _estadoCorteFiltro);

        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error al consultar movimientos.", InfoBarSeverity.Error);
            return;
        }

        _ultimoReporte = res.Value!;
        KpiGastosOp.Text = _ultimoReporte.TotalGastosOperativos.ToString("C2");
        KpiRetiros.Text = _ultimoReporte.TotalRetirosSangrias.ToString("C2");
        KpiIngresosExtra.Text = _ultimoReporte.TotalIngresosExtra.ToString("C2");
        KpiConteo.Text = _ultimoReporte.Movimientos.Count.ToString();
        MovimientosList.ItemsSource = _ultimoReporte.Movimientos;
    }

    private async void OnExportCsvClick(object sender, RoutedEventArgs e)
    {
        if (_ultimoReporte is null) return;
        var path = await _vm.ExportarCsvAsync(_ultimoReporte);
        ShowStatus($"Auditoría CSV exportada en: {path}", InfoBarSeverity.Success);
    }

    private async void OnImprimirClick(object sender, RoutedEventArgs e)
    {
        if (_ultimoReporte is null) return;
        var res = await _vm.ImprimirSinCajonAsync(_ultimoReporte);
        ShowStatus(
            res.IsSuccess ? "Reporte de flujo de efectivo impreso (cajón bloqueado)." : res.ErrorMessage ?? "Error de impresión.",
            res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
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

    private void ActualizarEstilosNaturaleza()
    {
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        NatTodosBtn.Style = _naturalezaFiltro == "TODOS" ? active : normal;
        NatGastoBtn.Style = _naturalezaFiltro == "GASTO_OPERATIVO" ? active : normal;
        NatRetiroBtn.Style = _naturalezaFiltro == "RETIRO_CAJA" ? active : normal;
        NatIngresoBtn.Style = _naturalezaFiltro == "INGRESO_EXTRA" ? active : normal;
    }

    private void ActualizarEstilosCorte()
    {
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        CorteTodosBtn.Style = _estadoCorteFiltro == "TODOS" ? active : normal;
        CortePendBtn.Style = _estadoCorteFiltro == "PENDIENTES" ? active : normal;
        CorteCerrBtn.Style = _estadoCorteFiltro == "CERRADOS" ? active : normal;
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
