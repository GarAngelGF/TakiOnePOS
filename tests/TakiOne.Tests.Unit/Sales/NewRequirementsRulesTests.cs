using TakiOneWUI.Infrastructure.Hardware.Printing;
using TakiOneWUI.Infrastructure.Platform.Storage;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Presentation.Controls;
using TakiOneWUI.Presentation.ViewModels.Pos;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;
using Xunit;

namespace TakiOne.Tests.Unit.Sales;

public sealed class NewRequirementsRulesTests
{
    // =========================================================================
    // 1. CALCULADORA EN NUMPAD Y CARGO RÁPIDO "GENERAL"
    // =========================================================================

    [Fact]
    public void CalculatorEngine_EvaluatesArithmeticPrecedenceAndDecimalsCorrectly()
    {
        var calc = new CalculatorEngine();

        // 2 + 3 × 4 = 14
        calc.InputDigit("2");
        calc.InputOperator("+");
        calc.InputDigit("3");
        calc.InputOperator("×");
        calc.InputDigit("4");
        Assert.True(calc.Evaluate());
        Assert.Equal("14", calc.DisplayText);
        Assert.True(calc.TryGetPositiveChargeAmount(out var monto1));
        Assert.Equal(14.00m, monto1);

        // Encadenamiento tras '=': 14 + 5.75 = 19.75
        calc.InputOperator("+");
        calc.InputDigit("5");
        calc.InputDecimal();
        calc.InputDigit("7");
        calc.InputDigit("5");
        Assert.True(calc.Evaluate());
        Assert.Equal("19.75", calc.DisplayText);
        Assert.True(calc.TryGetPositiveChargeAmount(out var monto2));
        Assert.Equal(19.75m, monto2);
    }

    [Fact]
    public void CalculatorEngine_HandlesDivisionByZeroAndNegativeResultsSafely()
    {
        var calc = new CalculatorEngine();
        calc.InputDigit("1");
        calc.InputDigit("0");
        calc.InputOperator("÷");
        calc.InputDigit("0");

        Assert.False(calc.Evaluate());
        Assert.True(calc.HasError);
        Assert.False(calc.TryGetPositiveChargeAmount(out _));

        // Recuperación limpia tras error
        calc.InputDigit("5");
        calc.InputOperator("-");
        calc.InputDigit("9");
        Assert.True(calc.Evaluate());
        Assert.Equal("-4", calc.DisplayText);
        Assert.False(calc.TryGetPositiveChargeAmount(out _));
    }

    [Fact]
    public void CrearLineaCargoGeneral_ValidatesPositiveAmountAndUsesSystemGeneralCode()
    {
        var resDefault = PosMainViewModel.CrearLineaCargoGeneral(45.50m);
        Assert.True(resDefault.IsSuccess);
        Assert.Equal(ProductoSistemaConstants.CodigoGeneral, resDefault.Value!.CodigoProducto);
        Assert.Equal("General", resDefault.Value.NombreMostrar);
        Assert.Equal(1m, resDefault.Value.Cantidad);
        Assert.Equal(45.50m, resDefault.Value.PrecioUnitario);
        Assert.True(resDefault.Value.EsCargoGeneral);

        var resCustom = PosMainViewModel.CrearLineaCargoGeneral(120m, "Corte especial");
        Assert.True(resCustom.IsSuccess);
        Assert.Equal("Corte especial", resCustom.Value!.NombreMostrar);
        Assert.Equal("Corte especial", resCustom.Value.DescripcionPersonalizada);

        var resCero = PosMainViewModel.CrearLineaCargoGeneral(0m);
        Assert.True(resCero.IsFailure);
        Assert.Equal(ErrorCodes.ValidationError, resCero.ErrorCode);

        var resNeg = PosMainViewModel.CrearLineaCargoGeneral(-10m);
        Assert.True(resNeg.IsFailure);
    }

    // =========================================================================
    // 2. SUBDEPARTAMENTOS: MÁXIMO 1 SUBNIVEL, N SUBDEPARTAMENTOS
    // =========================================================================

