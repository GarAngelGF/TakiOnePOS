using Microsoft.Extensions.DependencyInjection;

namespace TakiOneWUI.Modules.Promotions;

public static class DependencyInjection
{
    public static IServiceCollection AddPromotionsModule(this IServiceCollection services)
    {
        return services;
    }
}
