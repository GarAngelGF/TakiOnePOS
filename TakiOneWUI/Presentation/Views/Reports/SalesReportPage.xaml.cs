using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Presentation.ViewModels.Reports;

namespace TakiOneWUI.Presentation.Views.Reports;

public sealed partial class SalesReportPage : Page
{
    private readonly SalesReportViewModel _vm;
    private ReporteVentasSeparadoDto? _ultimoReporte;
    private string _periodoActual = "HOY";
    private string _tabActual = "MOSTRADOR";

    public SalesReportPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<SalesReportViewModel>();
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

    private async void OnGenerarCustomClick(object sender, RoutedEventArgs e) =>
        await CargarDatosAsync(
            DateOnly.FromDateTime(DesdePicker.Date.DateTime),
            DateOnly.FromDateTime(HastaPicker.Date.DateTime));

    private async Task AplicarPeriodoAsync(string preset)
    {
        _periodoActual = preset;
        ActualizarEstilosPeriodo();

        CustomDatePanel.Visibility = preset == "CUSTOM" ? Visibility.Visible : Visibility.Collapsed;
        if (preset == "CUSTOM")
            return;

        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var (desde, hasta) = preset switch
        {
            "AYER" => (hoy.AddDays(-1), hoy.AddDays(-1)),
            "SEMANA" => (hoy.AddDays(-6), hoy),
            "MES" => (hoy.AddMonths(-1), hoy),
            "3MESES" => (hoy.AddMonths(-3), hoy),
            _ => (hoy, hoy)
        };

        DesdePicker.Date = new DateTimeOffset(desde.ToDateTime(TimeOnly.MinValue));
        HastaPicker.Date = new DateTimeOffset(hasta.ToDateTime(TimeOnly.MinValue));
        await CargarDatosAsync(desde, hasta);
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

    private async Task CargarDatosAsync(DateOnly desde, DateOnly hasta)
    {
        PeriodoResumenText.Text = $"Periodo consultado: {desde:dd/MM/yyyy} — {hasta:dd/MM/yyyy}";

        var res = await _vm.GenerarAsync(desde, hasta);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error al generar reporte.", InfoBarSeverity.Error);
            return;
        }

        _ultimoReporte = res.Value!;
        KpiIngresoTotal.Text = _ultimoReporte.IngresoTotalCombinado.ToString("C2");
        KpiUtilidadTotal.Text = _ultimoReporte.GananciaBrutaCombinada.ToString("C2");
        KpiMostrador.Text = _ultimoReporte.VentasMostrador.TotalIngresos.ToString("C2");
        KpiMostradorDocs.Text = $"{_ultimoReporte.VentasMostrador.CantidadDocumentos} tickets · Util: {_ultimoReporte.VentasMostrador.GananciaBruta:C2}";
        KpiPedidos.Text = _ultimoReporte.PedidosConAnticipo.TotalIngresos.ToString("C2");
        KpiPedidosDocs.Text = $"{_ultimoReporte.PedidosConAnticipo.CantidadDocumentos} pedidos · Util: {_ultimoReporte.PedidosConAnticipo.GananciaBruta:C2}";

        MostradorList.ItemsSource = _ultimoReporte.DetalleMostrador;
        PedidosList.ItemsSource = _ultimoReporte.DetallePedidosAnticipo;

        var desdeUtc = desde.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
        var hastaUtc = hasta.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Local).ToUniversalTime();
        var prodRes = await _vm.GenerarVentaPorProductoAsync(desdeUtc, hastaUtc);
        if (prodRes.IsSuccess)
            ProductosList.ItemsSource = prodRes.Value;
    }

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tab)
            return;

        _tabActual = tab;
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        TabMostradorBtn.Style = _tabActual == "MOSTRADOR" ? active : normal;
        TabPedidosBtn.Style = _tabActual == "PEDIDOS" ? active : normal;
        TabProductosBtn.Style = _tabActual == "PRODUCTOS" ? active : normal;

        MostradorList.Visibility = _tabActual == "MOSTRADOR" ? Visibility.Visible : Visibility.Collapsed;
        PedidosList.Visibility = _tabActual == "PEDIDOS" ? Visibility.Visible : Visibility.Collapsed;
        ProductosList.Visibility = _tabActual == "PRODUCTOS" ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnCsvClick(object sender, RoutedEventArgs e)
    {
        if (_ultimoReporte is null) return;
        var path = await _vm.ExportarCsvAsync(_ultimoReporte);
        ShowStatus($"CSV exportado en: {path}", InfoBarSeverity.Success);
    }

    private async void OnPdfClick(object sender, RoutedEventArgs e)
    {
        if (_ultimoReporte is null) return;
        var path = await _vm.ExportarPdfAsync(_ultimoReporte);
        ShowStatus($"PDF exportado en: {path}", InfoBarSeverity.Success);
    }

    private async void OnPrintClick(object sender, RoutedEventArgs e)
    {
        if (_ultimoReporte is null) return;
        var res = await _vm.ImprimirDirectoSinCajonAsync(_ultimoReporte);
        ShowStatus(res.IsSuccess ? "Reporte enviado a impresora (cajón bloqueado)." : res.ErrorMessage ?? "Error de impresión.",
            res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
