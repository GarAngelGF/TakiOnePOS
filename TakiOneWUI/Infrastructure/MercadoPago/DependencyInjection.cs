using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Infrastructure.MercadoPago.Auth;
using TakiOneWUI.Infrastructure.MercadoPago.Gateway;
using TakiOneWUI.Infrastructure.MercadoPago.Services;
using TakiOneWUI.Shared.Abstractions;

namespace TakiOneWUI.Infrastructure.MercadoPago;

public static class DependencyInjection
{
    public static IServiceCollection AddMercadoPagoInfrastructure(
        this IServiceCollection services,
        MercadoPagoGatewayOptions? gatewayOptions = null)
    {
        services.AddSingleton(gatewayOptions ?? new MercadoPagoGatewayOptions());
        services.AddSingleton<TokenProtector>();
        services.AddSingleton<OAuthDesktopCallbackBroker>();
        services.AddSingleton<MercadoPagoGatewayClient>();
        services.AddTransient<OAuthSelfServiceClient>();
        services.AddTransient<IPaymentTerminalService, MercadoPagoTerminalService>();
        return services;
    }
}
