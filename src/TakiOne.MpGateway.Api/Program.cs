using Microsoft.EntityFrameworkCore;
using TakiOne.MpGateway.Api.Data;
using TakiOne.MpGateway.Api.Endpoints;
using TakiOne.MpGateway.Api.Options;
using TakiOne.MpGateway.Api.Services;
using TakiOne.MpGateway.Api.Security;

var builder = WebApplication.CreateBuilder(args);

var mpOptions = new MercadoPagoServerOptions();
builder.Configuration.GetSection(MercadoPagoServerOptions.SectionName).Bind(mpOptions);
builder.Services.AddSingleton(mpOptions);

var connectionString = builder.Configuration.GetConnectionString("TakiOneBD")
    ?? "Server=localhost;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContextFactory<MpGatewayDbContext>(opt => opt.UseSqlServer(connectionString));
builder.Services.AddSingleton<ISecretCipher, AesGcmSecretCipher>();

builder.Services.AddHttpClient(MercadoPagoOAuthService.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(15);
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(2)
});

builder.Services.AddHttpClient(MercadoPagoPointService.HttpClientName, client =>
{
    client.Timeout = TimeSpan.FromSeconds(20);
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(2)
});

builder.Services.AddScoped<MercadoPagoOAuthService>();
builder.Services.AddScoped<MercadoPagoPointService>();

var app = builder.Build();

// Middleware de protección para llamadas desde TakiOneWUI Desktop hacia el BFF cuando GatewayApiKey está configurado
app.Use(async (ctx, next) =>
{
    var path = ctx.Request.Path.Value ?? string.Empty;
    var isPublicCallback = path.Equals("/api/mp/oauth/callback", StringComparison.OrdinalIgnoreCase)
                        || path.Equals("/api/mp/webhooks", StringComparison.OrdinalIgnoreCase)
                        || path.Equals("/health", StringComparison.OrdinalIgnoreCase);

    if (!isPublicCallback && !string.IsNullOrWhiteSpace(mpOptions.GatewayApiKey))
    {
        if (!ctx.Request.Headers.TryGetValue("X-TakiOne-Gateway-Key", out var provided) ||
            !System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(provided.ToString()),
                System.Text.Encoding.UTF8.GetBytes(mpOptions.GatewayApiKey)))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { success = false, errorCode = "INVALID_GATEWAY_KEY", errorMessage = "Clave de gateway inválida." });
            return;
        }
    }

    await next();
});

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "TakiOne.MpGateway.Api", site = mpOptions.SiteIdDefault }));
app.MapMercadoPagoOAuthEndpoints();
app.MapMercadoPagoPointEndpoints();

app.Run();
