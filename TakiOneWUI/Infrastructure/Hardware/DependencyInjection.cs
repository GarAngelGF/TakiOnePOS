using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Infrastructure.Hardware.Barcodes;
using TakiOneWUI.Infrastructure.Hardware.Printing;
using TakiOneWUI.Infrastructure.Hardware.System;
using TakiOneWUI.Shared.Abstractions;

namespace TakiOneWUI.Infrastructure.Hardware;

public static class DependencyInjection
{
    public static IServiceCollection AddHardwareInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IBarcodeGeneratorService, GeneradorCodigoBarrasService>();
        services.AddSingleton<TicketBuilder>();
        services.AddSingleton<DrawerTrigger>();
        services.AddSingleton<SpoolerPrinter>();
        services.AddSingleton<IPrinterService, EscPosPrinter>();
        services.AddSingleton<IWindowsStartupService, WindowsStartupService>();
        return services;
    }
}
