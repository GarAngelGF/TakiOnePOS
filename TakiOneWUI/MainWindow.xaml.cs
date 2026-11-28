using Microsoft.UI.Xaml;

namespace TakiOneWUI;

// Ventana única maestra (Frame / NavigationView)
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.SetIcon("Assets/AppIcon.ico");

        // Navegación inicial delegada al NavigationService hacia Presentation/Views/Auth
    }
}
