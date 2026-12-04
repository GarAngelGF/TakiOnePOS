using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Modules.Inventory.Calculators;
using TakiOneWUI.Modules.Inventory.Services;

namespace TakiOneWUI.Modules.Inventory;

public static class DependencyInjection
{
    public static IServiceCollection AddInventoryModule(this IServiceCollection services)
    {
        services.AddTransient<CalculadoraMargenService>();
        services.AddTransient<DepartamentoService>();
        services.AddTransient<ProductoService>();
        services.AddTransient<StockService>();
        services.AddTransient<KardexService>();
        services.AddTransient<AlertaStockService>();
        services.AddTransient<ExcelInventoryImportService>();
        return services;
    }
}
