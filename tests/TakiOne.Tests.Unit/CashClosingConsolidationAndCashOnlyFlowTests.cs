using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI;
using TakiOneWUI.Infrastructure.Hardware.Printing;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.ViewModels.Pos;
using TakiOneWUI.Presentation.ViewModels.Reports;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;
using Xunit;

namespace TakiOne.Tests.Unit;

public sealed class CashClosingConsolidationAndCashOnlyFlowTests
{
    private const string DummyConn = "Server=localhost;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;";

    [Fact]
    public void ReporteCorteCajaService_ConsolidarCortes_Sums7CutsAndOptionalPendingAccuratelyAndBuildsThermalTicket()
    {
        var baseUtc = new DateTime(2026, 12, 7, 14, 0, 0, DateTimeKind.Utc);
        var cortes = Enumerable.Range(1, 7)
            .Select(i => new ResumenCorteHistorialDto(
                CorteCajaId: i,
                CajaId: 1,
                NombreCaja: "Caja Principal",
                UsuarioCierreNombre: $"Cajero {i}",
                FechaInicioPeriodoUtc: baseUtc.AddHours(i - 1),
                FechaCierreUtc: baseUtc.AddHours(i),
                TotalVentasEfectivo: 100m * i,         // Suma = 2800
                TotalVentasTarjetaMp: 50m * i,         // Suma = 1400
                TotalVentasTransf: 25m * i,            // Suma = 700
                TotalGastosOperativos: 10m * i,        // Suma = 280
                TotalRetirosCaja: 20m * i,             // Suma = 560
                EfectivoEsperado: (100m - 30m) * i,    // Suma = 1960
                EfectivoContado: (100m - 30m) * i + 1m,// Suma = 1967
                DiferenciaCierre: 1m,                  // Suma = 7
                TotalAperturasCajon: i,                // Suma = 28
                AperturasManualesSinVenta: i % 2,      // Suma = 4 (i=1,3,5,7)
                ObservacionesCierre: $"Corte #{i}",
                TotalIngresosExtra: 15m * i,           // Suma = 420
                TotalDevolucionesEf: 5m * i))          // Suma = 140
            .ToList();

        var consolidado = ReporteCorteCajaService.ConsolidarCortes(cortes);

        Assert.Equal(7, consolidado.CantidadCortesConsolidados);
        Assert.False(consolidado.EsPendiente);
        Assert.Equal(2800m, consolidado.TotalVentasEfectivo);
        Assert.Equal(420m, consolidado.TotalIngresosExtra);
        Assert.Equal(1400m, consolidado.TotalVentasTarjetaMp);
        Assert.Equal(700m, consolidado.TotalVentasTransf);
        Assert.Equal(560m, consolidado.TotalRetirosSangrias);
        Assert.Equal(280m, consolidado.TotalGastosOperativos);
        Assert.Equal(140m, consolidado.TotalDevolucionesEfectivo);
        Assert.Equal(0m, consolidado.TotalComprasCaja);
        Assert.Equal(1960m, consolidado.EfectivoEsperado);
        Assert.Equal(1967m, consolidado.EfectivoContado);
        Assert.Equal(7m, consolidado.Diferencia);
        Assert.Equal(28, consolidado.TotalAperturasCajon);
        Assert.Equal(4, consolidado.AperturasManualesSinVenta);

        // Ticket térmico del Resumen General de los 7 cortes
        var builder = new TicketBuilder();
        var ticket = builder.ConstruirTicketCorteCaja("TakiOne", "Matriz", consolidado, anchoPapelMm: 80);
        Assert.Contains("RESUMEN GENERAL (7 CORTES)", ticket);
        Assert.Contains("TOTAL EFECTIVO:", ticket);
        Assert.Contains("TOTAL TARJ/TRANSF:", ticket);
        Assert.Contains("TOTAL SALIDAS:", ticket);

        // Incluir también periodo pendiente activo en curso -> 8 periodos consolidados sin duplicar compras
        var pendiente = new PendienteCorteCajaDto(
            CajaId: 1,
            SucursalId: 1,
            NombreCaja: "Caja Principal",
            FechaInicioPeriodoUtc: baseUtc.AddHours(8),
            TotalVentasEfectivo: 200m,
            TotalVentasTarjetaMp: 100m,
            TotalVentasTransf: 50m,
            TotalIngresosExtra: 30m,
            TotalGastosOperativos: 20m,
            TotalRetirosCaja: 40m,
            TotalDevolucionesEf: 25m, // incluye 15m compras + 10m devoluciones puras
            TotalComprasCaja: 15m,
            EfectivoEsperado: 145m,
            TotalAperturasCajon: 3,
            AperturasManualesSinVenta: 1,
            OperacionesPendientes: 5);

        var conPendiente = ReporteCorteCajaService.ConsolidarCortes(cortes, pendiente);
        Assert.Equal(8, conPendiente.CantidadCortesConsolidados);
        Assert.Equal(3000m, conPendiente.TotalVentasEfectivo);
        Assert.Equal(450m, conPendiente.TotalIngresosExtra);
        Assert.Equal(1500m, conPendiente.TotalVentasTarjetaMp);
        Assert.Equal(750m, conPendiente.TotalVentasTransf);
        Assert.Equal(600m, conPendiente.TotalRetirosSangrias);
        Assert.Equal(300m, conPendiente.TotalGastosOperativos);
        Assert.Equal(150m, conPendiente.TotalDevolucionesEfectivo);
        Assert.Equal(15m, conPendiente.TotalComprasCaja);
        Assert.Equal(2105m, conPendiente.EfectivoEsperado);
        Assert.Equal(31, conPendiente.TotalAperturasCajon);
        Assert.Equal(5, conPendiente.AperturasManualesSinVenta);
    }

