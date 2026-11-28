using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TakiOne.MpGateway.Api.Data;
using TakiOne.MpGateway.Api.Options;
using TakiOne.MpGateway.Api.Security;
using TakiOne.MpGateway.Api.Services;
using TakiOneWUI.Infrastructure.MercadoPago.Auth;
using TakiOneWUI.Infrastructure.MercadoPago.Gateway;
using TakiOneWUI.Infrastructure.MercadoPago.Services;
using TakiOneWUI.Infrastructure.Platform.Logging;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Results;
using Xunit;

namespace TakiOne.Tests.Unit.MercadoPago;

public sealed class OAuthPkceSecurityAndPointTests
{
    [Fact]
    public void PkceGenerator_ProducesRfc7636CompliantS256Artifacts()
    {
        var a = PkceGenerator.Generate();
        var b = PkceGenerator.Generate();

        Assert.Equal(64, a.State.Length);
        Assert.NotEqual(a.State, b.State);
        Assert.Equal("S256", a.CodeChallengeMethod);
        Assert.InRange(a.CodeVerifier.Length, 43, 128);
        Assert.DoesNotContain('=', a.CodeVerifier);
        Assert.DoesNotContain('+', a.CodeVerifier);
        Assert.DoesNotContain('/', a.CodeVerifier);

        var expectedChallenge = PkceGenerator.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(a.CodeVerifier)));
        Assert.Equal(expectedChallenge, a.CodeChallenge);
    }

    [Fact]
    public void AesGcmSecretCipher_EncryptsWithRandomNonce_DetectsTampering_AndSupportsKeyRotation()
    {
        var keyV1 = RandomNumberGenerator.GetBytes(32);
        var keyV2 = RandomNumberGenerator.GetBytes(32);

        var cipherV1 = new AesGcmSecretCipher("v1", keyV1);
        const string token = "APP_USR-9999999999-secret-token-value";

        var enc1 = cipherV1.Encrypt(token);
        var enc2 = cipherV1.Encrypt(token);

        Assert.Equal("AES256-GCM", enc1.Algorithm);
        Assert.Equal("v1", enc1.KeyVersion);
        Assert.NotEqual(enc1.CipherText, enc2.CipherText);
        Assert.Equal(token, cipherV1.Decrypt(enc1.CipherText, enc1.KeyVersion));

        // Alterar un byte debe fallar verificación de tag GCM
        var tampered = (byte[])enc1.CipherText.Clone();
        tampered[^1] ^= 0xFF;
        Assert.ThrowsAny<CryptographicException>(() => cipherV1.Decrypt(tampered, enc1.KeyVersion));

        // Rotación v1 -> v2 descifra secretos v1 antiguos y cifra nuevos con v2
        var rotated = new AesGcmSecretCipher("v2", new Dictionary<string, byte[]>
        {
            ["v1"] = keyV1,
            ["v2"] = keyV2
        });
        Assert.Equal(token, rotated.Decrypt(enc1.CipherText, "v1"));
        var encV2 = rotated.Encrypt(token);
        Assert.Equal("v2", encV2.KeyVersion);
        Assert.Equal(token, rotated.Decrypt(encV2.CipherText, "v2"));
    }

    [Fact]
    public void SecretRedactors_MaskTokensClientSecretsCodesAndBearerHeaders()
    {
        const string raw =
            "Authorization: Bearer eyJhbGciOiJIUzI1NiJ9.abc " +
            "url=https://api.example.com/callback?code=TG-1234567890abcdef&state=ok " +
            "{\"access_token\":\"APP_USR-1234567890-xyz\",\"refresh_token\":\"TG-abcdef123456\",\"client_secret\":\"super-secret-999\",\"code_verifier\":\"verif123\"}";

        var serverRedacted = SecretRedactor.Redact(raw);
        var desktopRedacted = SecretSanitizer.Redact(raw);

        foreach (var redacted in new[] { serverRedacted, desktopRedacted })
        {
            Assert.DoesNotContain("eyJhbGciOiJIUzI1NiJ9", redacted);
            Assert.DoesNotContain("TG-1234567890abcdef", redacted);
            Assert.DoesNotContain("APP_USR-1234567890-xyz", redacted);
            Assert.DoesNotContain("super-secret-999", redacted);
            Assert.DoesNotContain("verif123", redacted);
            Assert.Contains("Bearer [REDACTED]", redacted);
            Assert.Contains("[REDACTED]", redacted);
        }
    }

    [Fact]
    public void MercadoPagoServerOptions_EnforcesHttpsRedirectUriAndRequiredSecrets()
    {
        var insecure = new MercadoPagoServerOptions
        {
            ClientId = "123456",
            ClientSecret = "secret",
            RedirectUri = "http://localhost:51789/mp/callback"
        };
        Assert.False(insecure.ValidateForOAuth().IsValid);

        var missingSecret = new MercadoPagoServerOptions
        {
            ClientId = "123456",
            ClientSecret = "",
            RedirectUri = "https://pos.mitienda.mx/api/mp/oauth/callback"
        };
        Assert.False(missingSecret.ValidateForOAuth().IsValid);

        var valid = new MercadoPagoServerOptions
        {
            ClientId = "123456",
            ClientSecret = "secret-only-on-server",
            RedirectUri = "https://pos.mitienda.mx/api/mp/oauth/callback",
            AuthBaseUrl = "https://auth.mercadopago.com.mx/authorization"
        };
        Assert.True(valid.ValidateForOAuth().IsValid);
    }

    [Fact]
    public async Task OAuthDesktopCallbackBroker_CapturesTakioneProtocolUriAutomatically()
    {
        var broker = new OAuthDesktopCallbackBroker();
        var sessionId = Guid.NewGuid();

        var waitTask = broker.WaitForSessionAsync(sessionId, TestContext.Current.CancellationToken);

        Assert.False(broker.TryHandleProtocolUri(new Uri("https://example.com/?sessionId=" + sessionId)));
        Assert.True(broker.TryHandleProtocolUri(new Uri($"takione://mp/oauth-done?status=ok&sessionId={sessionId:D}&mpUserId=55443322")));

        var notification = await waitTask;
        Assert.Equal(sessionId, notification.SessionId);
        Assert.Equal("ok", notification.Status);
        Assert.Equal(55443322L, notification.MpUserId);
    }

    [Theory]
    [InlineData("created", null, "OPEN")]
    [InlineData("at_terminal", null, "AT_TERMINAL")]
    [InlineData("action_required", null, "ACTION_REQUIRED")]
    [InlineData("processed", "approved", "FINISHED")]
    [InlineData("processed", "pending", "PROCESSED")]
    [InlineData("canceled", null, "CANCELED")]
    [InlineData("expired", null, "EXPIRED")]
    [InlineData("failed", null, "FAILED")]
    [InlineData("refunded", null, "REFUNDED")]
    public void OrdersApiStatusNormalization_MapsOfficialMercadoPagoStatuses(string orderStatus, string? paymentStatus, string expected)
    {
        Assert.Equal(expected, MercadoPagoPointService.NormalizeOrderStatus(orderStatus, paymentStatus));
    }

    [Fact]
    public async Task ResiliencePipeline_DoesNotRetryOrOpenCircuitOnHttp4xx()
    {
        var pipeline = new ResiliencePipeline(failureThreshold: 2, retryCount: 2, retryDelay: TimeSpan.FromMilliseconds(1));
        var attempts = 0;

        var res = await pipeline.ExecuteAsync<string>(_ =>
        {
            attempts++;
            throw new HttpRequestException("Unauthorized", null, HttpStatusCode.Unauthorized);
        }, ErrorCodes.PaymentTerminalUnavailable, TestContext.Current.CancellationToken);

        Assert.True(res.IsFailure);
        Assert.Equal(1, attempts);
        Assert.Equal(CircuitBreakerState.Closed, pipeline.State);
    }

    [Fact]
    public async Task DesktopOAuthOrchestrator_OpensBrowserAndCompletesAutomaticallyViaProtocolWithoutSecretsOrManualCode()
    {
        var sessionId = Guid.NewGuid();
        var broker = new OAuthDesktopCallbackBroker();
        Uri? launchedUri = null;

        using var handler = new StubHttpMessageHandler(req =>
        {
            var path = req.RequestUri!.PathAndQuery;
            if (req.Method == HttpMethod.Post && path == "/api/mp/oauth/start")
            {
                return JsonOk(new
                {
                    success = true,
                    data = new
                    {
                        sessionId,
                        authorizationUrl = "https://auth.mercadopago.com.mx/authorization?client_id=APP1&response_type=code&platform_id=mp&state=abc&redirect_uri=https%3A%2F%2Fpos.mx%2Fcallback&code_challenge=xyz&code_challenge_method=S256",
                        expiresAtUtc = DateTime.UtcNow.AddMinutes(10)
                    }
                });
            }

            if (req.Method == HttpMethod.Get && path.StartsWith($"/api/mp/oauth/sessions/{sessionId:D}/status", StringComparison.OrdinalIgnoreCase))
            {
                return JsonOk(new
                {
                    success = true,
                    data = new
                    {
                        sessionId,
                        estado = "COMPLETADA",
                        mpUserId = 88776655L,
                        expiresAtUtc = DateTime.UtcNow.AddMinutes(10),
                        completedAtUtc = DateTime.UtcNow
                    }
                });
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:7145/") };
        using var gateway = new MercadoPagoGatewayClient(new MercadoPagoGatewayOptions("https://localhost:7145"), http);
        var orchestrator = new OAuthSelfServiceClient(gateway, broker);

        var res = await orchestrator.ConectarCuentaAutomaticoAsync(
            negocioId: 1,
            sucursalId: 1,
            usuarioId: 1,
            browserLauncher: uri =>
            {
                launchedUri = uri;
                // Simular retorno automático del navegador desde TakiOne.MpGateway.Api
                broker.TryHandleProtocolUri(new Uri($"takione://mp/oauth-done?status=ok&sessionId={sessionId:D}&mpUserId=88776655"));
                return Task.FromResult(true);
            },
            ct: TestContext.Current.CancellationToken);

        Assert.True(res.IsSuccess);
        Assert.NotNull(launchedUri);
        Assert.Contains("auth.mercadopago.com.mx/authorization", launchedUri!.AbsoluteUri);
        Assert.Contains("code_challenge_method=S256", launchedUri.AbsoluteUri);
        Assert.DoesNotContain("client_secret", launchedUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("COMPLETADA", res.Value!.Estado);
        Assert.Equal(88776655L, res.Value.MpUserId);
    }

    [Fact]
    public async Task MercadoPagoTerminalService_UsesOrdersApiViaGatewayForCreateStatusAndCancel()
    {
        var intencionId = Guid.NewGuid();
        var pathsCalled = new List<string>();

        using var handler = new StubHttpMessageHandler(req =>
        {
            pathsCalled.Add($"{req.Method.Method} {req.RequestUri!.AbsolutePath}");
            if (req.Method == HttpMethod.Post && req.RequestUri.AbsolutePath == "/api/mp/orders")
            {
                return JsonOk(new
                {
                    success = true,
                    data = new
                    {
                        intencionPagoId = intencionId,
                        mpOrderId = "ORD01TEST123",
                        mpOrderPaymentId = (string?)null,
                        mpPaymentId = (long?)null,
                        estado = "AT_TERMINAL",
                        tipoTarjeta = (string?)null,
                        ultimos4Digitos = (string?)null,
                        apiVersion = "ORDERS_V1"
                    }
                });
            }

            if (req.Method == HttpMethod.Get && req.RequestUri.AbsolutePath == $"/api/mp/orders/{intencionId:D}")
            {
                return JsonOk(new
                {
                    success = true,
                    data = new
                    {
                        intencionPagoId = intencionId,
                        mpOrderId = "ORD01TEST123",
                        mpOrderPaymentId = "PAY01TEST999",
                        mpPaymentId = (long?)null,
                        estado = "FINISHED",
                        tipoTarjeta = "credit_card",
                        ultimos4Digitos = "4242",
                        apiVersion = "ORDERS_V1"
                    }
                });
            }

            if (req.Method == HttpMethod.Post && req.RequestUri.AbsolutePath == $"/api/mp/orders/{intencionId:D}/cancel")
            {
                return JsonOk(new
                {
                    success = true,
                    data = new
                    {
                        intencionPagoId = intencionId,
                        mpOrderId = "ORD01TEST123",
                        mpOrderPaymentId = (string?)null,
                        mpPaymentId = (long?)null,
                        estado = "CANCELED",
                        tipoTarjeta = (string?)null,
                        ultimos4Digitos = (string?)null,
                        apiVersion = "ORDERS_V1"
                    }
                });
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:7145/") };
        using var gateway = new MercadoPagoGatewayClient(new MercadoPagoGatewayOptions("https://localhost:7145"), http);
        var terminalSvc = new MercadoPagoTerminalService(gateway);

        var created = await terminalSvc.EnviarCobroAsync(
            new PaymentIntentRequest(1, 1, "VENTA", 250.50m, "Ticket #10"),
            TestContext.Current.CancellationToken);

        Assert.True(created.IsSuccess);
        Assert.Equal("ORD01TEST123", created.Value!.MpPaymentIntentId);
        Assert.Equal("AT_TERMINAL", created.Value.Estado);
        Assert.Equal("ORDERS_V1", created.Value.ApiVersion);

        var status = await terminalSvc.ConsultarEstadoIntencionAsync(intencionId, TestContext.Current.CancellationToken);
        Assert.True(status.IsSuccess);
        Assert.Equal("FINISHED", status.Value!.Estado);
        Assert.Equal("PAY01TEST999", status.Value.MpOrderPaymentId);
        Assert.Equal("credit_card", status.Value.TipoTarjeta);
        Assert.Equal("4242", status.Value.Ultimos4Digitos);

        var canceled = await terminalSvc.CancelarIntencionAsync(intencionId, TestContext.Current.CancellationToken);
        Assert.True(canceled.IsSuccess);
        Assert.Equal(3, pathsCalled.Count);
    }

    [Fact]
    public void MpGatewayDbContext_ModelBuildsCleanlyWithAllTables()
    {
        var options = new DbContextOptionsBuilder<MpGatewayDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;")
            .Options;

        using var db = new MpGatewayDbContext(options);
        Assert.Equal(11, db.Model.GetEntityTypes().Count());
    }

    private static HttpResponseMessage JsonOk(object body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
    };

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
