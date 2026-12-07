using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Presentation.Controls;
using TakiOneWUI.Presentation.ViewModels.CashFlow;
using TakiOneWUI.Presentation.ViewModels.Inventory;
using TakiOneWUI.Presentation.ViewModels.Pos;
using TakiOneWUI.Presentation.ViewModels.Promotions;
using TakiOneWUI.Presentation.ViewModels.PurchasesReturns;
using TakiOneWUI.Presentation.ViewModels.Settings;
using TakiOneWUI.Presentation.ViewModels.Suppliers;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;
using Xunit;

namespace TakiOne.Tests.Unit;

public sealed class CashFlowPosAndFormResetTests
{
    private const string DummyConn = "Server=localhost;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;";

    [Fact]
    public void FlujoEfectivoService_ConstruirAuditoriaAperturaCajon_MapsValidDbMotivosAndObservation()
    {
        var (motivoRetiro, obsRetiro) = FlujoEfectivoService.ConstruirAuditoriaAperturaCajon(
            NaturalezasFlujoConstants.RetiroCaja,
            "Retiro parcial",
            "Sangría de billetes grandes");

        Assert.Equal("RETIRO_CAJA", motivoRetiro);
        Assert.Equal("Flujo de efectivo - Retiro: Retiro parcial - Sangría de billetes grandes", obsRetiro);

        var (motivoGasto, obsGasto) = FlujoEfectivoService.ConstruirAuditoriaAperturaCajon(
            NaturalezasFlujoConstants.GastoOperativo,
            "Papelería",
            null);

        Assert.Equal("GASTO_OPERATIVO", motivoGasto);
        Assert.Equal("Flujo de efectivo - Gasto: Papelería", obsGasto);

        var longConcept = new string('X', 250);
        var (motivoIngreso, obsIngreso) = FlujoEfectivoService.ConstruirAuditoriaAperturaCajon(
            NaturalezasFlujoConstants.IngresoExtra,
            "Fondo",
            longConcept);

        Assert.Equal("INGRESO_EXTRA", motivoIngreso);
        Assert.True(obsIngreso.Length <= 200);
        Assert.StartsWith("Flujo de efectivo - Ingreso:", obsIngreso);
    }

    [Fact]
    public async Task FlujoEfectivoService_IntentarAbrirCajonFisicoAsync_OpensWhenEnabledAndNeverBlocksOnPrinterFailure()
    {
        var ct = TestContext.Current.CancellationToken;
        var settings = new PrinterSettings("SPOOLER", "Thermal 80mm", null, 80, "1B700019FA");

        // Caso 1: desactivado -> no llama a la impresora
        var spyDisabled = new SpyPrinterService();
        var resDisabled = await FlujoEfectivoService.IntentarAbrirCajonFisicoAsync(spyDisabled, settings, false, ct);
        Assert.False(resDisabled.CajonAbierto);
        Assert.Null(resDisabled.AvisoCajon);
        Assert.Equal(0, spyDisabled.OpenDrawerCallCount);

        // Caso 2: habilitado y exitoso -> abre cajón sin aviso
        var spyOk = new SpyPrinterService();
        var resOk = await FlujoEfectivoService.IntentarAbrirCajonFisicoAsync(spyOk, settings, true, ct);
        Assert.True(resOk.CajonAbierto);
        Assert.Null(resOk.AvisoCajon);
        Assert.Equal(1, spyOk.OpenDrawerCallCount);

        // Caso 3: impresora desconectada (Result.Fail) -> no lanza y devuelve aviso no bloqueante
        var spyFail = new SpyPrinterService { FailResult = Result.Fail(ErrorCodes.PrinterUnavailable, "Impresora desconectada") };
        var resFail = await FlujoEfectivoService.IntentarAbrirCajonFisicoAsync(spyFail, settings, true, ct);
        Assert.False(resFail.CajonAbierto);
        Assert.NotNull(resFail.AvisoCajon);
        Assert.Contains("Impresora desconectada", resFail.AvisoCajon);

        // Caso 4: excepción de hardware -> capturada y transformada en aviso no bloqueante
        var spyThrow = new SpyPrinterService { ExceptionToThrow = new IOException("Puerto USB no responde") };
        var resThrow = await FlujoEfectivoService.IntentarAbrirCajonFisicoAsync(spyThrow, settings, true, ct);
        Assert.False(resThrow.CajonAbierto);
        Assert.NotNull(resThrow.AvisoCajon);
        Assert.Contains("Puerto USB no responde", resThrow.AvisoCajon);
    }

