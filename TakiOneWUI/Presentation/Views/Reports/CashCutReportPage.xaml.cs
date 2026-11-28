using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Presentation.ViewModels.Reports;

namespace TakiOneWUI.Presentation.Views.Reports;

public sealed partial class CashCutReportPage : Page
{
    private readonly CashCutReportViewModel _vm;
    private ReporteCorteCajaDto? _ultimoCorte;

    public CashCutReportPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<CashCutReportViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (_vm.SesionActualId.HasValue)
        {
            SesionIdBox.Text = _vm.SesionActualId.Value.ToString();
            await ConsultarAsync(_vm.SesionActualId.Value);
        }
    }

    private async void OnConsultarClick(object sender, RoutedEventArgs e)
    {
        if (long.TryParse(SesionIdBox.Text, out var id) && id > 0)
            await ConsultarAsync(id);
    }

    private async Task ConsultarAsync(long sesionId)
    {
        var res = await _vm.GenerarAsync(sesionId);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        var c = _ultimoCorte = res.Value!;
        CorteResumenText.Text =
            $"Sesión #{c.SesionCajaId} | {c.NombreCaja} | Estado: {c.Estado}\n" +
            $"Fondo Inicial:          {c.FondoInicial:C2}\n" +
            $"+ Ventas Efectivo:      {c.TotalVentasEfectivo:C2}\n" +
            $"+ Abonos Pedidos Efec.: {c.TotalAbonosPedidosEfectivo:C2}\n" +
            $"+ Ingresos Extra:       {c.TotalIngresosExtra:C2}\n" +
            $"- Gastos Operativos:    {c.TotalGastosOperativos:C2}  (afecta utilidad)\n" +
            $"- Retiros / Sangrías:   {c.TotalRetirosSangrias:C2}  (solo flujo de efectivo)\n" +
            $"- Devoluciones Efec.:   {c.TotalDevolucionesEfectivo:C2}\n" +
            $"- Compras desde Caja:   {c.TotalComprasCaja:C2}\n" +
            $"--------------------------------------------------\n" +
            $"Efectivo Esperado:      {c.EfectivoEsperado:C2}\n" +
            $"Efectivo Contado:       {(c.EfectivoContado.HasValue ? c.EfectivoContado.Value.ToString("C2") : "Turno aún abierto")}\n" +
            $"Diferencia:             {(c.Diferencia.HasValue ? c.Diferencia.Value.ToString("C2") : "-")}\n" +
            $"Aperturas de Cajón:     {c.TotalAperturasCajon} (Manuales sin venta: {c.AperturasManualesSinVenta})";

        DesgloseList.ItemsSource = c.DesglosePorCategoria;
    }

    private async void OnImprimirClick(object sender, RoutedEventArgs e)
    {
        if (_ultimoCorte is null) return;
        var res = await _vm.ImprimirSinCajonAsync(_ultimoCorte);
        ShowStatus(res.IsSuccess ? "Corte enviado a impresora (sin abrir cajón)." : $"{res.ErrorCode}: {res.ErrorMessage}",
            res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
