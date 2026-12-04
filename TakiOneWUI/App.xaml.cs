using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using TakiOneWUI.Data.Extensions;
using TakiOneWUI.Infrastructure.Hardware;
using TakiOneWUI.Infrastructure.MercadoPago;
using TakiOneWUI.Infrastructure.MercadoPago.Gateway;
using TakiOneWUI.Infrastructure.Platform;
using TakiOneWUI.Modules.Auth;
using TakiOneWUI.Modules.Inventory;
using TakiOneWUI.Modules.Promotions;
using TakiOneWUI.Modules.Reports;
using TakiOneWUI.Modules.Sales;
using TakiOneWUI.Modules.Suppliers;
using TakiOneWUI.Presentation;
using TakiOneWUI.Shared;
using Windows.ApplicationModel.Activation;

namespace TakiOneWUI;

// Composition Root: DI centralizado de todas las capas, lectura de appsettings.json y manejo global de excepciones.
public partial class App : Application
{
    private const string FallbackConnectionString =
        @"Server=localhost;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;";

    private Window? _window;

    public static Window? MainAppWindow { get; private set; }

    public static IServiceProvider Services { get; private set; } = null!;

    public App()
    {
        InitializeComponent();

        var (connectionString, gatewayOptions) = ResolveAppSettings();
        Services = ConfigureServices(connectionString, gatewayOptions);

        UnhandledException += OnAppUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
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

        _window = new MainWindow();
        MainAppWindow = _window;
        _window.Activate();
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

    private static (string ConnectionString, MercadoPagoGatewayOptions GatewayOptions) ResolveAppSettings()
    {
        var connectionString = FallbackConnectionString;
        var baseUrl = "https://localhost:7145";
        string? apiKey = null;

        try
        {
            var settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (File.Exists(settingsPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
                if (doc.RootElement.TryGetProperty("ConnectionStrings", out var csSection) &&
                    csSection.TryGetProperty("TakiOneBD", out var csValue) &&
                    !string.IsNullOrWhiteSpace(csValue.GetString()))
                {
                    connectionString = csValue.GetString()!;
                }

                if (doc.RootElement.TryGetProperty("MercadoPagoGateway", out var mpSection))
                {
                    if (mpSection.TryGetProperty("BaseUrl", out var urlVal) && !string.IsNullOrWhiteSpace(urlVal.GetString()))
                        baseUrl = urlVal.GetString()!;

                    if (mpSection.TryGetProperty("GatewayApiKey", out var keyVal) && !string.IsNullOrWhiteSpace(keyVal.GetString()))
                        apiKey = keyVal.GetString();
                }
            }
        }
        catch
        {
            // Degradación segura a valores locales por defecto
        }

        return (connectionString, new MercadoPagoGatewayOptions(baseUrl, apiKey));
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
