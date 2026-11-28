using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;

namespace TakiOneWUI.Shared;

public static class DependencyInjection
{
    public static IServiceCollection AddTakiOneShared(this IServiceCollection services)
    {
        services.AddSingleton<ISessionContext, SessionContext>();
        services.AddSingleton<IEventBus, InMemoryEventBus>();
        return services;
    }
}
