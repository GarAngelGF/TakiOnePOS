using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using TakiOneWUI.Data.Initialization;
using TakiOneWUI.Infrastructure.Platform.Configuration;
using Windows.Graphics;

namespace TakiOneWUI.Presentation.Views.Startup;

public sealed partial class StartupWindow : Window
{
    private readonly Action _onInitializedReady;

    public StartupWindow(Action onInitializedReady)
    {
        InitializeComponent();
        _onInitializedReady = onInitializedReady;

        ConfigurarVentana();
        Closed += (_, _) => { };
        _ = EjecutarInicializacionAsync();
    }

    private void ConfigurarVentana()
    {
        try
        {
            const int targetW = 580;
            const int targetH = 420;
            AppWindow.Resize(new SizeInt32(targetW, targetH));

            var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (displayArea is not null)
            {
                var x = displayArea.WorkArea.X + (displayArea.WorkArea.Width - targetW) / 2;
                var y = displayArea.WorkArea.Y + (displayArea.WorkArea.Height - targetH) / 2;
                AppWindow.Move(new PointInt32(x, y));
            }

            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            if (File.Exists(iconPath))
                AppWindow.SetIcon(iconPath);
        }
        catch
        {
            // Continuar con tamaño e icono por defecto en entornos restringidos
        }
    }

    private async Task EjecutarInicializacionAsync()
    {
        LoadingPanel.Visibility = Visibility.Visible;
        ErrorPanel.Visibility = Visibility.Collapsed;
        TitleText.Text = "Preparando entorno y base de datos...";
        InitProgressRing.IsActive = true;

        var settings = App.ReloadServicesFromUserConfig();
        var initializer = App.GetRequiredService<DatabaseInitializerService>();

        var progress = new Progress<string>(msg =>
        {
            DispatcherQueue.TryEnqueue(() => StatusText.Text = msg);
        });

        var result = await initializer.InitializeAsync(settings.ConnectionString, progress: progress);
        if (result.IsFailure)
        {
            InitProgressRing.IsActive = false;
            LoadingPanel.Visibility = Visibility.Collapsed;
            ErrorPanel.Visibility = Visibility.Visible;
            TitleText.Text = "Se requiere configurar SQL Server";
            ErrorInfoBar.Message = result.ErrorMessage ?? "No fue posible conectar con SQL Server.";
            ConfigPathHintText.Text = $"Archivo de configuración persistente:\n{settings.ConfigFilePath}";
            return;
        }

        _onInitializedReady();
    }

    private async void OnRetryClick(object sender, RoutedEventArgs e)
    {
        RetryBtn.IsEnabled = false;
        try
        {
            await EjecutarInicializacionAsync();
        }
        finally
        {
            RetryBtn.IsEnabled = true;
        }
    }

    private void OnOpenConfigFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var configService = new AppConfigurationService();
            configService.EnsureUserConfigurationExists();
            Process.Start(new ProcessStartInfo("explorer.exe", configService.ConfigDirectory)
            {
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignorar si Explorer no está disponible
        }
    }
}
