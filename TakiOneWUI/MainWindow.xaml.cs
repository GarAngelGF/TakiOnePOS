using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.Views.Auth;
using TakiOneWUI.Presentation.Views.Navigation;
using TakiOneWUI.Presentation.Views.Pos;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;

namespace TakiOneWUI;

public sealed partial class MainWindow : Window
{
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialogService;
    private readonly IPosCheckoutModalService _checkoutModalService;
    private readonly IToastNotificationService _toastService;
    private readonly ISessionContext _sessionContext;
    private readonly SetupInicialService _setupService;
    private readonly AuthService _authService;
    private readonly CajaConfigService _cajaConfigService;

    public MainWindow()
    {
        InitializeComponent();

        ConfigurarBarraTituloEIcono();

        _navigation = App.GetRequiredService<INavigationService>();
        _dialogService = App.GetRequiredService<IDialogService>();
        _checkoutModalService = App.GetRequiredService<IPosCheckoutModalService>();
        _toastService = App.GetRequiredService<IToastNotificationService>();
        _sessionContext = App.GetRequiredService<ISessionContext>();
        _setupService = App.GetRequiredService<SetupInicialService>();
        _authService = App.GetRequiredService<AuthService>();
        _cajaConfigService = App.GetRequiredService<CajaConfigService>();

        _navigation.Initialize(RootFrame);
        ToastHost.Attach(_toastService);
        GlobalCheckoutModal.ConfigureSession(_sessionContext);
        _checkoutModalService.Attach(GlobalCheckoutModal, GlobalCashChangeModal);

        _sessionContext.SessionChanged += (_, _) => DispatcherQueue.TryEnqueue(ActualizarEstadoShell);
        RootFrame.Navigated += OnRootFrameNavigated;
        RootFrame.GotFocus += OnRootFrameGotFocus;
        GlobalCheckoutModal.GotFocus += OnRootFrameGotFocus;
        RootGrid.Loaded += OnRootGridLoaded;
        RootGrid.SizeChanged += OnRootGridSizeChanged;
    }

    private void OnRootGridSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var compact = e.NewSize.Height < 760 || e.NewSize.Width < 1080;
        SessionBar.Padding = compact ? new Thickness(10, 6, 10, 6) : new Thickness(16, 10, 16, 10);
        var btnH = compact ? 40.0 : 48.0;
        var pad = compact ? new Thickness(10, 4, 10, 4) : new Thickness(14, 8, 14, 8);

        GoToPosBtn.MinHeight = btnH;
        GoToMenuBtn.MinHeight = btnH;
        KeyboardModeToggleBtn.MinHeight = btnH;
        SwitchUserBtn.MinHeight = btnH;
        LogoutBtn.MinHeight = btnH;

