using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI;
using TakiOneWUI.Data.Extensions;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Data.Generated.Views;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Modules.Inventory.Calculators;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Promotions.Services;
using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.Orders;
using TakiOneWUI.Modules.Sales.PurchasesReturns;
using TakiOneWUI.Modules.Sales.Sales;
using TakiOneWUI.Modules.Suppliers.Services;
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
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Context;
using Xunit;

namespace TakiOne.Tests.Unit.Data;

public sealed class TakiOneDbContextModelTests
{
    private const string DummyConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;";

    [Fact]
    public void Model_ShouldBuildCleanly_WithAllTablesViewsAndTriggersWithoutRecurringExpenses()
    {
        var services = new ServiceCollection();
        services.AddTakiOneData(DummyConnectionString);

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IDbContextFactory<TakiOneDbContext>>();
        using var context = factory.CreateDbContext();

        var model = context.Model;

        // 43 tablas (sin pos.GastosRecurrentes) + 5 vistas keyless (sin vw_GastosRecurrentesPendientes) = 48 tipos de entidad
        Assert.Equal(48, model.GetEntityTypes().Count());
        Assert.NotNull(model.FindEntityType(typeof(CortesCaja)));
        Assert.NotNull(model.FindEntityType(typeof(AccesosRapidosPos)));
        Assert.NotNull(model.FindEntityType(typeof(SucursalesMp)));
        Assert.NotNull(model.FindEntityType(typeof(CajasPosMp)));
        Assert.NotNull(model.FindEntityType(typeof(AuditoriaEventos)));

        // Verificar que GastosRecurrentes fue eliminado completamente del modelo EF Core
        Assert.DoesNotContain(model.GetEntityTypes(), t => t.GetTableName() == "GastosRecurrentes" || t.GetViewName() == "vw_GastosRecurrentesPendientes");

        // Verificar columnas nuevas: Departamentos.DepartamentoPadreId y DetalleVentas.DescripcionPersonalizada
        var departamentos = model.FindEntityType(typeof(Departamentos))!;
        Assert.NotNull(departamentos.FindProperty(nameof(Departamentos.DepartamentoPadreId)));
        Assert.Contains(departamentos.GetTriggers(), t => t.GetDatabaseName() == "TR_Departamentos_MaxUnNivelSubdepartamento");

        var detalleVentas = model.FindEntityType(typeof(DetalleVentas))!;
        Assert.NotNull(detalleVentas.FindProperty(nameof(DetalleVentas.DescripcionPersonalizada)));

        // Verificar nuevas columnas de migración 20261204_04 (Negocios, CortesCaja, PedidosClientes)
        var negocios = model.FindEntityType(typeof(Negocios))!;
        Assert.NotNull(negocios.FindProperty(nameof(Negocios.ModoRedondeoPrecio)));
        Assert.NotNull(negocios.FindProperty(nameof(Negocios.PermitirAperturaCajonSinVenta)));
        Assert.NotNull(negocios.FindProperty(nameof(Negocios.TicketEncabezadoTexto)));
        Assert.NotNull(negocios.FindProperty(nameof(Negocios.TicketPieTexto)));
        Assert.NotNull(negocios.FindProperty(nameof(Negocios.LogoImagenRuta)));
        Assert.NotNull(negocios.FindProperty(nameof(Negocios.IncluirLogoEnTicket)));

        var cortesCaja = model.FindEntityType(typeof(CortesCaja))!;
        Assert.NotNull(cortesCaja.FindProperty(nameof(CortesCaja.EsCorteAutomatico)));
        Assert.NotNull(cortesCaja.FindProperty(nameof(CortesCaja.ConteoPendiente)));
        Assert.NotNull(cortesCaja.FindProperty(nameof(CortesCaja.UsuarioConteoId)));
        Assert.NotNull(cortesCaja.FindProperty(nameof(CortesCaja.FechaConteoRealUtc)));

        var pedidosClientes = model.FindEntityType(typeof(PedidosClientes))!;
        Assert.True(pedidosClientes.FindProperty(nameof(PedidosClientes.FechaEstimadaEntrega))!.IsNullable);
        Assert.NotNull(pedidosClientes.FindProperty(nameof(PedidosClientes.DescontarInventario)));

        // Verificar triggers explícitos en Partials/TakiOneDbContext.Partial.cs (Regla 4.4)
        var movimientosCaja = model.FindEntityType(typeof(MovimientosCaja))!;
        Assert.Null(movimientosCaja.FindProperty("GastoRecurrenteId"));
        Assert.Contains(movimientosCaja.GetTriggers(), t => t.GetDatabaseName() == "TR_MovimientosCaja_ValidarSigno");

        var abonosPedido = model.FindEntityType(typeof(AbonosPedidoCliente))!;
        Assert.Contains(abonosPedido.GetTriggers(), t => t.GetDatabaseName() == "TR_AbonosPedidoCliente_ValidarLimite");

        // Verificar las 5 vistas keyless (Regla 4.3)
        AssertKeylessView(model, typeof(VwPendienteCorteCaja), "vw_PendienteCorteCaja", "pos");
        AssertKeylessView(model, typeof(VwCortesCajaResumen), "vw_CortesCajaResumen", "pos");
        AssertKeylessView(model, typeof(VwPedidosClientesResumen), "vw_PedidosClientesResumen", "pos");
        AssertKeylessView(model, typeof(VwReporteVentasSeparado), "vw_ReporteVentasSeparado", "pos");
        AssertKeylessView(model, typeof(VwAlertasStockBajo), "vw_AlertasStockBajo", "inv");
    }

