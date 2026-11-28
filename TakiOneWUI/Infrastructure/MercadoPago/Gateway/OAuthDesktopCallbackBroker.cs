using System.Collections.Concurrent;

namespace TakiOneWUI.Infrastructure.MercadoPago.Gateway;

public sealed record OAuthProtocolCallbackNotification(
    Guid SessionId,
    string Status,
    long? MpUserId);

/// <summary>
/// Recibe automáticamente la activación por protocolo custom (takione://mp/oauth-done?sessionId=...)
/// enviada por TakiOne.MpGateway.Api tras completar el callback HTTPS de Mercado Pago.
/// Nunca transporta tokens ni authorization_code.
/// </summary>
public sealed class OAuthDesktopCallbackBroker
{
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<OAuthProtocolCallbackNotification>> _waiters = new();

    public Task<OAuthProtocolCallbackNotification> WaitForSessionAsync(Guid sessionId, CancellationToken ct)
    {
        var tcs = _waiters.GetOrAdd(
            sessionId,
            _ => new TaskCompletionSource<OAuthProtocolCallbackNotification>(TaskCreationOptions.RunContinuationsAsynchronously));

        if (ct.CanBeCanceled)
        {
            ct.Register(() =>
            {
                if (_waiters.TryRemove(sessionId, out var pending))
                    pending.TrySetCanceled(ct);
            });
        }

        return tcs.Task;
    }

    public bool TryHandleProtocolUri(Uri? uri)
    {
        if (uri is null || !string.Equals(uri.Scheme, "takione", StringComparison.OrdinalIgnoreCase))
            return false;

        var query = ParseQueryString(uri.Query);
        if (!query.TryGetValue("sessionId", out var sessionIdRaw) || !Guid.TryParse(sessionIdRaw, out var sessionId))
            return false;

        query.TryGetValue("status", out var status);
        long? mpUserId = null;
        if (query.TryGetValue("mpUserId", out var mpUserRaw) && long.TryParse(mpUserRaw, out var parsedId))
            mpUserId = parsedId;

        var notification = new OAuthProtocolCallbackNotification(sessionId, status ?? "ok", mpUserId);
        if (_waiters.TryRemove(sessionId, out var tcs))
        {
            tcs.TrySetResult(notification);
        }

        return true;
    }

    private static Dictionary<string, string> ParseQueryString(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(query))
            return result;

        var trimmed = query.TrimStart('?');
        foreach (var pair in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = pair.IndexOf('=');
            if (idx <= 0) continue;
            var key = Uri.UnescapeDataString(pair[..idx]);
            var val = Uri.UnescapeDataString(pair[(idx + 1)..]);
            result[key] = val;
        }

        return result;
    }
}
