using System.Net;
using TakiOne.MpGateway.Api.Contracts;
using TakiOne.MpGateway.Api.Options;
using TakiOne.MpGateway.Api.Services;

namespace TakiOne.MpGateway.Api.Endpoints;

public static class MercadoPagoOAuthEndpoints
{
    public static IEndpointRouteBuilder MapMercadoPagoOAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/mp/oauth");

        group.MapPost("/start", async (StartOAuthRequest req, MercadoPagoOAuthService svc, CancellationToken ct) =>
        {
            var res = await svc.StartOAuthAsync(req, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        // Callback público HTTPS al que redirige Mercado Pago (NO requiere GatewayApiKey)
        group.MapGet("/callback", async (
            HttpContext ctx,
            string? state,
            string? code,
            string? error,
            string? error_description,
            MercadoPagoOAuthService svc,
            MercadoPagoServerOptions options,
            CancellationToken ct) =>
        {
            var outcome = await svc.HandleCallbackAsync(
                state,
                code,
                error,
                error_description,
                ctx.Connection.RemoteIpAddress?.ToString(),
                ct).ConfigureAwait(false);

            var deepLink = BuildDesktopDeepLink(options.DesktopReturnScheme, outcome);
            var html = BuildCallbackHtml(outcome, deepLink);
            return Results.Content(html, "text/html; charset=utf-8");
        }).AllowAnonymous();

        group.MapGet("/sessions/{sessionId:guid}/status", async (
            Guid sessionId, int negocioId, MercadoPagoOAuthService svc, CancellationToken ct) =>
        {
            var res = await svc.GetSessionStatusAsync(sessionId, negocioId, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.NotFound(res);
        });

        group.MapGet("/account", async (int negocioId, MercadoPagoOAuthService svc, CancellationToken ct) =>
        {
            var res = await svc.GetLinkedAccountStatusAsync(negocioId, ct).ConfigureAwait(false);
            return Results.Ok(res);
        });

        group.MapPost("/refresh", async (RefreshAccountRequest req, MercadoPagoOAuthService svc, CancellationToken ct) =>
        {
            var res = await svc.ForceRefreshAccountAsync(req, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        group.MapPost("/revoke", async (RevokeAccountRequest req, MercadoPagoOAuthService svc, CancellationToken ct) =>
        {
            var res = await svc.RevokeAccountAsync(req, ct).ConfigureAwait(false);
            return res.Success ? Results.Ok(res) : Results.BadRequest(res);
        });

        return app;
    }

    private static string BuildDesktopDeepLink(string baseScheme, OAuthCallbackOutcome outcome)
    {
        var status = outcome.Success ? "ok" : "error";
        var qs = $"status={status}";
        if (outcome.SessionId.HasValue)
            qs += $"&sessionId={outcome.SessionId.Value:D}";
        if (outcome.MpUserId.HasValue)
            qs += $"&mpUserId={outcome.MpUserId.Value}";
        return $"{baseScheme}?{qs}";
    }

    private static string BuildCallbackHtml(OAuthCallbackOutcome outcome, string deepLink)
    {
        var title = outcome.Success ? "Cuenta Mercado Pago conectada" : "No se completó la vinculación";
        var body = outcome.Success
            ? $"Tu cuenta de Mercado Pago (#{outcome.MpUserId}) quedó vinculada con TakiOne POS. Puedes volver a la aplicación para continuar configurando tu Sucursal, Caja y Terminal Point."
            : WebUtility.HtmlEncode(outcome.ErrorMessage ?? "Ocurrió un error al validar la autorización.");
        var safeDeepLink = WebUtility.HtmlEncode(deepLink);

        return $$"""
        <!doctype html>
        <html lang="es">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1" />
          <title>{{title}} — TakiOne POS</title>
          <style>
            body { font-family: system-ui, -apple-system, Segoe UI, sans-serif; max-width: 520px; margin: 48px auto; padding: 24px; color: #111; }
            .card { border: 1px solid #d4d4d8; border-radius: 10px; padding: 24px; }
            .btn { display: inline-block; margin-top: 16px; padding: 10px 16px; background: #009ee3; color: #fff; text-decoration: none; border-radius: 6px; }
          </style>
        </head>
        <body>
          <div class="card">
            <h2>{{title}}</h2>
            <p>{{body}}</p>
            <a class="btn" href="{{safeDeepLink}}">Volver a TakiOne POS</a>
          </div>
          <script>
            setTimeout(function () { window.location.href = "{{safeDeepLink}}"; }, 250);
          </script>
        </body>
        </html>
        """;
    }
}