    [Fact]
    public void CalculatorEngine_SupportsDoubleZeroAndArithmeticOperations()
    {
        var calc = new CalculatorEngine();

        calc.InputDigit("00");
        Assert.Equal("0", calc.DisplayText);

        calc.InputDigit("5");
        calc.InputDigit("00");
        Assert.Equal("500", calc.DisplayText);

        calc.InputOperator("+");
        calc.InputDigit("2");
        calc.InputDigit("00");
        Assert.True(calc.Evaluate());
        Assert.Equal("700", calc.DisplayText);
        Assert.True(calc.TryGetPositiveChargeAmount(out var amount));
        Assert.Equal(700m, amount);

        calc.Clear();
        Assert.Equal("0", calc.DisplayText);
    }

    [Fact]
    public void RegistrationViewModels_LimpiarFormulario_ResetsAllPropertiesToDefaultsAndRaisesPropertyChanged()
    {
        using var sp = App.ConfigureServices(DummyConn);

        // 1. ProductEditorViewModel
        var prodVm = sp.GetRequiredService<ProductEditorViewModel>();
        var prodChanged = new HashSet<string>();
        prodVm.PropertyChanged += (_, e) => { if (e.PropertyName is not null) prodChanged.Add(e.PropertyName); };
        prodVm.Codigo = "750100001";
        prodVm.Nombre = "Refresco";
        prodVm.Descripcion = "Botella";
        prodVm.DepartamentoIdSeleccionado = 5;
        prodVm.UnidadMedida = "LT";
        prodVm.CostoTexto = "12.50";
        prodVm.PrecioVentaTexto = "20.00";
        prodVm.StockInicialTexto = "50";
        prodVm.StockMinimoTexto = "5";
        prodVm.EsServicio = true;
        prodVm.PermiteVentaPorMonto = true;
        prodVm.ColorTarjetaHex = "#FFFFFF";
        prodVm.ImagenRutaTemporal = "Products/test.png";
        prodChanged.Clear();
        prodVm.LimpiarFormulario();
        Assert.Equal(string.Empty, prodVm.Codigo);
        Assert.Equal(string.Empty, prodVm.Nombre);
        Assert.Null(prodVm.DepartamentoIdSeleccionado);
        Assert.Equal("PZA", prodVm.UnidadMedida);
        Assert.Equal("0", prodVm.PrecioVentaTexto);
        Assert.False(prodVm.EsServicio);
        Assert.Null(prodVm.ImagenRutaTemporal);
        Assert.Contains(nameof(ProductEditorViewModel.Nombre), prodChanged);

        // 2. SuppliersViewModel
        var supVm = sp.GetRequiredService<SuppliersViewModel>();
        supVm.RazonSocial = "Distribuidora SA";
        supVm.Contacto = "Luis";
        supVm.Telefono = "5551234567";
        supVm.Email = "a@b.com";
        supVm.Rfc = "XAXX010101000";
        supVm.Notas = "Nota";
        supVm.LimpiarFormulario();
        Assert.Equal(string.Empty, supVm.RazonSocial);
        Assert.Equal(string.Empty, supVm.Telefono);
        Assert.Equal(string.Empty, supVm.Rfc);

        // 3. PurchasesViewModel
        var purchVm = sp.GetRequiredService<PurchasesViewModel>();
        purchVm.ProveedorIdSeleccionado = 3;
        purchVm.FolioFactura = "FAC-99";
        purchVm.Observaciones = "Urgente";
        purchVm.PagadaDesdeCaja = true;
        purchVm.CodigoCaptura = "P1";
        purchVm.CantidadCapturaTexto = "12";
        purchVm.LineasBorrador.Add(new ItemCompraRequestDto("P1", 12m, 50m));
        purchVm.LimpiarFormulario();
        Assert.Null(purchVm.ProveedorIdSeleccionado);
        Assert.Equal(string.Empty, purchVm.FolioFactura);
        Assert.False(purchVm.PagadaDesdeCaja);
        Assert.Empty(purchVm.LineasBorrador);

        // 4. PurchaseOrdersViewModel
        var poVm = sp.GetRequiredService<PurchaseOrdersViewModel>();
        poVm.ProveedorIdSeleccionado = 2;
        poVm.Notas = "Pedido semanal";
        poVm.LineasBorrador.Add(new ItemOrdenCompraRequestDto("P2", 5m, 10m));
        poVm.LimpiarFormulario();
        Assert.Null(poVm.ProveedorIdSeleccionado);
        Assert.Equal("10", poVm.CantidadCapturaTexto);
        Assert.Empty(poVm.LineasBorrador);

        // 5. ReturnsViewModel
        var retVm = sp.GetRequiredService<ReturnsViewModel>();
        retVm.TipoDevolucion = "PROVEEDOR";
        retVm.DocumentoIdTexto = "88";
        retVm.CodigoProducto = "P1";
        retVm.ReingresaInventario = false;
        retVm.AfectaCaja = false;
        retVm.Motivo = "Roto";
        retVm.LimpiarFormulario();
        Assert.Equal("CLIENTE_VENTA", retVm.TipoDevolucion);
        Assert.Equal(string.Empty, retVm.DocumentoIdTexto);
        Assert.True(retVm.ReingresaInventario);
        Assert.True(retVm.AfectaCaja);

        // 6. CashFlowViewModel
        var cfVm = sp.GetRequiredService<CashFlowViewModel>();
        Assert.True(cfVm.AbrirCajonAlRegistrar);
        cfVm.MontoTexto = "250.00";
        cfVm.ConceptoTexto = "Pago luz";
        cfVm.LimpiarFormulario();
        Assert.Equal(string.Empty, cfVm.MontoTexto);
        Assert.Equal(string.Empty, cfVm.ConceptoTexto);
        Assert.True(cfVm.AbrirCajonAlRegistrar);

        // 7. CashCategoriesViewModel
        var catVm = sp.GetRequiredService<CashCategoriesViewModel>();
        catVm.CategoriaEditandoId = 4;
        catVm.Naturaleza = "RETIRO_CAJA";
        catVm.Nombre = "Envío";
        catVm.SoloAdmin = true;
        catVm.RequiereConcepto = true;
        catVm.Activa = false;
        catVm.LimpiarFormulario();
        Assert.Null(catVm.CategoriaEditandoId);
        Assert.Equal("GASTO_OPERATIVO", catVm.Naturaleza);
        Assert.Equal(string.Empty, catVm.Nombre);
        Assert.False(catVm.SoloAdmin);
        Assert.True(catVm.Activa);

        // 8. PromotionEditorViewModel
        var promoVm = sp.GetRequiredService<PromotionEditorViewModel>();
        promoVm.PromocionEditandoId = 9;
        promoVm.Nombre = "2x1 Verano";
        promoVm.Tipo = "NXM";
        promoVm.ValorDescuentoTexto = "25";
        promoVm.LimpiarFormulario();
        Assert.Null(promoVm.PromocionEditandoId);
        Assert.Equal("PORCENTAJE", promoVm.Tipo);
        Assert.Equal("10", promoVm.ValorDescuentoTexto);

        // 9. UsersSettingsViewModel
        var usrVm = sp.GetRequiredService<UsersSettingsViewModel>();
        usrVm.Rol = "ADMIN";
        usrVm.Nombre = "Carlos";
        usrVm.Pin = "9999";
        usrVm.ColorHex = "#FF0000";
        usrVm.LimpiarFormulario();
        Assert.Equal("VENDEDOR", usrVm.Rol);
        Assert.Equal(string.Empty, usrVm.Nombre);
        Assert.Equal("#0F2744", usrVm.ColorHex);
    }

