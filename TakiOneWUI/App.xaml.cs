using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using TakiOneWUI.Data.Extensions;
using TakiOneWUI.Infrastructure.Hardware;
using TakiOneWUI.Infrastructure.MercadoPago;
using TakiOneWUI.Infrastructure.MercadoPago.Gateway;
using TakiOneWUI.Infrastructure.Platform;
using TakiOneWUI.Infrastructure.Platform.Configuration;
using TakiOneWUI.Modules.Auth;
using TakiOneWUI.Modules.Inventory;
using TakiOneWUI.Modules.Promotions;
using TakiOneWUI.Modules.Reports;
using TakiOneWUI.Modules.Sales;
using TakiOneWUI.Modules.Suppliers;
using TakiOneWUI.Presentation;
using TakiOneWUI.Presentation.Views.Startup;
using TakiOneWUI.Shared;
using Windows.ApplicationModel.Activation;

namespace TakiOneWUI;

// Composition Root: DI centralizado de todas las capas, configuración persistente en %LocalAppData%\TakiOne
// e inicialización automática de TakiOneBD antes de abrir la ventana principal.
public partial class App : Application
{
    private Window? _window;
    private StartupWindow? _startupWindow;

    public static Window? MainAppWindow { get; private set; }

    public static IServiceProvider Services { get; private set; } = null!;

    public App()
    {
        InitializeComponent();

        ReloadServicesFromUserConfig();

        UnhandledException += OnAppUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    public static TakiOneAppSettings ReloadServicesFromUserConfig()
    {
        var configService = new AppConfigurationService();
        var settings = configService.LoadSettings();
        Services = ConfigureServices(settings.ConnectionString, settings.GatewayOptions);
        return settings;
    }

    public static ServiceProvider ConfigureServices(
        string connectionString,
        MercadoPagoGatewayOptions? gatewayOptions = null)
    {
        var services = new ServiceCollection();

        services.AddTakiOneShared();
        services.AddTakiOneData(connectionString);
        services.AddPlatformInfrastructure();
        services.AddHardwareInfrastructure();
        services.AddMercadoPagoInfrastructure(gatewayOptions);

        services.AddAuthModule();
        services.AddInventoryModule();
        services.AddPromotionsModule();
        services.AddSalesModule();
        services.AddSuppliersModule();
        services.AddReportsModule();
        services.AddPresentation();

        return services.BuildServiceProvider();
    }

    public static T GetRequiredService<T>() where T : notnull =>
        Services.GetRequiredService<T>();

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        TryAttachProtocolActivation();

        _startupWindow = new StartupWindow(AbrirVentanaPrincipal);
        MainAppWindow = _startupWindow;
        _startupWindow.Activate();
    }

    private void AbrirVentanaPrincipal()
    {
        _window = new MainWindow();
        MainAppWindow = _window;
        _window.Activate();

        _startupWindow?.Close();
        _startupWindow = null;
    }

    private static void TryAttachProtocolActivation()
    {
        try
        {
            var current = AppInstance.GetCurrent();
            var activated = current.GetActivatedEventArgs();
            DispatchProtocolIfPresent(activated);
            current.Activated += (_, e) => DispatchProtocolIfPresent(e);
        }
        catch
        {
            // En escenarios unpackaged o de prueba sin registro MSIX, el polling del BFF actúa como fallback automático.
        }
    }

    private static void DispatchProtocolIfPresent(AppActivationArguments? args)
    {
        if (args?.Kind == ExtendedActivationKind.Protocol && args.Data is IProtocolActivatedEventArgs protocolArgs)
        {
            var broker = Services?.GetService<OAuthDesktopCallbackBroker>();
            broker?.TryHandleProtocolUri(protocolArgs.Uri);
        }
    }

    private static void OnAppUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        LogFatal("UI UnhandledException", e.Exception);
        e.Handled = true;
    }

    private static void OnDomainUnhandledException(object sender, System.UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            LogFatal("AppDomain UnhandledException", ex);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogFatal("TaskScheduler UnobservedTaskException", e.Exception);
        e.SetObserved();
    }

    private static void LogFatal(string source, Exception exception)
    {
        try
        {
            var logger = Services?.GetService<ILoggerFactory>()?.CreateLogger<App>();
            logger?.LogCritical(exception, "Excepción global capturada ({Source}).", source);
        }
        catch
        {
            // Evitar fallo secundario al registrar error fatal
        }
    }
}
