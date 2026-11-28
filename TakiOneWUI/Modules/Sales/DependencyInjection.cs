using Microsoft.Extensions.DependencyInjection;

namespace TakiOneWUI.Modules.Sales;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesModule(this IServiceCollection services)
    {
        return services;
    }
}
