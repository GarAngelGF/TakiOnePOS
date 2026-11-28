namespace TakiOneWUI.Shared.Results;

public static class ResiliencePolicyDefaults
{
    public const int DefaultRetryCount = 2;
    public const int DefaultCircuitBreakerFailureThreshold = 3;
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan DefaultCircuitBreakDuration = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromMilliseconds(400);
}

public enum CircuitBreakerState
{
    Closed,
    Open,
    HalfOpen
}

/// <summary>
/// Política ligera de Circuit Breaker + Timeout + Retry para aislar fallos de red,
/// terminal Mercado Pago o periféricos sin bloquear operaciones críticas del POS.
/// </summary>
public sealed class ResiliencePipeline
{
    private readonly int _failureThreshold;
    private readonly TimeSpan _breakDuration;
    private readonly TimeSpan _timeout;
    private readonly int _retryCount;
    private readonly TimeSpan _retryDelay;
    private readonly object _syncRoot = new();

    private int _consecutiveFailures;
    private DateTimeOffset? _openedUntilUtc;

    public ResiliencePipeline(
        int failureThreshold = ResiliencePolicyDefaults.DefaultCircuitBreakerFailureThreshold,
        TimeSpan? breakDuration = null,
        TimeSpan? timeout = null,
        int retryCount = ResiliencePolicyDefaults.DefaultRetryCount,
        TimeSpan? retryDelay = null)
    {
        _failureThreshold = Math.Max(1, failureThreshold);
        _breakDuration = breakDuration ?? ResiliencePolicyDefaults.DefaultCircuitBreakDuration;
        _timeout = timeout ?? ResiliencePolicyDefaults.DefaultTimeout;
        _retryCount = Math.Max(0, retryCount);
        _retryDelay = retryDelay ?? ResiliencePolicyDefaults.DefaultRetryDelay;
    }

    public CircuitBreakerState State
    {
        get
        {
            lock (_syncRoot)
            {
                if (_openedUntilUtc is null)
                    return CircuitBreakerState.Closed;

                return DateTimeOffset.UtcNow < _openedUntilUtc.Value
                    ? CircuitBreakerState.Open
                    : CircuitBreakerState.HalfOpen;
            }
        }
    }

    public async Task<Result<T>> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        string unavailableErrorCode = ErrorCodes.ExternalServiceUnavailable,
        CancellationToken cancellationToken = default)
    {
        if (State == CircuitBreakerState.Open)
        {
            return Result.Fail<T>(
                unavailableErrorCode,
                "El servicio externo se encuentra temporalmente aislado (Circuit Breaker abierto). Intenta nuevamente en unos segundos o usa un método alternativo.");
        }

        Exception? lastException = null;

        for (var attempt = 0; attempt <= _retryCount; attempt++)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_timeout);

            try
            {
                var value = await operation(timeoutCts.Token).ConfigureAwait(false);
                RecordSuccess();
                return Result.Ok(value);
            }
            catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
            {
                return Result.Fail<T>(unavailableErrorCode, $"Operación cancelada: {ex.Message}");
            }
            catch (HttpRequestException ex) when (ex.StatusCode.HasValue && (int)ex.StatusCode.Value is >= 400 and < 500)
            {
                // Errores HTTP 4xx no son transitorios: no reintentar ni abrir el Circuit Breaker
                return Result.Fail<T>(unavailableErrorCode, $"Solicitud rechazada por el servicio externo (HTTP {(int)ex.StatusCode.Value}).");
            }
            catch (Exception ex)
            {
                lastException = ex;
                if (attempt < _retryCount)
                {
                    await Task.Delay(_retryDelay * (attempt + 1), cancellationToken).ConfigureAwait(false);
                }
            }
        }

        RecordFailure();
        return Result.Fail<T>(
            unavailableErrorCode,
            $"No se pudo completar la operación tras {_retryCount + 1} intento(s): {lastException?.Message}");
    }

    public void Reset()
    {
        lock (_syncRoot)
        {
            _consecutiveFailures = 0;
            _openedUntilUtc = null;
        }
    }

    private void RecordSuccess()
    {
        lock (_syncRoot)
        {
            _consecutiveFailures = 0;
            _openedUntilUtc = null;
        }
    }

    private void RecordFailure()
    {
        lock (_syncRoot)
        {
            _consecutiveFailures++;
            if (_consecutiveFailures >= _failureThreshold)
            {
                _openedUntilUtc = DateTimeOffset.UtcNow.Add(_breakDuration);
            }
        }
    }
}