    [Fact]
    public void CashClosingViewModel_ComputesSeparatedConsolidatedKpiTotalsWithoutDoubleCounting()
    {
        using var sp = App.ConfigureServices(DummyConn);
        var closingVm = sp.GetRequiredService<CashClosingViewModel>();
        var cutReportVm = sp.GetRequiredService<CashCutReportViewModel>();
        Assert.NotNull(cutReportVm);

        // TotalDevolucionesEf = 90 ya incluye TotalComprasCaja = 40 (50 devoluciones + 40 compras)
        var pendiente = new PendienteCorteCajaDto(
            CajaId: 1,
            SucursalId: 1,
            NombreCaja: "Caja Principal",
            FechaInicioPeriodoUtc: DateTime.UtcNow.AddHours(-4),
            TotalVentasEfectivo: 1200m,
            TotalVentasTarjetaMp: 450m,
            TotalVentasTransf: 250m,
            TotalIngresosExtra: 300m,
            TotalGastosOperativos: 150m,
            TotalRetirosCaja: 400m,
            TotalDevolucionesEf: 90m,
            TotalComprasCaja: 40m,
            EfectivoEsperado: 860m, // 1200 + 300 - 400 - 150 - 90
            TotalAperturasCajon: 9,
            AperturasManualesSinVenta: 1,
            OperacionesPendientes: 14);

        var kpis = closingVm.AplicarResumenPendiente(pendiente);

        Assert.Equal(1500m, kpis.IngresosEfectivo);
        Assert.Equal(1500m, closingVm.IngresosEfectivoTotal);

        Assert.Equal(700m, kpis.TarjetaYTransferencia);
        Assert.Equal(700m, closingVm.TarjetaYTransferenciaTotal);

        Assert.Equal(640m, kpis.TotalRetirosYSalidasEfectivo); // 400 + 150 + 90 (sin duplicar los 40 de compras)
        Assert.Equal(640m, closingVm.RetirosYSalidasTotal);

        Assert.Equal(860m, kpis.DineroRestanteEsperado);
        Assert.Equal(860m, closingVm.DineroRestanteEsperado);
        Assert.Equal(closingVm.IngresosEfectivoTotal - closingVm.RetirosYSalidasTotal, closingVm.DineroRestanteEsperado);
    }