        GoToPosBtn.Padding = pad;
        GoToMenuBtn.Padding = pad;
        KeyboardModeToggleBtn.Padding = pad;
        SwitchUserBtn.Padding = pad;
        LogoutBtn.Padding = pad;
    }

    private void ConfigurarBarraTituloEIcono()
    {
        try
        {
            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                ExtendsContentIntoTitleBar = true;
                SetTitleBar(AppTitleBar);
            }
            else
            {
                AppTitleBar.Visibility = Visibility.Collapsed;
            }
        }
        catch
        {
            AppTitleBar.Visibility = Visibility.Collapsed;
        }

        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            if (File.Exists(iconPath))
                AppWindow.SetIcon(iconPath);
        }
        catch
        {
            // Mantener icono embebido del ejecutable si no está disponible en disco
        }
    }

    private async void OnRootGridLoaded(object sender, RoutedEventArgs e)
    {
        if (RootGrid.XamlRoot is not null)
            _dialogService.SetXamlRoot(RootGrid.XamlRoot);

        await InicializarFlujoArranqueAsync();
    }

    private async void OnRetryStartupClick(object sender, RoutedEventArgs e) =>
        await InicializarFlujoArranqueAsync();

    private async Task InicializarFlujoArranqueAsync()
    {
        StartupErrorBar.IsOpen = false;
        try
        {
            var estadoResult = await _setupService.ObtenerEstadoInicialAsync();
            if (estadoResult.IsFailure)
            {
                StartupErrorBar.Message = estadoResult.ErrorMessage;
                StartupErrorBar.IsOpen = true;
                return;
            }

            var estado = estadoResult.Value!;
            if (estado.RequiereConfiguracionInicial)
            {
                _navigation.Navigate<FirstTimeSetupPage>();
            }
            else
            {
                if (estado.NegocioId.HasValue && estado.SucursalDefaultId.HasValue && estado.CajaDefaultId.HasValue)
                {
                    _sessionContext.SetTerminalContext(
                        estado.NegocioId.Value,
                        estado.NombreComercial ?? "TakiOne",
                        estado.SucursalDefaultId.Value,
                        estado.NombreSucursalDefault ?? "Principal",
                        estado.CajaDefaultId.Value,
                        estado.NombreCajaDefault ?? "Caja 1");

                    var cajaRes = await _cajaConfigService.ObtenerCajaLocalAsync(estado.SucursalDefaultId.Value);
                    if (cajaRes.IsSuccess && cajaRes.Value is not null)
                    {
                        var c = cajaRes.Value;
                        _sessionContext.SetTerminalContext(
                            estado.NegocioId.Value,
                            estado.NombreComercial ?? "TakiOne",
                            estado.SucursalDefaultId.Value,
                            estado.NombreSucursalDefault ?? "Principal",
                            c.CajaId,
                            c.NombreCaja);

                        _sessionContext.SetTouchLayoutConfig(
                            c.TecladoVirtualModo,
                            c.MostrarPadNumericoPos,
                            c.MostrarCuadriculaRapidaPos,
                            c.ColumnasCuadriculaPos);
                    }

                    var negRes = await _cajaConfigService.ObtenerNegocioAsync(estado.NegocioId.Value);
                    if (negRes.IsSuccess && negRes.Value is not null)
                        _sessionContext.SetNegocioPoliticas(negRes.Value.PermitirAperturaCajonSinVenta, negRes.Value.ModoRedondeoPrecio);
                }

                _navigation.Navigate<UserSelectorPage>();
            }
        }
        catch (Exception ex)
        {
            var rootMessage = ex.GetBaseException().Message;
            StartupErrorBar.Message = $"No se pudo conectar con TakiOneBD (revisa appsettings.json y SQL Server): {rootMessage}";
            StartupErrorBar.IsOpen = true;
        }
    }

    private void OnRootFrameNavigated(object sender, NavigationEventArgs e)
    {
        GlobalTouchKeyboard.Hide();
        ActualizarBotonesNavegacion(e.SourcePageType);
    }

    private void OnRootFrameGotFocus(object sender, RoutedEventArgs e)
    {
        if (!_sessionContext.DebeMostrarTecladoQwerty)
        {
            if (GlobalTouchKeyboard.Visibility == Visibility.Visible)
                GlobalTouchKeyboard.Hide();
            return;
        }

        if (e.OriginalSource is TextBox tb)
        {
            if (tb.IsReadOnly || string.Equals(tb.Tag?.ToString(), "NoQwerty", StringComparison.OrdinalIgnoreCase))
            {
                GlobalTouchKeyboard.Hide();
                return;
            }

            GlobalTouchKeyboard.ShowFor(tb);
            tb.StartBringIntoView();
        }
        else if (e.OriginalSource is PasswordBox pb)
        {
            if (string.Equals(pb.Tag?.ToString(), "NoQwerty", StringComparison.OrdinalIgnoreCase))
            {
                GlobalTouchKeyboard.Hide();
                return;
            }

            GlobalTouchKeyboard.ShowFor(pb);
            pb.StartBringIntoView();
        }
    }

    private void ActualizarEstadoShell()
    {
        var autenticado = _sessionContext.EstaAutenticado;
        SessionBar.Visibility = autenticado ? Visibility.Visible : Visibility.Collapsed;

        if (!_sessionContext.DebeMostrarTecladoQwerty && GlobalTouchKeyboard.Visibility == Visibility.Visible)
            GlobalTouchKeyboard.Hide();

        if (autenticado)
        {
            SessionStatusText.Text = $"{_sessionContext.NombreNegocio} · {_sessionContext.NombreSucursal} · {_sessionContext.NombreCaja}";
            SessionSubText.Text = $"Usuario activo: {_sessionContext.NombreUsuario} ({_sessionContext.RolCodigo})";
            KeyboardModeToggleBtn.Content = _sessionContext.TecladoVirtualModo switch
            {
                EstadosConstants.TecladoVirtual.Completo => "⌨ Teclado: Completo",
                EstadosConstants.TecladoVirtual.SoloNumerico => "⌨ Teclado: Numérico",
                _ => "⌨ Teclado: Desactivado"
            };
        }

        ActualizarBotonesNavegacion(RootFrame.CurrentSourcePageType);
    }

    private void ActualizarBotonesNavegacion(Type? currentPageType)
    {
        if (!_sessionContext.EstaAutenticado)
            return;

        var enPos = currentPageType == typeof(PosMainPage);
        var enMenu = currentPageType == typeof(MenuHubPage);

        GoToPosBtn.Visibility = enPos ? Visibility.Collapsed : Visibility.Visible;
        GoToMenuBtn.Visibility = enMenu ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnToggleKeyboardModeClick(object sender, RoutedEventArgs e)
    {
        if (!_sessionContext.CajaId.HasValue)
            return;

        var siguiente = CajaConfigService.SiguienteModoTeclado(_sessionContext.TecladoVirtualModo);
        var res = await _cajaConfigService.CambiarModoTecladoRapidoAsync(_sessionContext.CajaId.Value, siguiente);
        if (res.IsFailure)
        {
            _toastService.Show("Teclado Virtual", res.ErrorMessage ?? "No se pudo cambiar el modo.", ToastSeverity.Error);
            return;
        }

        var etiqueta = siguiente switch
        {
            EstadosConstants.TecladoVirtual.Completo => "Completo (NumPad + QWERTY táctil)",
            EstadosConstants.TecladoVirtual.SoloNumerico => "Solo Numérico (QWERTY desactivado)",
            _ => "Desactivado (teclado físico / reflow 100%)"
        };
        _toastService.Show("Teclado Virtual", etiqueta, ToastSeverity.Info);
    }

    private void OnGoToPosClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<PosMainPage>();

    private void OnGoToMenuClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<MenuHubPage>();

    private void OnSwitchUserClick(object sender, RoutedEventArgs e)
    {
        GlobalTouchKeyboard.Hide();
        _authService.CerrarSesionUsuario();
        _navigation.Navigate<UserSelectorPage>();
    }

    private void OnLogoutClick(object sender, RoutedEventArgs e)
    {
        GlobalTouchKeyboard.Hide();
        _authService.CerrarSesionUsuario();
        _navigation.Navigate<AdminLoginPage>();
    }
}
