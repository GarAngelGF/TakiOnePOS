using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Presentation.Views.CashFlow;
using TakiOneWUI.Presentation.Views.Inventory;
using TakiOneWUI.Presentation.Views.Orders;
using TakiOneWUI.Presentation.Views.Pos;
using TakiOneWUI.Presentation.Views.Promotions;
using TakiOneWUI.Presentation.Views.PurchasesReturns;
using TakiOneWUI.Presentation.Views.Reports;
using TakiOneWUI.Presentation.Views.Settings;
using TakiOneWUI.Presentation.Views.Suppliers;

namespace TakiOneWUI.Presentation.Services;

public sealed class NavigationService : INavigationService
{
    private static readonly Dictionary<string, Type> RouteMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PosMain"] = typeof(PosMainPage),
        ["CashClosing"] = typeof(CashClosingPage),
        ["CashFlow"] = typeof(CashFlowPage),
        ["ManualDrawerOpen"] = typeof(ManualDrawerOpenPage),
        ["PendingOrders"] = typeof(PendingOrdersPage),
        ["OrdersHistory"] = typeof(OrdersHistoryPage),
        ["Inventory"] = typeof(InventoryPage),
        ["ProductEditor"] = typeof(ProductEditorPage),
        ["Promotions"] = typeof(PromotionsPage),
        ["Purchases"] = typeof(PurchasesPage),
        ["Returns"] = typeof(ReturnsPage),
        ["Suppliers"] = typeof(SuppliersPage),
        ["PurchaseOrders"] = typeof(PurchaseOrdersPage),
        ["SalesReport"] = typeof(SalesReportPage),
        ["CashCutReport"] = typeof(CashCutReportPage),
        ["CashFlowHistory"] = typeof(CashFlowHistoryPage),
        ["DrawerOpeningsReport"] = typeof(DrawerOpeningsReportPage),
        ["PurchasesHistory"] = typeof(PurchasesHistoryPage),
        ["SuppliersHistory"] = typeof(SuppliersHistoryPage),
        ["PurchaseOrdersHistory"] = typeof(PurchaseOrdersHistoryPage),
        ["HardwareSettings"] = typeof(HardwareSettingsPage),
        ["ExcelInventoryImport"] = typeof(ExcelInventoryImportPage),
        ["MercadoPagoLink"] = typeof(MercadoPagoLinkPage),
        ["UsersSettings"] = typeof(UsersSettingsPage),
        ["CashCategories"] = typeof(CashCategoriesPage)
    };

    private Frame? _frame;

    public bool CanGoBack => _frame?.CanGoBack == true;

    public static Type? ResolveRoutePageType(string? routeKey)
    {
        if (string.IsNullOrWhiteSpace(routeKey))
            return null;

        return RouteMap.TryGetValue(routeKey.Trim(), out var pageType) ? pageType : null;
    }

    public void Initialize(Frame frame)
    {
        _frame = frame ?? throw new ArgumentNullException(nameof(frame));
    }

    public bool Navigate(Type pageType, object? parameter = null)
    {
        if (_frame is null)
            return false;

        return _frame.Navigate(pageType, parameter);
    }

    public bool Navigate<TPage>(object? parameter = null) where TPage : Page =>
        Navigate(typeof(TPage), parameter);

    public bool NavigateByRoute(string routeKey, object? parameter = null)
    {
        var target = ResolveRoutePageType(routeKey);
        return target is not null && Navigate(target, parameter);
    }

    public bool GoBack()
    {
        if (_frame is null || !_frame.CanGoBack)
            return false;

        _frame.GoBack();
        return true;
    }

    public void ClearBackStack()
    {
        _frame?.BackStack.Clear();
    }
}
