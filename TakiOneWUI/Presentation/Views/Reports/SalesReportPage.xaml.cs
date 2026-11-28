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

    public SalesReportPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<SalesReportViewModel>();
        DesdePicker.Date = DateTimeOffset.Now.AddDays(-7);
        HastaPicker.Date = DateTimeOffset.Now;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await GenerarAsync();
    }

    private async void OnGenerarClick(object sender, RoutedEventArgs e) => await GenerarAsync();

    private async Task GenerarAsync()
    {
        var desde = DateOnly.FromDateTime(DesdePicker.Date.DateTime);
        var hasta = DateOnly.FromDateTime(HastaPicker.Date.DateTime);

        var res = await _vm.GenerarAsync(desde, hasta);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error generando reporte.", InfoBarSeverity.Error);
            return;
        }

        _ultimoReporte = res.Value!;
        ResumenCombinadoText.Text = $"TOTAL COMBINADO -> Ingresos: {_ultimoReporte.IngresoTotalCombinado:C2} | Ganancia Bruta: {_ultimoReporte.GananciaBrutaCombinada:C2}";
        ResumenMostradorText.Text = $"Docs: {_ultimoReporte.VentasMostrador.CantidadDocumentos} | Ingresos: {_ultimoReporte.VentasMostrador.TotalIngresos:C2} | Costo: {_ultimoReporte.VentasMostrador.TotalCostos:C2} | Ganancia: {_ultimoReporte.VentasMostrador.GananciaBruta:C2}";
        ResumenPedidosText.Text = $"Docs: {_ultimoReporte.PedidosConAnticipo.CantidadDocumentos} | Cobrado: {_ultimoReporte.PedidosConAnticipo.TotalIngresos:C2} | Costo: {_ultimoReporte.PedidosConAnticipo.TotalCostos:C2} | Ganancia: {_ultimoReporte.PedidosConAnticipo.GananciaBruta:C2}";

        MostradorList.ItemsSource = _ultimoReporte.DetalleMostrador;
        PedidosList.ItemsSource = _ultimoReporte.DetallePedidosAnticipo;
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

    private async void OnImprimirClick(object sender, RoutedEventArgs e)
    {
        if (_ultimoReporte is null) return;
        var res = await _vm.ImprimirDirectoSinCajonAsync(_ultimoReporte);
        ShowStatus(res.IsSuccess ? "Reporte enviado a impresora (sin abrir cajón)." : $"{res.ErrorCode}: {res.ErrorMessage}",
            res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
