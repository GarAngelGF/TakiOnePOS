using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Presentation.Services;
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

namespace TakiOneWUI.Presentation.Views.Navigation;

public sealed partial class MenuHubPage : Page
{
    private readonly INavigationService _navigation;
    private readonly ISessionContext _session;

    public MenuHubPage()
    {
        InitializeComponent();
        _navigation = App.GetRequiredService<INavigationService>();
        _session = App.GetRequiredService<ISessionContext>();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        AplicarPermisosRol();
    }

    private void AplicarPermisosRol()
    {
        var esAdmin = _session.EsAdministrador;
        SubtitleText.Text = esAdmin
            ? $"Perfil Administrador · {_session.NombreUsuario} — Acceso completo"
            : $"Perfil Vendedor · {_session.NombreUsuario} — Operación diaria de mostrador";

        // Ocultar por completo (sin opciones grises ni bloqueadas) las funciones sin permiso para VENDEDOR
        var adminVis = esAdmin ? Visibility.Visible : Visibility.Collapsed;
        ReportsColumnCard.Visibility = adminVis;
        SettingsColumnCard.Visibility = adminVis;
        TileProductEditor.Visibility = adminVis;
        TilePromotions.Visibility = adminVis;
        TilePurchasesReturns.Visibility = adminVis;
        TileSuppliers.Visibility = adminVis;
        TilePurchaseOrders.Visibility = adminVis;

        // Ocultar apertura manual de cajón sin venta cuando fue deshabilitada por el Administrador Principal
        TileManualDrawerOpen.Visibility = _session.PermitirAperturaCajonSinVenta
            ? Visibility.Visible
            : Visibility.Collapsed;

        ColReportsDef.Width = esAdmin ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        ColSettingsDef.Width = esAdmin ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
    }

    private void OnTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tag)
            return;

        Type? target = tag switch
        {
            "PosMain" => typeof(PosMainPage),
            "CashClosing" => typeof(CashClosingPage),
            "CashFlow" => typeof(CashFlowPage),
            "ManualDrawerOpen" => typeof(ManualDrawerOpenPage),
            "PendingOrders" => typeof(PendingOrdersPage),
            "OrdersHistory" => typeof(OrdersHistoryPage),
            "Inventory" => typeof(InventoryPage),
            "ProductEditor" => typeof(ProductEditorPage),
            "Promotions" => typeof(PromotionsPage),
            "PurchasesReturns" => typeof(PurchasesReturnsPage),
            "Suppliers" => typeof(SuppliersPage),
            "PurchaseOrders" => typeof(PurchaseOrdersPage),
            "SalesReport" => typeof(SalesReportPage),
            "CashCutReport" => typeof(CashCutReportPage),
            "CashFlowHistory" => typeof(CashFlowHistoryPage),
            "DrawerOpeningsReport" => typeof(DrawerOpeningsReportPage),
            "HardwareSettings" => typeof(HardwareSettingsPage),
            "MercadoPagoLink" => typeof(MercadoPagoLinkPage),
            "UsersSettings" => typeof(UsersSettingsPage),
            "CashCategories" => typeof(CashCategoriesPage),
            _ => null
        };

        if (target is not null)
            _navigation.Navigate(target);
    }
}
