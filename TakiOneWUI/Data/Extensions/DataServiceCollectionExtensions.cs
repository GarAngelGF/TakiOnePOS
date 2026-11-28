using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Data.Generated.Context;

namespace TakiOneWUI.Data.Extensions;

public static class DataServiceCollectionExtensions
{
    // Regla 4.2: Registro obligatorio de IDbContextFactory<TakiOneDbContext> para WinUI 3
    public static IServiceCollection AddTakiOneData(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContextFactory<TakiOneDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
            });
        });

        return services;
    }
}
