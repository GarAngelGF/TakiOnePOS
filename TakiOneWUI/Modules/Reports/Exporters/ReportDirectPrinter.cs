using System.Text;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Reports.Exporters;

/// <summary>
/// Impresión directa de reportes térmicos compactos garantizando que NUNCA se dispare
/// la secuencia de apertura del cajón de dinero (abrirCajon: false).
/// </summary>
public sealed class ReportDirectPrinter
{
    private readonly IPrinterService _printerService;

    public ReportDirectPrinter(IPrinterService printerService)
    {
        _printerService = printerService;
    }

    public Task<Result> ImprimirReporteVentasAsync(
        ReporteVentasSeparadoDto reporte,
        PrinterSettings settings,
        CancellationToken cancellationToken = default)
    {
        var ancho = settings.AnchoPapelMm == 58 ? 32 : 48;
        var sep = new string('-', ancho);

        var sb = new StringBuilder();
        sb.AppendLine("REPORTE DE VENTAS SEPARADO");
        sb.AppendLine($"Periodo: {reporte.Desde:dd/MM/yyyy} - {reporte.Hasta:dd/MM/yyyy}");
        sb.AppendLine(sep);
        sb.AppendLine("[VENTAS MOSTRADOR]");
        sb.AppendLine($"Docs: {reporte.VentasMostrador.CantidadDocumentos}");
        sb.AppendLine($"Ingresos: {reporte.VentasMostrador.TotalIngresos:C2}");
        sb.AppendLine($"Ganancia: {reporte.VentasMostrador.GananciaBruta:C2}");
        sb.AppendLine(sep);
        sb.AppendLine("[PEDIDOS CON ANTICIPO]");
        sb.AppendLine($"Docs: {reporte.PedidosConAnticipo.CantidadDocumentos}");
        sb.AppendLine($"Cobrado:  {reporte.PedidosConAnticipo.TotalIngresos:C2}");
        sb.AppendLine($"Ganancia: {reporte.PedidosConAnticipo.GananciaBruta:C2}");
        sb.AppendLine(sep);
        sb.AppendLine($"INGRESO TOTAL:  {reporte.IngresoTotalCombinado:C2}");
        sb.AppendLine($"GANANCIA TOTAL: {reporte.GananciaBrutaCombinada:C2}");

        // Siempre abrirCajon: false para reportes
        return _printerService.ImprimirTextoAsync(sb.ToString(), settings, abrirCajon: false, cancellationToken);
    }

    public Task<Result> ImprimirCorteCajaAsync(
        ReporteCorteCajaDto corte,
        PrinterSettings settings,
        CancellationToken cancellationToken = default)
    {
        var ancho = settings.AnchoPapelMm == 58 ? 32 : 48;
        var sep = new string('-', ancho);
        var tot = ReporteCorteCajaService.CalcularTotalesConsolidados(corte);

        var titulo = corte.CantidadCortesConsolidados.HasValue
            ? $"RESUMEN GENERAL ({corte.CantidadCortesConsolidados.Value} CORTES)"
            : (corte.EsPendiente ? $"CORTE PENDIENTE - {corte.NombreCaja}" : $"CORTE DE CAJA #{corte.CorteCajaId}");

        var sb = new StringBuilder();
        sb.AppendLine(titulo);
        sb.AppendLine($"Caja: {corte.NombreCaja}");
        sb.AppendLine($"Responsable: {corte.UsuarioCierreNombre}");
        sb.AppendLine($"Inicio: {corte.FechaInicioPeriodoUtc.ToLocalTime():dd/MM/yy HH:mm}");
        if (corte.FechaCierreUtc.HasValue)
            sb.AppendLine($"Cierre: {corte.FechaCierreUtc.Value.ToLocalTime():dd/MM/yy HH:mm}");
        sb.AppendLine(sep);
        sb.AppendLine($"Ingresos Efec.: {tot.IngresosEfectivo:C2}");
        sb.AppendLine($"  Ventas Efec.: {corte.TotalVentasEfectivo:C2}");
        sb.AppendLine($"  Entradas Ef.: {corte.TotalIngresosExtra:C2}");
        sb.AppendLine($"Tarj.+Transf.:  {tot.TarjetaYTransferencia:C2}");
        sb.AppendLine($"  Tarjeta MP:   {corte.TotalVentasTarjetaMp:C2}");
        sb.AppendLine($"  Transferencia:{corte.TotalVentasTransf:C2}");
        sb.AppendLine(sep);
        sb.AppendLine($"Retiros/Sal.:   -{tot.TotalRetirosYSalidasEfectivo:C2}");
        sb.AppendLine($"  Gastos Op.:   -{corte.TotalGastosOperativos:C2}");
        sb.AppendLine($"  Retiros Caja: -{corte.TotalRetirosSangrias:C2}");
        sb.AppendLine($"  Devoluciones: -{corte.TotalDevolucionesEfectivo:C2}");
        sb.AppendLine($"  Compras Caja: -{corte.TotalComprasCaja:C2}");
        sb.AppendLine(sep);
        sb.AppendLine($"Restante Esp.:  {tot.DineroRestanteEsperado:C2}");
        if (corte.EfectivoContado.HasValue)
            sb.AppendLine($"Contado Efec.:  {corte.EfectivoContado:C2}");
        if (corte.Diferencia.HasValue)
            sb.AppendLine($"Diferencia:     {corte.Diferencia:C2}");
        sb.AppendLine($"Apert. Cajon:   {corte.TotalAperturasCajon} (Man: {corte.AperturasManualesSinVenta})");

        // Siempre abrirCajon: false para reportes
        return _printerService.ImprimirTextoAsync(sb.ToString(), settings, abrirCajon: false, cancellationToken);
    }

    public Task<Result> ImprimirReporteFlujoEfectivoAsync(
        ReporteGastosDto reporte,
        PrinterSettings settings,
        CancellationToken cancellationToken = default)
    {
        var ancho = settings.AnchoPapelMm == 58 ? 32 : 48;
        var sep = new string('-', ancho);

        var sb = new StringBuilder();
        sb.AppendLine("AUDITORIA FLUJO DE EFECTIVO");
        sb.AppendLine($"Del: {reporte.DesdeUtc.ToLocalTime():dd/MM/yy} Al: {reporte.HastaUtc.ToLocalTime():dd/MM/yy}");
        sb.AppendLine(sep);
        sb.AppendLine($"Gastos Operat.: -{reporte.TotalGastosOperativos:C2}");
        sb.AppendLine($"Retiros/Sang.:  -{reporte.TotalRetirosSangrias:C2}");
        sb.AppendLine($"Ingresos Extra: +{reporte.TotalIngresosExtra:C2}");
        sb.AppendLine($"Movimientos:    {reporte.Movimientos.Count}");
        sb.AppendLine(sep);

        foreach (var mov in reporte.Movimientos.Take(30))
        {
            sb.AppendLine($"{mov.FechaHoraLocalTexto} {mov.MontoNetoTexto}");
            sb.AppendLine($"  {mov.Concepto}");
            sb.AppendLine($"  {mov.CategoriaNombre} | {mov.UsuarioNombre}");
        }

        // Siempre abrirCajon: false para reportes
        return _printerService.ImprimirTextoAsync(sb.ToString(), settings, abrirCajon: false, cancellationToken);
    }
}
