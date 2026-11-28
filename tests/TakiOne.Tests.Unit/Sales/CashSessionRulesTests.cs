using TakiOneWUI.Infrastructure.Hardware.Printing;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.CashSessions;
using TakiOneWUI.Shared.Results;
using Xunit;

namespace TakiOne.Tests.Unit.Sales;

public sealed class CashSessionRulesTests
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
    public void CalcularDiferenciaCierre_DistinguishesSurplusAndShortage()
    {
        Assert.Equal(0m, SesionCajaService.CalcularDiferenciaCierre(1500m, 1500m));
        Assert.Equal(25.50m, SesionCajaService.CalcularDiferenciaCierre(1500m, 1525.50m));
        Assert.Equal(-40.00m, SesionCajaService.CalcularDiferenciaCierre(1500m, 1460m));
    }

    [Fact]
    public void GastosRecurrentes_AdvancesNextDueDateAccurately()
    {
        var baseDate = new DateOnly(2026, 1, 31);
        Assert.Equal(new DateOnly(2026, 2, 28), GastosRecurrentesService.CalcularSiguienteFechaPago(baseDate, "MENSUAL", 31));
        Assert.Equal(new DateOnly(2026, 2, 7), GastosRecurrentesService.CalcularSiguienteFechaPago(baseDate, "SEMANAL", null));
        Assert.Equal(new DateOnly(2026, 2, 15), GastosRecurrentesService.CalcularSiguienteFechaPago(baseDate, "QUINCENAL", null));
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

        // Con circuito abierto, degrada inmediatamente sin ejecutar la operación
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
        var pulse = trigger.ParsePulseCommand("1B700019FA");
        Assert.Equal(new byte[] { 0x1B, 0x70, 0x00, 0x19, 0xFA }, pulse);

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
}