    [Fact]
    public void CompositionRoot_ShouldResolveEveryBackendServiceWithoutMissingDependencies()
    {
        using var provider = App.ConfigureServices(DummyConnectionString);

        // Shared & Data
        Assert.NotNull(provider.GetRequiredService<ISessionContext>());
        Assert.NotNull(provider.GetRequiredService<IEventBus>());
        Assert.NotNull(provider.GetRequiredService<IDbContextFactory<TakiOneDbContext>>());

        // Auth (prioritario)
        Assert.NotNull(provider.GetRequiredService<IPasswordHasher>());
        Assert.NotNull(provider.GetRequiredService<AdminPinVerifier>());
        Assert.NotNull(provider.GetRequiredService<SetupInicialService>());
        Assert.NotNull(provider.GetRequiredService<AuthService>());
        Assert.NotNull(provider.GetRequiredService<UsuarioService>());
        Assert.NotNull(provider.GetRequiredService<CajaConfigService>());

        // Inventory
        Assert.NotNull(provider.GetRequiredService<CalculadoraMargenService>());
        Assert.NotNull(provider.GetRequiredService<DepartamentoService>());
        Assert.NotNull(provider.GetRequiredService<ProductoService>());
        Assert.NotNull(provider.GetRequiredService<StockService>());
        Assert.NotNull(provider.GetRequiredService<KardexService>());
        Assert.NotNull(provider.GetRequiredService<AlertaStockService>());
        Assert.NotNull(provider.GetRequiredService<ExcelInventoryImportService>());

        // Promotions
        Assert.NotNull(provider.GetRequiredService<PromocionService>());
        Assert.NotNull(provider.GetRequiredService<EvaluadorPromocionesService>());

        // Sales, CashClosings, CashFlow, Orders, Purchases & Returns (sin GastosRecurrentesService)
        Assert.NotNull(provider.GetRequiredService<CorteCajaService>());
        Assert.NotNull(provider.GetRequiredService<AperturaCajonService>());
        Assert.NotNull(provider.GetRequiredService<AccesoRapidoPosService>());
        Assert.NotNull(provider.GetRequiredService<CategoriasMovimientoService>());
        Assert.NotNull(provider.GetRequiredService<FlujoEfectivoService>());
        Assert.NotNull(provider.GetRequiredService<VentaMostradorService>());
        Assert.NotNull(provider.GetRequiredService<PedidoClienteService>());
        Assert.NotNull(provider.GetRequiredService<CompraService>());
        Assert.NotNull(provider.GetRequiredService<DevolucionService>());

        // Suppliers & Reports
        Assert.NotNull(provider.GetRequiredService<ProveedorService>());
        Assert.NotNull(provider.GetRequiredService<OrdenCompraService>());
        Assert.NotNull(provider.GetRequiredService<ReporteVentasService>());
        Assert.NotNull(provider.GetRequiredService<ReporteCorteCajaService>());
        Assert.NotNull(provider.GetRequiredService<ReporteAperturasCajonService>());
        Assert.NotNull(provider.GetRequiredService<ReportePedidosService>());
        Assert.NotNull(provider.GetRequiredService<ReporteGastosService>());
        Assert.NotNull(provider.GetRequiredService<ReporteStockService>());
        Assert.NotNull(provider.GetRequiredService<CsvReportExporter>());
        Assert.NotNull(provider.GetRequiredService<PdfReportExporter>());
        Assert.NotNull(provider.GetRequiredService<ReportDirectPrinter>());

        // Infrastructure
        Assert.NotNull(provider.GetRequiredService<IPaymentTerminalService>());
        Assert.NotNull(provider.GetRequiredService<IPrinterService>());
        Assert.NotNull(provider.GetRequiredService<IBarcodeGeneratorService>());
        Assert.NotNull(provider.GetRequiredService<IWindowsStartupService>());
        Assert.NotNull(provider.GetRequiredService<ILicenseService>());
        Assert.NotNull(provider.GetRequiredService<ILocalImageStorageService>());
        Assert.NotNull(provider.GetRequiredService<ISyncService>());
        Assert.NotNull(provider.GetRequiredService<IAutoUpdateService>());

        // Presentation Services & all 26 ViewModels
        Assert.NotNull(provider.GetRequiredService<INavigationService>());
        Assert.NotNull(provider.GetRequiredService<IDialogService>());
        Assert.NotNull(provider.GetRequiredService<IPosCheckoutModalService>());
        Assert.NotNull(provider.GetRequiredService<IToastNotificationService>());
        Assert.NotNull(provider.GetRequiredService<PosCartState>());
        Assert.NotNull(provider.GetRequiredService<PosTicketPrintService>());
        Assert.NotNull(provider.GetRequiredService<FirstTimeSetupViewModel>());
        Assert.NotNull(provider.GetRequiredService<UserSelectorViewModel>());
        Assert.NotNull(provider.GetRequiredService<PinLoginViewModel>());
        Assert.NotNull(provider.GetRequiredService<AdminLoginViewModel>());
        Assert.NotNull(provider.GetRequiredService<CashFlowViewModel>());
        Assert.NotNull(provider.GetRequiredService<CashCategoriesViewModel>());
        Assert.NotNull(provider.GetRequiredService<InventoryViewModel>());
        Assert.NotNull(provider.GetRequiredService<ProductEditorViewModel>());
        Assert.NotNull(provider.GetRequiredService<PendingOrdersViewModel>());
        Assert.NotNull(provider.GetRequiredService<OrdersHistoryViewModel>());
        Assert.NotNull(provider.GetRequiredService<PosMainViewModel>());
        Assert.NotNull(provider.GetRequiredService<CheckoutAdvanceOrderViewModel>());
        Assert.NotNull(provider.GetRequiredService<CashClosingViewModel>());
        Assert.NotNull(provider.GetRequiredService<ManualDrawerOpenViewModel>());
        Assert.NotNull(provider.GetRequiredService<PromotionsViewModel>());
        Assert.NotNull(provider.GetRequiredService<PromotionEditorViewModel>());
        Assert.NotNull(provider.GetRequiredService<PurchasesViewModel>());
        Assert.NotNull(provider.GetRequiredService<ReturnsViewModel>());
        Assert.NotNull(provider.GetRequiredService<SalesReportViewModel>());
        Assert.NotNull(provider.GetRequiredService<CashCutReportViewModel>());
        Assert.NotNull(provider.GetRequiredService<CashFlowReportViewModel>());
        Assert.NotNull(provider.GetRequiredService<DrawerOpeningsReportViewModel>());
        Assert.NotNull(provider.GetRequiredService<HardwareSettingsViewModel>());
        Assert.NotNull(provider.GetRequiredService<ExcelInventoryImportViewModel>());
        Assert.NotNull(provider.GetRequiredService<MercadoPagoLinkViewModel>());
        Assert.NotNull(provider.GetRequiredService<UsersSettingsViewModel>());
        Assert.NotNull(provider.GetRequiredService<SuppliersViewModel>());
        Assert.NotNull(provider.GetRequiredService<PurchaseOrdersViewModel>());
    }

    private static void AssertKeylessView(Microsoft.EntityFrameworkCore.Metadata.IModel model, Type clrType, string expectedView, string expectedSchema)
    {
        var entityType = model.FindEntityType(clrType);
        Assert.NotNull(entityType);
        Assert.Null(entityType.FindPrimaryKey());
        Assert.Equal(expectedView, entityType.GetViewName());
        Assert.Equal(expectedSchema, entityType.GetViewSchema());
    }
}
