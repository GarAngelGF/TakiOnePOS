using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.Views.Auth;
using TakiOneWUI.Presentation.Views.CashFlow;
using TakiOneWUI.Presentation.Views.Inventory;
using TakiOneWUI.Presentation.Views.Orders;
using TakiOneWUI.Presentation.Views.Pos;
using TakiOneWUI.Presentation.Views.Promotions;
using TakiOneWUI.Presentation.Views.PurchasesReturns;
using TakiOneWUI.Presentation.Views.Reports;
using TakiOneWUI.Presentation.Views.Settings;
using TakiOneWUI.Presentation.Views.Suppliers;
using TakiOneWUI.Shared.Context;

namespace TakiOneWUI;

public sealed partial class MainWindow : Window
{
    private readonly INavigationService _navigation;
    private readonly IDialogService _dialogService;
    private readonly ISessionContext _sessionContext;
    private readonly SetupInicialService _setupService;
    private readonly AuthService _authService;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");

        _navigation = App.GetRequiredService<INavigationService>();
        _dialogService = App.GetRequiredService<IDialogService>();
        _sessionContext = App.GetRequiredService<ISessionContext>();
        _setupService = App.GetRequiredService<SetupInicialService>();
        _authService = App.GetRequiredService<AuthService>();

        _navigation.Initialize(RootFrame);
        ToastHost.Attach(App.GetRequiredService<IToastNotificationService>());

        _sessionContext.SessionChanged += (_, _) => DispatcherQueue.TryEnqueue(ActualizarEstadoShell);
        RootGrid.Loaded += OnRootGridLoaded;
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

    private void ActualizarEstadoShell()
    {
        var autenticado = _sessionContext.EstaAutenticado;
        MainNav.IsPaneVisible = autenticado;
        SessionBar.Visibility = autenticado ? Visibility.Visible : Visibility.Collapsed;

        var soloAdmin = _sessionContext.EsAdministrador ? Visibility.Visible : Visibility.Collapsed;
        NavUsers.Visibility = soloAdmin;
        NavCashCategories.Visibility = soloAdmin;
        NavMercadoPago.Visibility = soloAdmin;

        if (autenticado)
        {
            var cajaTurno = _sessionContext.TieneSesionCajaAbierta
                ? $"Turno #{_sessionContext.SesionCajaId} (ABIERTA)"
                : "Sin turno abierto";

            SessionStatusText.Text =
                $"{_sessionContext.NombreNegocio} | {_sessionContext.NombreSucursal} | {_sessionContext.NombreCaja} | " +
                $"Usuario: {_sessionContext.NombreUsuario} ({_sessionContext.RolCodigo}) | Caja: {cajaTurno}";
        }
    }

    private void OnNavItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.InvokedItemContainer?.Tag is not string tag)
            return;

        Type? target = tag switch
        {
            "PosMain" => typeof(PosMainPage),
            "CheckoutAdvance" => typeof(CheckoutAdvanceOrderPage),
            "CashSession" => typeof(CashSessionPage),
            "PendingOrders" => typeof(PendingOrdersPage),
            "OrdersHistory" => typeof(OrdersHistoryPage),
            "CashFlow" => typeof(CashFlowPage),
            "CashCategories" => typeof(CashCategoriesPage),
            "RecurringExpenses" => typeof(RecurringExpensesPage),
            "Inventory" => typeof(InventoryPage),
            "ProductEditor" => typeof(ProductEditorPage),
            "Promotions" => typeof(PromotionsPage),
            "PurchasesReturns" => typeof(PurchasesReturnsPage),
            "Suppliers" => typeof(SuppliersPage),
            "PurchaseOrders" => typeof(PurchaseOrdersPage),
            "SalesReport" => typeof(SalesReportPage),
            "CashCutReport" => typeof(CashCutReportPage),
            "UsersSettings" => typeof(UsersSettingsPage),
            "HardwareSettings" => typeof(HardwareSettingsPage),
            "MercadoPagoLink" => typeof(MercadoPagoLinkPage),
            _ => null
        };

        if (target is not null)
            _navigation.Navigate(target);
    }

    private void OnSwitchUserClick(object sender, RoutedEventArgs e)
    {
        _authService.CerrarSesionUsuario();
        _navigation.Navigate<UserSelectorPage>();
    }

    private void OnLogoutClick(object sender, RoutedEventArgs e)
    {
        _authService.CerrarSesionUsuario();
        _navigation.Navigate<AdminLoginPage>();
    }
}
