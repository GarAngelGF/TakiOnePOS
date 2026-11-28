using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace TakiOneWUI.Infrastructure.Platform.Logging;

/// <summary>
/// Redacta cualquier credencial o token sensible antes de escribir trazas en disco.
/// </summary>
public static partial class SecretSanitizer
{
    public static string Redact(string? input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        var sanitized = BearerRegex().Replace(input, "Bearer [REDACTED]");
        sanitized = MpTokenPrefixRegex().Replace(sanitized, "[REDACTED_MP_TOKEN]");
        sanitized = JsonSecretFieldRegex().Replace(sanitized, "$1\"[REDACTED]\"");
        sanitized = QuerySecretRegex().Replace(sanitized, "$1=[REDACTED]");
        return sanitized;
    }

    [GeneratedRegex(@"Bearer\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase)]
    private static partial Regex BearerRegex();

    [GeneratedRegex(@"\b(?:APP_USR|TEST|TG)-[A-Za-z0-9\-_]{8,}\b", RegexOptions.IgnoreCase)]
    private static partial Regex MpTokenPrefixRegex();

    [GeneratedRegex(@"(""(?:access_token|refresh_token|client_secret|code_verifier|authorization_code|code)""\s*:\s*)""[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex JsonSecretFieldRegex();

    [GeneratedRegex(@"([?&](?:code|client_secret|access_token|refresh_token|code_verifier))=([^&\s""']+)", RegexOptions.IgnoreCase)]
    private static partial Regex QuerySecretRegex();
}

/// <summary>
/// Configuración centralizada de logging estructurado en archivos JSON Lines diarios
/// dentro de %LocalAppData%\TakiOnePOS\logs\ con redacción obligatoria de secretos.
/// </summary>
public static class SerilogConfiguration
{
    public static string ObtenerDirectorioLogs()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(string.IsNullOrWhiteSpace(baseDir) ? AppContext.BaseDirectory : baseDir, "TakiOnePOS", "logs");
    }

    public static ILoggingBuilder ConfigureTakiOneLogging(this ILoggingBuilder builder)
    {
        builder.SetMinimumLevel(LogLevel.Information);
        builder.AddProvider(new JsonFileLoggerProvider(ObtenerDirectorioLogs()));
        return builder;
    }

    private sealed class JsonFileLoggerProvider : ILoggerProvider
    {
        private readonly string _logDir;
        private readonly object _writeLock = new();

        public JsonFileLoggerProvider(string logDir)
        {
            _logDir = logDir;
        }

        public ILogger CreateLogger(string categoryName) => new JsonFileLogger(categoryName, _logDir, _writeLock);

        public void Dispose()
        {
        }
    }

    private sealed class JsonFileLogger(string categoryName, string logDir, object writeLock) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            try
            {
                var safeMessage = SecretSanitizer.Redact(formatter(state, exception));
                var safeException = exception is null ? null : SecretSanitizer.Redact(exception.ToString());

                var line = JsonSerializer.Serialize(new
                {
                    ts = DateTime.UtcNow,
                    level = logLevel.ToString(),
                    category = categoryName,
                    message = safeMessage,
                    exception = safeException
                });

                lock (writeLock)
                {
                    Directory.CreateDirectory(logDir);
                    var path = Path.Combine(logDir, $"takione-{DateTime.UtcNow:yyyyMMdd}.jsonl");
                    File.AppendAllText(path, line + Environment.NewLine);
                }
            }
            catch
            {
                // El logging nunca debe interrumpir una operación del POS
            }
        }
    }
}
