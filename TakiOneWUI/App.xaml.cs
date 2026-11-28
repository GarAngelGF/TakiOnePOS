using Microsoft.UI.Xaml;

namespace TakiOneWUI;

// Composition Root (DI, registro de Data/Modules/Infrastructure/Presentation y manejo global de excepciones)
public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}
