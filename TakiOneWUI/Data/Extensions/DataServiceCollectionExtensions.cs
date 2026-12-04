using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Initialization;

namespace TakiOneWUI.Data.Extensions;

public static class DataServiceCollectionExtensions
{
    // Regla 4.2: Registro obligatorio de IDbContextFactory<TakiOneDbContext> para WinUI 3.
    // Se usa la estrategia de ejecución estándar (sin SqlServerRetryingExecutionStrategy) para soportar
    // transacciones explícitas ACID (BeginTransactionAsync) en ventas, pedidos, caja y setup inicial.
    public static IServiceCollection AddTakiOneData(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContextFactory<TakiOneDbContext>(options =>
        {
            options.UseSqlServer(connectionString);
        });

        services.AddSingleton<DatabaseInitializerService>();

        return services;
    }
}