    [Fact]
    public async Task PosMainViewModel_SeparatesBarcodeImmediateScanFromNameSearch()
    {
        var ct = TestContext.Current.CancellationToken;
        using var sp = App.ConfigureServices(DummyConn);
        var posVm = sp.GetRequiredService<PosMainViewModel>();

        var coca = new ProductoDto(
            "7501055300075", 1, 1, "Bebidas", "Coca Cola 600ml", "Refresco de cola",
            "EAN13", false, false, true, "PZA", 12m, 18m, null, 20m, 0m, 20m, 5m, true);

        var galletas = new ProductoDto(
            "7501000111222", 1, 2, "Abarrotes", "Galletas Emperador", "Paquete chocolate",
            "EAN13", false, false, true, "PZA", 10m, 16m, null, 15m, 0m, 15m, 3m, true);

        var general = new ProductoDto(
            ProductoSistemaConstants.CodigoGeneral, 1, 1, "Sistema", "General", null,
            "INTERNO", false, true, false, "SRV", 0m, 1m, null, 0m, 0m, 0m, 0m, true);

        var catalog = new[] { coca, galletas, general };

        posVm.ObtenerProductoPorCodigoOverride = code =>
        {
            var match = catalog.FirstOrDefault(p => string.Equals(p.CodigoProducto, code, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(match is not null
                ? Result.Ok(match)
                : Result.Fail<ProductoDto>(ErrorCodes.NotFound, "No encontrado"));
        };

        posVm.BuscarProductosOverride = term =>
            Task.FromResult(Result.Ok<IReadOnlyList<ProductoDto>>(catalog));

        // 1. Escaneo exacto agrega inmediatamente al carrito
        var scan1 = await posVm.EscanearYAgregarPorCodigoAsync("7501055300075");
        Assert.True(scan1.IsSuccess);
        Assert.Single(posVm.Cart.Items);
        Assert.Equal(1m, posVm.Cart.Items[0].Cantidad);
        Assert.Equal("Coca Cola 600ml", posVm.Cart.Items[0].NombreProducto);

        // 2. Multiplicador "3*codigo" suma 3 unidades al mismo renglón
        var scan2 = await posVm.EscanearYAgregarPorCodigoAsync("3*7501055300075");
        Assert.True(scan2.IsSuccess);
        Assert.Single(posVm.Cart.Items);
        Assert.Equal(4m, posVm.Cart.Items[0].Cantidad);

        // 3. Código inexistente devuelve NotFound sin tocar el carrito
        var scanMissing = await posVm.EscanearYAgregarPorCodigoAsync("9999999999999");
        Assert.True(scanMissing.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, scanMissing.ErrorCode);
        Assert.Single(posVm.Cart.Items);

        // 4. Búsqueda por nombre filtra coincidencias (excluyendo GENERAL) sin modificar el carrito
        var nameMatches = await posVm.BuscarProductosPorNombreAsync("Coca");
        Assert.True(nameMatches.IsSuccess);
        Assert.Single(nameMatches.Value!);
        Assert.Equal("7501055300075", nameMatches.Value![0].CodigoProducto);
        Assert.Single(posVm.Cart.Items);

        var allGeneralExcluded = await posVm.BuscarProductosPorNombreAsync("General");
        Assert.True(allGeneralExcluded.IsSuccess);
        Assert.Empty(allGeneralExcluded.Value!);
        _ = ct;
    }

    [Fact]
    public void ResponsiveNumPadAndPosLayout_AdaptTo15Inch4By3AndShrunkWindows()
    {
        // Pantalla grande (1920x1080): teclado amplio y sin modo compacto
        var largeCalc = NumPadControl.CalcularMetricasResponsivas(330, 560, isCalculatorMode: true, allowCalculatorMode: true);
        Assert.False(largeCalc.IsCompact);
        Assert.Equal(52.0, largeCalc.KeyMinHeight);
        Assert.Equal(52.0, largeCalc.KeyMinWidth);
        Assert.Equal(8.0, largeCalc.Spacing);

        // Pantalla cuadrada 15" 4:3 (1024x768 -> ~304x390 para la calculadora en panel derecho)
        var squareCalc = NumPadControl.CalcularMetricasResponsivas(304, 390, isCalculatorMode: true, allowCalculatorMode: true);
        Assert.True(squareCalc.IsCompact);
        Assert.InRange(squareCalc.KeyMinHeight, 32.0, 44.0);
        Assert.Equal(4.0, squareCalc.Spacing);

        // Ventana reducida manualmente aún más pequeña (250x340): nunca baja del piso legible ni desborda columnas
        var shrunkCalc = NumPadControl.CalcularMetricasResponsivas(250, 340, isCalculatorMode: true, allowCalculatorMode: true);
        Assert.True(shrunkCalc.IsCompact);
        Assert.True(shrunkCalc.KeyMinHeight >= 32.0);
        Assert.True(shrunkCalc.KeyMinWidth >= 34.0);
        Assert.Equal(16.0, shrunkCalc.KeyFontSize);

        // Layout POS en 15" 4:3 maximizada (área cliente ~1024x640): panel derecho proporcional y acciones secundarias visibles
        var posSquare = PosMainViewModel.CalcularLayoutResponsivoPos(1024, 640, mostrarNumPad: true, isCalculatorMode: true);
        Assert.Equal(328.0, posSquare.RightColumnWidth);
        Assert.True(posSquare.IsCompactHeight);
        Assert.True(posSquare.IsCompactWidth);
        Assert.False(posSquare.CollapseSecondaryActionsInCalcMode);
        Assert.Equal(604.0, posSquare.RightContentTargetHeight);

        // Ventana reducida muy baja (780x480) en Modo Calculadora: colapsa acciones secundarias para mostrar calculadora + COBRAR completos
        var posShrunk = PosMainViewModel.CalcularLayoutResponsivoPos(780, 480, mostrarNumPad: true, isCalculatorMode: true);
        Assert.Equal(250.0, posShrunk.RightColumnWidth);
        Assert.True(posShrunk.CollapseSecondaryActionsInCalcMode);
        Assert.True(posShrunk.RightContentTargetHeight >= 410.0);

        // Si el NumPad está desactivado, la columna derecha colapsa a 0
        var posHidden = PosMainViewModel.CalcularLayoutResponsivoPos(1024, 640, mostrarNumPad: false, isCalculatorMode: false);
        Assert.Equal(0.0, posHidden.RightColumnWidth);
    }

    private sealed class SpyPrinterService : IPrinterService
    {
        public int OpenDrawerCallCount { get; private set; }
        public Result? FailResult { get; init; }
        public Exception? ExceptionToThrow { get; init; }

        public IReadOnlyList<string> ListarImpresorasInstaladas() => Array.Empty<string>();

        public Task<Result> ImprimirTextoAsync(string contenido, PrinterSettings settings, bool abrirCajon = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Ok());

        public Task<Result> ImprimirRawAsync(byte[] payload, PrinterSettings settings, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Ok());

        public Task<Result> AbrirCajonAsync(PrinterSettings settings, CancellationToken cancellationToken = default)
        {
            OpenDrawerCallCount++;
            if (ExceptionToThrow is not null)
                throw ExceptionToThrow;

            return Task.FromResult(FailResult ?? Result.Ok());
        }
    }
}
