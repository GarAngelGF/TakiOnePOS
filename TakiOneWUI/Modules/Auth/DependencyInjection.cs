using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Modules.Auth.Services;

namespace TakiOneWUI.Modules.Auth;

public static class DependencyInjection
{
    public static IServiceCollection AddAuthModule(this IServiceCollection services)
    {
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddTransient<AdminPinVerifier>();
        services.AddTransient<SetupInicialService>();
        services.AddTransient<AuthService>();
        services.AddTransient<UsuarioService>();
        services.AddTransient<CajaConfigService>();
        return services;
    }
}
