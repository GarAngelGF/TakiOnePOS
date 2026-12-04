using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Auth;
using TakiOneWUI.Presentation.ViewModels.CashFlow;
using TakiOneWUI.Presentation.ViewModels.Inventory;
using TakiOneWUI.Presentation.ViewModels.Orders;
using TakiOneWUI.Presentation.ViewModels.Pos;
using TakiOneWUI.Presentation.ViewModels.Promotions;
using TakiOneWUI.Presentation.ViewModels.PurchasesReturns;
using TakiOneWUI.Presentation.ViewModels.Reports;
using TakiOneWUI.Presentation.ViewModels.Settings;
using TakiOneWUI.Presentation.ViewModels.Suppliers;

namespace TakiOneWUI.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddPresentation(this IServiceCollection services)
    {
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IPosCheckoutModalService, PosCheckoutModalService>();
        services.AddSingleton<IToastNotificationService, ToastNotificationService>();
        services.AddSingleton<PosCartState>();
        services.AddTransient<PosTicketPrintService>();

        // ViewModels (28)
        services.AddTransient<FirstTimeSetupViewModel>();
        services.AddTransient<UserSelectorViewModel>();
        services.AddTransient<PinLoginViewModel>();
        services.AddTransient<AdminLoginViewModel>();

        services.AddTransient<CashFlowViewModel>();
        services.AddTransient<CashCategoriesViewModel>();

        services.AddTransient<InventoryViewModel>();
        services.AddTransient<ProductEditorViewModel>();

        services.AddTransient<PendingOrdersViewModel>();
        services.AddTransient<OrdersHistoryViewModel>();

        services.AddTransient<PosMainViewModel>();
        services.AddTransient<CheckoutAdvanceOrderViewModel>();
        services.AddTransient<CashClosingViewModel>();
        services.AddTransient<ManualDrawerOpenViewModel>();

        services.AddTransient<PromotionsViewModel>();
        services.AddTransient<PromotionEditorViewModel>();

        services.AddTransient<PurchasesViewModel>();
        services.AddTransient<ReturnsViewModel>();

        services.AddTransient<SalesReportViewModel>();
        services.AddTransient<CashCutReportViewModel>();
        services.AddTransient<CashFlowReportViewModel>();
        services.AddTransient<DrawerOpeningsReportViewModel>();
        services.AddTransient<PurchasesHistoryViewModel>();
        services.AddTransient<SuppliersHistoryViewModel>();
        services.AddTransient<PurchaseOrdersHistoryViewModel>();

        services.AddTransient<HardwareSettingsViewModel>();
        services.AddTransient<ExcelInventoryImportViewModel>();
        services.AddTransient<MercadoPagoLinkViewModel>();
        services.AddTransient<UsersSettingsViewModel>();

        services.AddTransient<SuppliersViewModel>();
        services.AddTransient<PurchaseOrdersViewModel>();

        return services;
    }
}
