using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Modules.Suppliers.Services;

namespace TakiOneWUI.Modules.Suppliers;

public static class DependencyInjection
{
    public static IServiceCollection AddSuppliersModule(this IServiceCollection services)
    {
        services.AddTransient<ProveedorService>();
        services.AddTransient<OrdenCompraService>();
        return services;
    }
}
