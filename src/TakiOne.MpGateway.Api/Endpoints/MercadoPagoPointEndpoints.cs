using TakiOne.MpGateway.Api.Contracts;
using TakiOne.MpGateway.Api.Services;

namespace TakiOne.MpGateway.Api.Endpoints;

public static class MercadoPagoPointEndpoints
{
    public static IEndpointRouteBuilder MapMercadoPagoPointEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/mp");

        group.MapGet("/stores", async (int negocioId, MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.ListStoresAsync(negocioId, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        group.MapPost("/stores", async (CreateOrLinkStoreRequest req, MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.CreateOrLinkStoreAsync(req, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        group.MapGet("/pos", async (int negocioId, string? storeIdMp, MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.ListPosAsync(negocioId, storeIdMp, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        group.MapPost("/pos", async (CreateOrLinkPosRequest req, MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.CreateOrLinkPosAsync(req, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        group.MapGet("/terminals", async (
            int negocioId, int sucursalId, int usuarioId, string? storeIdMp, string? posIdMp,
            MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.DiscoverTerminalsAsync(negocioId, sucursalId, usuarioId, storeIdMp, posIdMp, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        group.MapPost("/terminals/{deviceId}/assign", async (
            string deviceId, AssignTerminalRequest req, MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.AssignTerminalToCajaAsync(deviceId, req, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        group.MapPatch("/terminals/{deviceId}/operating-mode", async (
            string deviceId, UpdateOperatingModeRequest req, MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.UpdateOperatingModeAsync(deviceId, req, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        // Orders API (/v1/orders)
        group.MapPost("/orders", async (CreatePointOrderRequest req, MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.CreatePointOrderAsync(req, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        group.MapGet("/orders/{intencionPagoId:guid}", async (Guid intencionPagoId, MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.GetPointOrderStatusAsync(intencionPagoId, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        group.MapPost("/orders/{intencionPagoId:guid}/cancel", async (
            Guid intencionPagoId, CancelPointOrderRequest req, MercadoPagoPointService svc, CancellationToken ct) =>
        {
            var res = await svc.CancelPointOrderAsync(intencionPagoId, req.UsuarioId, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        // Receptor de webhooks de Mercado Pago (Orders API / Point)
        group.MapPost("/webhooks", (ILoggerFactory loggerFactory) =>
        {
            var log = loggerFactory.CreateLogger("MercadoPagoWebhooks");
            log.LogInformation("Webhook de Mercado Pago recibido en TakiOne.MpGateway.Api.");
            return Results.Ok(new { received = true });
        }).AllowAnonymous();

        return app;
    }
}
