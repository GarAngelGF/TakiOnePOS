using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Modules.Promotions.Engine;
using TakiOneWUI.Modules.Promotions.Services;

namespace TakiOneWUI.Modules.Promotions;

public static class DependencyInjection
{
    public static IServiceCollection AddPromotionsModule(this IServiceCollection services)
    {
        services.AddSingleton<IPromotionRule, PorcentajePromotionStrategy>();
        services.AddSingleton<IPromotionRule, MontoFijoPromotionStrategy>();
        services.AddSingleton<IPromotionRule, NxMPromotionStrategy>();
        services.AddSingleton<IPromotionRule, RegaloCompraPromotionStrategy>();

        services.AddTransient<PromocionService>();
        services.AddTransient<EvaluadorPromocionesService>();
        return services;
    }
}
