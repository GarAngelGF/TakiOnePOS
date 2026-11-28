using System.Text;
using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Orders;
using TakiOneWUI.Modules.Sales.Sales;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;
using Xunit;

namespace TakiOne.Tests.Unit.Sales;

public sealed class OrderBalanceRulesTests
{
    [Fact]
    public void ValidarPagoEfectivo_BlocksInsufficientCashAndCalculatesExactChange()
    {
        var fail = VentaMostradorService.ValidarPagoEfectivo(250m, 200m);
        Assert.True(fail.IsFailure);
        Assert.Equal(ErrorCodes.InsufficientCash, fail.ErrorCode);

        var ok = VentaMostradorService.ValidarPagoEfectivo(250m, 300m);
        Assert.True(ok.IsSuccess);
        Assert.Equal(50.00m, ok.Value);
    }

    [Fact]
    public void ValidarYCalcularAbono_HandlesPartialLiquidationAndBlocksOverpaymentOrCancelled()
    {
        var anticipo = PedidoClienteService.ValidarYCalcularAbono(1000m, 0m, 300m, EstadosConstants.PedidoCliente.Pendiente, esPrimerAbono: true);
        Assert.True(anticipo.IsSuccess);
        Assert.Equal(700m, anticipo.Value.NuevoSaldoPendiente);
        Assert.Equal("ANTICIPO", anticipo.Value.TipoAbono);
        Assert.Equal(EstadosConstants.PedidoCliente.Pendiente, anticipo.Value.NuevoEstadoPedido);

        var liquidacion = PedidoClienteService.ValidarYCalcularAbono(1000m, 300m, 700m, EstadosConstants.PedidoCliente.Pendiente);
        Assert.True(liquidacion.IsSuccess);
        Assert.Equal(0m, liquidacion.Value.NuevoSaldoPendiente);
        Assert.Equal("LIQUIDACION", liquidacion.Value.TipoAbono);
        Assert.Equal(EstadosConstants.PedidoCliente.LiquidadoPorEntregar, liquidacion.Value.NuevoEstadoPedido);

        var sobrepago = PedidoClienteService.ValidarYCalcularAbono(1000m, 300m, 750m, EstadosConstants.PedidoCliente.Pendiente);
        Assert.True(sobrepago.IsFailure);
        Assert.Equal(ErrorCodes.OverpaymentNotAllowed, sobrepago.ErrorCode);

        var cancelado = PedidoClienteService.ValidarYCalcularAbono(1000m, 0m, 100m, EstadosConstants.PedidoCliente.Cancelado);
        Assert.True(cancelado.IsFailure);
        Assert.Equal(ErrorCodes.InvalidOrderState, cancelado.ErrorCode);
    }

    [Fact]
    public void CalcularRangoPeriodo_ComputesExpectedDateWindows()
    {
        var refDate = new DateTime(2026, 6, 15, 14, 0, 0, DateTimeKind.Utc);

        var (dDia, hDia) = PedidoClienteService.CalcularRangoPeriodo(PeriodoHistorialPedidos.Dia, refDate);
        Assert.Equal(new DateTime(2026, 6, 15, 0, 0, 0, DateTimeKind.Utc), dDia);
        Assert.Equal(new DateTime(2026, 6, 15, 23, 59, 59, DateTimeKind.Utc), hDia);

        var (d3M, _) = PedidoClienteService.CalcularRangoPeriodo(PeriodoHistorialPedidos.Ultimos3Meses, refDate);
        Assert.Equal(new DateTime(2026, 3, 15, 0, 0, 0, DateTimeKind.Utc), d3M);
    }

    [Fact]
    public void ReportExporters_GenerateValidCsvAndPdf14Output()
    {
        var headers = new[] { "Folio", "Concepto", "Total" };
        var rows = new IReadOnlyList<string>[] { new[] { "V-001", "Cable, 12 \"AWG\"", "150.00" } };
        var csv = new CsvReportExporter().ExportarATexto(headers, rows);

        Assert.Contains("Folio,Concepto,Total", csv);
        Assert.Contains("\"Cable, 12 \"\"AWG\"\"\"", csv);

        var pdfBytes = new PdfReportExporter().GenerarPdfBytes(
            "Reporte de Ventas TakiOne",
            "Periodo: 01/11/2026 - 28/11/2026",
            new[] { "Mostrador: $1,500.00", "Pedidos Anticipo: $800.00" });

        var pdfText = Encoding.Latin1.GetString(pdfBytes);
        Assert.StartsWith("%PDF-1.4", pdfText);
        Assert.Contains("%%EOF", pdfText);
    }
}