    [Fact]
    public void DepartamentoService_ReglaUnNivelSubdepartamento_PermiteHijosDeRaizYRechazaNivel2()
    {
        // Departamento raíz válido
        Assert.True(DepartamentoService.ValidarReglaUnNivelSubdepartamento(
            departamentoId: null, padreId: null, padreExisteEnMismoNegocio: false, padreDepartamentoPadreId: null, entidadYaTieneHijos: false).IsSuccess);

        // N subdepartamentos dentro de un departamento raíz (padreDepartamentoPadreId == null)
        Assert.True(DepartamentoService.ValidarReglaUnNivelSubdepartamento(
            departamentoId: null, padreId: 10, padreExisteEnMismoNegocio: true, padreDepartamentoPadreId: null, entidadYaTieneHijos: false).IsSuccess);

        // Rechazar subdepartamento dentro de otro subdepartamento (padreDepartamentoPadreId != null)
        var subEnSub = DepartamentoService.ValidarReglaUnNivelSubdepartamento(
            departamentoId: null, padreId: 25, padreExisteEnMismoNegocio: true, padreDepartamentoPadreId: 10, entidadYaTieneHijos: false);
        Assert.True(subEnSub.IsFailure);
        Assert.Equal(ErrorCodes.ValidationError, subEnSub.ErrorCode);

        // Rechazar auto-referencia
        var autoPadre = DepartamentoService.ValidarReglaUnNivelSubdepartamento(
            departamentoId: 10, padreId: 10, padreExisteEnMismoNegocio: true, padreDepartamentoPadreId: null, entidadYaTieneHijos: false);
        Assert.True(autoPadre.IsFailure);

        // Rechazar convertir en subdepartamento un padre que ya tiene subdepartamentos
        var padreConHijos = DepartamentoService.ValidarReglaUnNivelSubdepartamento(
            departamentoId: 10, padreId: 12, padreExisteEnMismoNegocio: true, padreDepartamentoPadreId: null, entidadYaTieneHijos: true);
        Assert.True(padreConHijos.IsFailure);

        // Rechazar padre inexistente en el negocio
        var padreAjeno = DepartamentoService.ValidarReglaUnNivelSubdepartamento(
            departamentoId: null, padreId: 99, padreExisteEnMismoNegocio: false, padreDepartamentoPadreId: null, entidadYaTieneHijos: false);
        Assert.True(padreAjeno.IsFailure);
        Assert.Equal(ErrorCodes.NotFound, padreAjeno.ErrorCode);
    }

    // =========================================================================
    // 3. ALMACENAMIENTO LOCAL DE IMÁGENES (FUERA DE BD) Y FALLBACK SEGURO
    // =========================================================================

    [Fact]
    public async Task LocalImageStorageService_SavesReplacesDeletesAndHandlesMissingFilesSafely()
    {
        var ct = TestContext.Current.CancellationToken;
        var tempBase = Path.Combine(Path.GetTempPath(), $"TakiOneImgTest_{Guid.NewGuid():N}");
        var srcDir = Path.Combine(tempBase, "src");
        var storageRoot = Path.Combine(tempBase, "storage");
        Directory.CreateDirectory(srcDir);

        try
        {
            var img1 = Path.Combine(srcDir, "producto1.png");
            var img2 = Path.Combine(srcDir, "producto2.jpg");
            var badFile = Path.Combine(srcDir, "script.exe");
            await File.WriteAllBytesAsync(img1, new byte[] { 137, 80, 78, 71 }, ct);
            await File.WriteAllBytesAsync(img2, new byte[] { 255, 216, 255, 224 }, ct);
            await File.WriteAllBytesAsync(badFile, new byte[] { 77, 90 }, ct);

            var storage = new LocalImageStorageService(storageRoot);

            // Guardar primera imagen en Products
            var save1 = await storage.GuardarImagenAsync(img1, LocalImageStorageService.ProductsFolder, null, ct);
            Assert.True(save1.IsSuccess);
            Assert.StartsWith("Products/", save1.Value);

            var abs1 = storage.ResolverRutaAbsolutaExistente(save1.Value);
            Assert.NotNull(abs1);
            Assert.True(File.Exists(abs1));

            // Reemplazar imagen: debe crear nueva copia y borrar la anterior
            var save2 = await storage.GuardarImagenAsync(img2, LocalImageStorageService.ProductsFolder, save1.Value, ct);
            Assert.True(save2.IsSuccess);
            Assert.NotEqual(save1.Value, save2.Value);
            Assert.False(File.Exists(abs1));

            var abs2 = storage.ResolverRutaAbsolutaExistente(save2.Value);
            Assert.NotNull(abs2);
            Assert.True(File.Exists(abs2));

            // Formato inválido rechazado
            var invalid = await storage.GuardarImagenAsync(badFile, LocalImageStorageService.DepartmentsFolder, null, ct);
            Assert.True(invalid.IsFailure);
            Assert.Equal(ErrorCodes.ValidationError, invalid.ErrorCode);

            // Path traversal y archivo faltante retornan null (fallback seguro)
            Assert.Null(storage.ResolverRutaAbsolutaExistente("../outside.png"));
            Assert.Null(storage.ResolverRutaAbsolutaExistente("Products/no_existe.png"));

            // Eliminación controlada
            storage.EliminarImagenSiExiste(save2.Value);
            Assert.Null(storage.ResolverRutaAbsolutaExistente(save2.Value));
        }
        finally
        {
            if (Directory.Exists(tempBase))
                Directory.Delete(tempBase, recursive: true);
        }
    }

    // =========================================================================
    // 4. IMPRESORAS DETECTADAS Y COMANDO GENERAL DE CAJÓN
    // =========================================================================

    [Fact]
    public void PrinterDiscoveryAndStandardDrawerPulse_WorkSafely()
    {
        var trigger = new DrawerTrigger();
        var spooler = new SpoolerPrinter(new TicketBuilder(), trigger);
        var escPos = new EscPosPrinter(spooler, new TicketBuilder(), trigger);

        var detected = escPos.ListarImpresorasInstaladas();
        Assert.NotNull(detected);
        Assert.Equal(DrawerTrigger.DefaultPulse, trigger.ObtenerPulsoEstandar());
        Assert.Equal("1B700019FA", DrawerTrigger.DefaultPulseHex);
    }
}
