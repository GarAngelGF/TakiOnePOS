using System.Diagnostics;
using TakiOneWUI.Infrastructure.MercadoPago.Gateway;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Infrastructure.MercadoPago.Auth;

/// <summary>
/// Orquestador seguro del lado escritorio para OAuth 2.0 + PKCE:
/// 1. Solicita inicio de sesión PKCE al backend confidencial (TakiOne.MpGateway.Api) — sin client_secret en desktop.
/// 2. Abre automáticamente el navegador predeterminado del sistema con la URL de autorización de Mercado Pago.
/// 3. Captura automáticamente el retorno vía protocolo takione:// y/o polling de estado en el backend (sin pegar code).
/// </summary>
public sealed class OAuthSelfServiceClient
{
    private readonly MercadoPagoGatewayClient _gateway;
    private readonly OAuthDesktopCallbackBroker _callbackBroker;

    public OAuthSelfServiceClient(
        MercadoPagoGatewayClient gateway,
        OAuthDesktopCallbackBroker callbackBroker)
    {
        _gateway = gateway;
        _callbackBroker = callbackBroker;
    }

    public async Task<Result<OAuthSessionStatusDto>> ConectarCuentaAutomaticoAsync(
        int negocioId,
        int sucursalId,
        int usuarioId,
        Func<Uri, Task<bool>>? browserLauncher = null,
        CancellationToken ct = default)
    {
        if (negocioId <= 0 || sucursalId <= 0 || usuarioId <= 0)
            return Result.Fail<OAuthSessionStatusDto>(ErrorCodes.ValidationError, "Sesión de negocio/sucursal/usuario inválida.");

        var startResult = await _gateway.StartOAuthAsync(negocioId, sucursalId, usuarioId, Environment.MachineName, ct).ConfigureAwait(false);
        if (startResult.IsFailure)
            return Result.Fail<OAuthSessionStatusDto>(startResult.ErrorCode!, startResult.ErrorMessage!);

        var start = startResult.Value!;
        if (!Uri.TryCreate(start.AuthorizationUrl, UriKind.Absolute, out var authUri))
            return Result.Fail<OAuthSessionStatusDto>(ErrorCodes.ExternalServiceUnavailable, "El backend devolvió una URL de autorización inválida.");

        var opened = browserLauncher is not null
            ? await browserLauncher(authUri).ConfigureAwait(false)
            : OpenSystemBrowser(authUri);

        if (!opened)
            return Result.Fail<OAuthSessionStatusDto>(ErrorCodes.ExternalServiceUnavailable, "No se pudo abrir el navegador predeterminado para iniciar sesión en Mercado Pago.");

        var remaining = start.ExpiresAtUtc - DateTime.UtcNow;
        if (remaining < TimeSpan.FromSeconds(15))
            remaining = TimeSpan.FromMinutes(10);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(remaining);

        try
        {
            var protocolTask = _callbackBroker.WaitForSessionAsync(start.SessionId, timeoutCts.Token);
            var pollTask = PollUntilTerminalStateAsync(start.SessionId, negocioId, timeoutCts.Token);

            await Task.WhenAny(protocolTask, pollTask).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return Result.Fail<OAuthSessionStatusDto>(ErrorCodes.ValidationError, "Vinculación cancelada por el usuario.");
        }
        catch (OperationCanceledException)
        {
            return Result.Fail<OAuthSessionStatusDto>(ErrorCodes.ExternalServiceUnavailable, "Tiempo de espera agotado esperando la autorización en Mercado Pago.");
        }

        var finalStatus = await _gateway.GetOAuthSessionStatusAsync(start.SessionId, negocioId, ct).ConfigureAwait(false);
        if (finalStatus.IsFailure)
            return finalStatus;

        var status = finalStatus.Value!;
        return status.Estado == "COMPLETADA"
            ? Result.Ok(status)
            : Result.Fail<OAuthSessionStatusDto>(status.CodigoError ?? ErrorCodes.Unauthorized, status.MensajeError ?? $"Estado final OAuth: {status.Estado}");
    }

    private async Task PollUntilTerminalStateAsync(Guid sessionId, int negocioId, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
            var check = await _gateway.GetOAuthSessionStatusAsync(sessionId, negocioId, ct).ConfigureAwait(false);
            if (check.IsSuccess && check.Value!.Estado is "COMPLETADA" or "ERROR" or "EXPIRADA" or "CANCELADA")
                return;
        }
    }

    private static bool OpenSystemBrowser(Uri uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = uri.AbsoluteUri,
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }
}
