using Microsoft.Extensions.DependencyInjection;

namespace TakiOneWUI.Modules.Auth;

public static class DependencyInjection
{
    public static IServiceCollection AddAuthModule(this IServiceCollection services)
    {
        return services;
    }
}
