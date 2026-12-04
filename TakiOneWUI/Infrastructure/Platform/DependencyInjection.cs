using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Infrastructure.Platform.Configuration;
using TakiOneWUI.Infrastructure.Platform.Licensing;
using TakiOneWUI.Infrastructure.Platform.Logging;
using TakiOneWUI.Infrastructure.Platform.Storage;
using TakiOneWUI.Infrastructure.Platform.Sync;
using TakiOneWUI.Infrastructure.Platform.Updates;
using TakiOneWUI.Shared.Abstractions;

namespace TakiOneWUI.Infrastructure.Platform;

public static class DependencyInjection
{
    public static IServiceCollection AddPlatformInfrastructure(this IServiceCollection services)
    {
        services.AddLogging(builder => builder.ConfigureTakiOneLogging());
        services.AddSingleton<AppConfigurationService>();
        services.AddTransient<ILicenseService, LicenseService>();
        services.AddSingleton<ILocalImageStorageService, LocalImageStorageService>();
        services.AddSingleton<ISyncService, MultiBranchSyncService>();
        services.AddSingleton<IAutoUpdateService, AutoUpdateService>();
        return services;
    }
}