    [Fact]
    public void FlujoEfectivoService_RestrictsToPhysicalCashOnlyAndComputesCashDrawerBalance()
    {
        // Acepta entrada/retiro estrictamente en efectivo físico
        Assert.True(FlujoEfectivoService.ValidarMovimientoSoloEfectivo(
            MetodosPagoConstants.Efectivo,
            NaturalezasFlujoConstants.RetiroCaja,
            "Retiro a Caja Fuerte",
            "Resguardo turno tarde").IsSuccess);

        Assert.True(FlujoEfectivoService.ValidarMovimientoSoloEfectivo(
            MetodosPagoConstants.Efectivo,
            NaturalezasFlujoConstants.IngresoExtra,
            "Fondo para Cambio",
            "Monedas y billetes chicos").IsSuccess);

        // "Depósito Bancario" sigue siendo retiro físico de billetes del cajón -> válido
        Assert.True(FlujoEfectivoService.ValidarMovimientoSoloEfectivo(
            MetodosPagoConstants.Efectivo,
            NaturalezasFlujoConstants.RetiroCaja,
            "Depósito Bancario",
            "Efectivo para depósito").IsSuccess);

        // Rechaza tarjeta, transferencia e "Ingreso Extraordinario" ajeno al efectivo físico
        var errTarjeta = FlujoEfectivoService.ValidarMovimientoSoloEfectivo(
            MetodosPagoConstants.TarjetaMercadoPago,
            NaturalezasFlujoConstants.RetiroCaja,
            "Retiro a Caja Fuerte",
            null);
        Assert.True(errTarjeta.IsFailure);

        var errTransf = FlujoEfectivoService.ValidarMovimientoSoloEfectivo(
            MetodosPagoConstants.Efectivo,
            NaturalezasFlujoConstants.RetiroCaja,
            "Transferencia SPEI",
            null);
        Assert.True(errTransf.IsFailure);

        var errExtraAjeno = FlujoEfectivoService.ValidarMovimientoSoloEfectivo(
            MetodosPagoConstants.Efectivo,
            NaturalezasFlujoConstants.IngresoExtra,
            "Ingreso Extraordinario",
            "Depósito externo");
        Assert.True(errExtraAjeno.IsFailure);

        // Filtrado de categorías omite Ingreso Extraordinario / Transferencia / Tarjeta y conserva efectivo físico
        var categorias = new[]
        {
            new CategoriaMovimientoDto(1, 1, NaturalezasFlujoConstants.RetiroCaja, "Retiro", -1, false, "Retiro a Caja Fuerte", null, true, false, true),
            new CategoriaMovimientoDto(2, 1, NaturalezasFlujoConstants.GastoOperativo, "Gasto", -1, true, "Servicios", null, false, false, true),
            new CategoriaMovimientoDto(3, 1, NaturalezasFlujoConstants.IngresoExtra, "Entrada", 1, false, "Fondo para Cambio", null, false, false, true),
            new CategoriaMovimientoDto(4, 1, NaturalezasFlujoConstants.IngresoExtra, "Entrada", 1, false, "Ingreso Extraordinario", null, true, true, true),
            new CategoriaMovimientoDto(5, 1, NaturalezasFlujoConstants.RetiroCaja, "Retiro", -1, false, "Retiro por Transferencia", null, true, true, true)
        };

        var filtradas = FlujoEfectivoService.FiltrarCategoriasSoloEfectivoFisico(categorias);
        Assert.Equal(3, filtradas.Count);
        Assert.DoesNotContain(filtradas, c => c.Nombre == "Ingreso Extraordinario");
        Assert.DoesNotContain(filtradas, c => c.Nombre.Contains("Transferencia"));

        // Cálculo en tiempo real del efectivo físico en caja ignora tarjeta/transferencia
        var resumen = FlujoEfectivoService.CalcularResumenEfectivoFisico(new[]
        {
            (NaturalezasFlujoConstants.VentaEfectivo, 800m, (string?)MetodosPagoConstants.Efectivo),
            (NaturalezasFlujoConstants.IngresoExtra, 200m, (string?)MetodosPagoConstants.Efectivo),
            ("VENTA_TARJETA", 500m, (string?)MetodosPagoConstants.TarjetaMercadoPago),
            ("VENTA_TRANSF", 300m, (string?)MetodosPagoConstants.Transferencia),
            (NaturalezasFlujoConstants.RetiroCaja, -350m, (string?)MetodosPagoConstants.Efectivo),
            (NaturalezasFlujoConstants.GastoOperativo, -50m, (string?)MetodosPagoConstants.Efectivo)
        });

        Assert.Equal(1000m, resumen.TotalEntradasEfectivo);
        Assert.Equal(400m, resumen.TotalSalidasEfectivo);
        Assert.Equal(600m, resumen.EfectivoActual);
    }

    [Fact]
    public async Task ReportDirectPrinter_PrintsConsolidatedSummaryWithoutOpeningDrawer()
    {
        var ct = TestContext.Current.CancellationToken;
        var printer = new SpyPrinter();
        var direct = new ReportDirectPrinter(printer);
        var settings = new PrinterSettings("SPOOLER", "Thermal 80mm", null, 80, DrawerTrigger.DefaultPulseHex);

        var consolidado = ReporteCorteCajaService.ConsolidarCortes(new[]
        {
            new ResumenCorteHistorialDto(10, 1, "Caja 1", "Ana", DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddHours(-1),
                500m, 200m, 100m, 50m, 100m, 350m, 350m, 0m, 4, 0, null),
            new ResumenCorteHistorialDto(11, 1, "Caja 1", "Luis", DateTime.UtcNow.AddHours(-1), DateTime.UtcNow,
                300m, 100m, 50m, 20m, 50m, 230m, 230m, 0m, 2, 0, null)
        });

        var res = await direct.ImprimirCorteCajaAsync(consolidado, settings, ct);
        Assert.True(res.IsSuccess);
        Assert.False(printer.LastOpenDrawer);
        Assert.Contains("RESUMEN GENERAL (2 CORTES)", printer.LastText);
        Assert.Contains("Ingresos Efec.:", printer.LastText);
        Assert.Contains("Tarj.+Transf.:", printer.LastText);
    }

    private sealed class SpyPrinter : IPrinterService
    {
        public string LastText { get; private set; } = string.Empty;
        public bool LastOpenDrawer { get; private set; } = true;

        public IReadOnlyList<string> ListarImpresorasInstaladas() => Array.Empty<string>();

        public Task<Result> ImprimirTextoAsync(string contenido, PrinterSettings settings, bool abrirCajon = false, CancellationToken cancellationToken = default)
        {
            LastText = contenido;
            LastOpenDrawer = abrirCajon;
            return Task.FromResult(Result.Ok());
        }

        public Task<Result> ImprimirRawAsync(byte[] payload, PrinterSettings settings, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Ok());

        public Task<Result> AbrirCajonAsync(PrinterSettings settings, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Ok());
    }
}
