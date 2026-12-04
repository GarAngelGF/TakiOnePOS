using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Infrastructure.Hardware.Printing;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Sales;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;
using Xunit;

namespace TakiOne.Tests.Unit.Sales;

public sealed class CashClosingAndTouchRulesTests
{
    [Fact]
    public void CalcularAsientoContable_EnforcesSignAndBlocksNegativeCashBalance()
    {
        var ingreso = FlujoEfectivoService.CalcularAsientoContable(500m, 150m, +1);
        Assert.True(ingreso.IsSuccess);
        Assert.Equal(150m, ingreso.Value.MontoNeto);
        Assert.Equal(650m, ingreso.Value.SaldoPosterior);

        var gasto = FlujoEfectivoService.CalcularAsientoContable(500m, 200m, -1);
        Assert.True(gasto.IsSuccess);
        Assert.Equal(-200m, gasto.Value.MontoNeto);
        Assert.Equal(300m, gasto.Value.SaldoPosterior);

        var sobregiro = FlujoEfectivoService.CalcularAsientoContable(100m, 250m, -1);
        Assert.True(sobregiro.IsFailure);
        Assert.Equal(ErrorCodes.InsufficientCash, sobregiro.ErrorCode);
    }

    [Fact]
    public void CalcularDiferenciaCierre_DistinguishesExactSurplusAndShortage()
    {
        Assert.Equal(0m, CorteCajaService.CalcularDiferenciaCierre(1500m, 1500m));
        Assert.Equal(25.50m, CorteCajaService.CalcularDiferenciaCierre(1500m, 1525.50m));
        Assert.Equal(-40.00m, CorteCajaService.CalcularDiferenciaCierre(1500m, 1460m));
    }

    [Fact]
    public async Task EjecutarCorteCajaAsync_ValidatesRequestBeforeOpeningDatabase()
    {
        var ct = TestContext.Current.CancellationToken;
        var service = new CorteCajaService(new ThrowingDbContextFactory());

        var badCaja = await service.EjecutarCorteCajaAsync(new EjecutarCorteCajaRequestDto(0, 1, 100m), ct);
        Assert.True(badCaja.IsFailure);
        Assert.Equal(ErrorCodes.ValidationError, badCaja.ErrorCode);

        var badContado = await service.EjecutarCorteCajaAsync(new EjecutarCorteCajaRequestDto(1, 1, -5m), ct);
        Assert.True(badContado.IsFailure);
        Assert.Equal(ErrorCodes.ValidationError, badContado.ErrorCode);
    }

    [Theory]
    [InlineData("COMPLETO", "SOLO_NUMERICO")]
    [InlineData("SOLO_NUMERICO", "DESACTIVADO")]
    [InlineData("DESACTIVADO", "COMPLETO")]
    [InlineData("otro", "COMPLETO")]
    public void CajaConfigService_CyclesAndValidatesTecladoVirtualModo(string actual, string esperado)
    {
        Assert.Equal(esperado, CajaConfigService.SiguienteModoTeclado(actual));
    }

    [Theory]
    [InlineData("COMPLETO", true)]
    [InlineData("SOLO_NUMERICO", true)]
    [InlineData("DESACTIVADO", true)]
    [InlineData("completo", true)]
    [InlineData("FLOTANTE", false)]
    [InlineData("", false)]
    public void CajaConfigService_ValidarTecladoVirtualModo_EnforcesCheckConstraint(string modo, bool valido)
    {
        var res = CajaConfigService.ValidarTecladoVirtualModo(modo);
        Assert.Equal(valido, res.IsSuccess);
    }

    [Fact]
    public void CalcularCantidadPorMonto_ComputesFractionalQuantityAccurately()
    {
        // Ejemplo: $20 de tortillas a $24.00/kg -> 0.833 kg
        var calc = VentaMostradorService.CalcularCantidadPorMonto(montoDeseado: 20m, precioUnitario: 24m);
        Assert.Equal(0.833m, calc);

        var exacto = VentaMostradorService.CalcularCantidadPorMonto(montoDeseado: 25m, precioUnitario: 50m);
        Assert.Equal(0.5m, exacto);

        Assert.Equal(0m, VentaMostradorService.CalcularCantidadPorMonto(20m, 0m));
        Assert.Equal(0m, VentaMostradorService.CalcularCantidadPorMonto(0m, 24m));
    }

