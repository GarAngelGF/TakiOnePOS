using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.Orders;
using TakiOneWUI.Modules.Sales.PurchasesReturns;
using TakiOneWUI.Modules.Sales.Sales;

namespace TakiOneWUI.Modules.Sales;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesModule(this IServiceCollection services)
    {
        services.AddTransient<CorteCajaService>();
        services.AddTransient<AperturaCajonService>();
        services.AddTransient<AccesoRapidoPosService>();
        services.AddTransient<CategoriasMovimientoService>();
        services.AddTransient<FlujoEfectivoService>();
        services.AddTransient<GastosRecurrentesService>();
        services.AddTransient<VentaMostradorService>();
        services.AddTransient<PedidoClienteService>();
        services.AddTransient<CompraService>();
        services.AddTransient<DevolucionService>();
        return services;
    }
}