    [Fact]
    public async Task ReportDirectPrinter_AlwaysBlocksCashDrawerPulseOnCutAndCashFlowReports()
    {
        var ct = TestContext.Current.CancellationToken;
        var spyPrinter = new SpyPrinterService();
        var reportPrinter = new ReportDirectPrinter(spyPrinter);
        var settings = new PrinterSettings("SPOOLER", "Thermal", null, 80, DrawerTrigger.DefaultPulseHex);

        var corte = new ReporteCorteCajaDto(
            CorteCajaId: 42,
            CajaId: 1,
            NombreCaja: "Caja 1",
            UsuarioCierreNombre: "Admin",
            FechaInicioPeriodoUtc: DateTime.UtcNow.AddHours(-8),
            FechaCierreUtc: DateTime.UtcNow,
            EsPendiente: false,
            TotalVentasEfectivo: 1000m,
            TotalVentasTarjetaMp: 500m,
            TotalVentasTransf: 200m,
            TotalIngresosExtra: 0m,
            TotalGastosOperativos: 100m,
            TotalRetirosSangrias: 200m,
            TotalDevolucionesEfectivo: 0m,
            TotalComprasCaja: 0m,
            EfectivoEsperado: 700m,
            EfectivoContado: 700m,
            Diferencia: 0m,
            ObservacionesCierre: null,
            TotalAperturasCajon: 5,
            AperturasManualesSinVenta: 0,
            DesglosePorCategoria: Array.Empty<DesgloseCategoriaCajaDto>());

        var r1 = await reportPrinter.ImprimirCorteCajaAsync(corte, settings, ct);
        Assert.True(r1.IsSuccess);
        Assert.False(spyPrinter.LastAbrirCajon);
        Assert.Contains("CORTE DE CAJA #42", spyPrinter.LastContent);

        var flujo = new ReporteGastosDto(
            SucursalId: 1,
            DesdeUtc: DateTime.UtcNow.AddDays(-1),
            HastaUtc: DateTime.UtcNow,
            TotalGastosOperativos: 150m,
            TotalRetirosSangrias: 300m,
            TotalIngresosExtra: 50m,
            Movimientos: new[]
            {
                new LineaReporteGastoDto(
                    1, DateTime.UtcNow, "GASTO_OPERATIVO", "Gasto operativo", true,
                    "Insumos", true, "Bolsas", 150m, "Admin", false, -150m, 1000m, 850m, null, null, "Caja 1")
            });

        var r2 = await reportPrinter.ImprimirReporteFlujoEfectivoAsync(flujo, settings, ct);
        Assert.True(r2.IsSuccess);
        Assert.False(spyPrinter.LastAbrirCajon);
        Assert.Contains("AUDITORIA FLUJO DE EFECTIVO", spyPrinter.LastContent);
    }

    [Fact]
    public async Task ResiliencePipeline_OpensCircuitBreakerAfterFailureThreshold()
    {
        var ct = TestContext.Current.CancellationToken;
        var pipeline = new ResiliencePipeline(
            failureThreshold: 2,
            breakDuration: TimeSpan.FromMinutes(1),
            timeout: TimeSpan.FromSeconds(2),
            retryCount: 0);

        var r1 = await pipeline.ExecuteAsync<int>(_ => throw new HttpRequestException("offline"), ErrorCodes.PaymentTerminalUnavailable, ct);
        Assert.True(r1.IsFailure);
        Assert.Equal(CircuitBreakerState.Closed, pipeline.State);

        var r2 = await pipeline.ExecuteAsync<int>(_ => throw new HttpRequestException("offline"), ErrorCodes.PaymentTerminalUnavailable, ct);
        Assert.True(r2.IsFailure);
        Assert.Equal(CircuitBreakerState.Open, pipeline.State);

        var executed = false;
        var r3 = await pipeline.ExecuteAsync<int>(_ =>
        {
            executed = true;
            return Task.FromResult(42);
        }, ErrorCodes.PaymentTerminalUnavailable, ct);

        Assert.False(executed);
        Assert.True(r3.IsFailure);
        Assert.Equal(ErrorCodes.PaymentTerminalUnavailable, r3.ErrorCode);
    }

    [Fact]
    public void DrawerTriggerAndTicketBuilder_ProduceValidEscPosPayload()
    {
        var trigger = new DrawerTrigger();
        var pulse = trigger.ObtenerPulsoEstandar();
        Assert.Equal(new byte[] { 0x1B, 0x70, 0x00, 0x19, 0xFA }, pulse);
        Assert.Equal("1B700019FA", DrawerTrigger.DefaultPulseHex);

        var builder = new TicketBuilder();
        var items = new (string Nombre, decimal Cantidad, decimal PrecioUnit, decimal Subtotal)[]
        {
            ("Cable 12 AWG", 2m, 50m, 100m)
        };
        var ticket = builder.ConstruirTicketVenta(
            "TakiOne Ferreteria", "Matriz", "V-1-001", DateTime.UtcNow,
            items, 100m, 0m, 100m, 120m, 20m, "Gracias!", 58);

        var payloadSinCajon = builder.ConstruirPayloadEscPos(ticket, pulsoCajon: null);
        var payloadConCajon = builder.ConstruirPayloadEscPos(ticket, pulsoCajon: pulse);

        Assert.Equal(payloadSinCajon.Length + pulse.Length, payloadConCajon.Length);
    }

    private sealed class ThrowingDbContextFactory : IDbContextFactory<TakiOneDbContext>
    {
        public TakiOneDbContext CreateDbContext() =>
            throw new InvalidOperationException("No debería abrirse conexión DB en errores de validación.");
    }

    private sealed class SpyPrinterService : IPrinterService
    {
        public bool LastAbrirCajon { get; private set; } = true;
        public string LastContent { get; private set; } = string.Empty;

        public IReadOnlyList<string> ListarImpresorasInstaladas() => new[] { "Thermal 80mm" };

        public Task<Result> ImprimirTextoAsync(string contenido, PrinterSettings settings, bool abrirCajon = false, CancellationToken cancellationToken = default)
        {
            LastContent = contenido;
            LastAbrirCajon = abrirCajon;
            return Task.FromResult(Result.Ok());
        }

        public Task<Result> ImprimirRawAsync(byte[] payload, PrinterSettings settings, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Ok());

        public Task<Result> AbrirCajonAsync(PrinterSettings settings, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Ok());
    }
}
