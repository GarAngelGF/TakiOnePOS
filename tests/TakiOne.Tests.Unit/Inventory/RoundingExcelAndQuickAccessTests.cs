using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Infrastructure.Hardware.Barcodes;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Modules.Inventory.Calculators;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Sales.Sales;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.Views.PurchasesReturns;
using TakiOneWUI.Presentation.Views.Settings;
using TakiOneWUI.Shared.Constants;
using Xunit;

namespace TakiOne.Tests.Unit.Inventory;

public sealed class RoundingExcelAndQuickAccessTests
{
    [Theory]
    [InlineData(1.29, 1.00)]
    [InlineData(1.30, 2.00)]
    [InlineData(1.00, 1.00)]
    [InlineData(10.29, 10.00)]
    [InlineData(10.30, 11.00)]
    [InlineData(10.99, 11.00)]
    [InlineData(0.29, 0.00)]
    [InlineData(0.30, 1.00)]
    public void AplicarRedondeoPrecio_RedondeoEntero30_FollowsExactThreshold(decimal entrada, decimal esperado)
    {
        var resultado = CalculadoraMargenService.AplicarRedondeoPrecio(entrada, EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30);
        Assert.Equal(esperado, resultado);
    }

    [Theory]
    [InlineData(1.00, 1.00)]
    [InlineData(1.01, 1.50)]
    [InlineData(1.20, 1.50)]
    [InlineData(1.49, 1.50)]
    [InlineData(1.50, 1.50)]
    [InlineData(1.51, 2.00)]
    [InlineData(1.99, 2.00)]
    [InlineData(25.00, 25.00)]
    public void AplicarRedondeoPrecio_RedondeoMedio50_FollowsExactHalfAndCeilingRules(decimal entrada, decimal esperado)
    {
        var resultado = CalculadoraMargenService.AplicarRedondeoPrecio(entrada, EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50);
        Assert.Equal(esperado, resultado);
    }

    [Theory]
    [InlineData(1.29, 1.29)]
    [InlineData(1.30, 1.30)]
    [InlineData(1.51, 1.51)]
    [InlineData(12.345, 12.35)]
    public void AplicarRedondeoPrecio_SinRedondeo_KeepsExactTwoDecimals(decimal entrada, decimal esperado)
    {
        var resultado = CalculadoraMargenService.AplicarRedondeoPrecio(entrada, EstadosConstants.ModoRedondeoPrecio.SinRedondeo);
        Assert.Equal(esperado, resultado);
    }

    [Fact]
    public void CalcularPrecioSugerido_AppliesConfiguredRoundingRuleAndValidatesMode()
    {
        var calc = new CalculadoraMargenService();

        // Costo 1.00 + 29% = 1.29 -> Entero30 = 1.00, Medio50 = 1.50, SinRedondeo = 1.29
        var r30 = calc.CalcularPrecioSugerido(1.00m, 29m, EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30);
        Assert.True(r30.IsSuccess);
        Assert.Equal(1.00m, r30.Value!.PrecioSugerido);
        Assert.Equal(1.29m, r30.Value.PrecioSinRedondear);

        var r50 = calc.CalcularPrecioSugerido(1.00m, 29m, EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50);
        Assert.True(r50.IsSuccess);
        Assert.Equal(1.50m, r50.Value!.PrecioSugerido);

        var rNone = calc.CalcularPrecioSugerido(1.00m, 29m, EstadosConstants.ModoRedondeoPrecio.SinRedondeo);
        Assert.True(rNone.IsSuccess);
        Assert.Equal(1.29m, rNone.Value!.PrecioSugerido);

        Assert.True(CajaConfigService.ValidarModoRedondeoPrecio("RedondeoEntero30").IsSuccess);
        Assert.True(CajaConfigService.ValidarModoRedondeoPrecio("RedondeoMedio50").IsSuccess);
        Assert.True(CajaConfigService.ValidarModoRedondeoPrecio("SinRedondeo").IsSuccess);
        Assert.True(CajaConfigService.ValidarModoRedondeoPrecio("Invalido").IsFailure);
    }

    [Fact]
    public void ExcelImport_AllowsMissingStockAndUnitColumns_DefaultsToZeroAndPzaAndAppliesRounding()
    {
        using var ms = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Productos");
            // Sin columna Stock ni columna Unidad
            ws.Cell(1, 1).Value = "Nombre";
            ws.Cell(1, 2).Value = "Costo";
            ws.Cell(1, 3).Value = "PrecioVenta";
            ws.Cell(1, 4).Value = "Departamento";
            ws.Cell(1, 5).Value = "Subdepartamento";

            ws.Cell(2, 1).Value = "Galletas Choco";
            ws.Cell(2, 2).Value = 10.00;
            ws.Cell(2, 3).Value = 15.20;
            ws.Cell(2, 4).Value = "Abarrotes";
            ws.Cell(2, 5).Value = "Galletas";

            ws.Cell(3, 1).Value = "Jugo Naranja";
            ws.Cell(3, 2).Value = 12.00;
            ws.Cell(3, 3).Value = 18.51;
            ws.Cell(3, 4).Value = "Bebidas";
            ws.Cell(3, 5).Value = "";

            wb.SaveAs(ms);
        }

        ms.Position = 0;
        var service = new ExcelInventoryImportService(new ThrowingDbContextFactory(), new GeneradorCodigoBarrasService());
        var previewRes = service.AnalizarStreamExcel(ms, "sin_stock_unidad.xlsx", EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50);

        Assert.True(previewRes.IsSuccess);
        var preview = previewRes.Value!;
        Assert.False(preview.TieneColumnaStock);
        Assert.False(preview.TieneColumnaUnidad);
        Assert.Equal(2, preview.FilasValidas);
        Assert.Equal(0, preview.FilasConError);

        var fila1 = preview.Filas[0];
        Assert.True(fila1.EsValida);
        Assert.Null(fila1.CodigoProducto); // Se autogenerará
        Assert.Equal(0m, fila1.StockInicial);
        Assert.Equal("PZA", fila1.UnidadMedida);
        Assert.Equal(15.50m, fila1.PrecioVentaFinal); // 15.20 -> 15.50 en RedondeoMedio50
        Assert.Equal("Abarrotes", fila1.DepartamentoNombre);
        Assert.Equal("Galletas", fila1.SubdepartamentoNombre);

        var fila2 = preview.Filas[1];
        Assert.True(fila2.EsValida);
        Assert.Equal(0m, fila2.StockInicial);
        Assert.Equal("PZA", fila2.UnidadMedida);
        Assert.Equal(19.00m, fila2.PrecioVentaFinal); // 18.51 -> 19.00 en RedondeoMedio50
    }

    [Fact]
    public void ExcelImport_AllowsBlankStockAndUnitCellsWhenColumnsExist()
    {
        using var ms = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Productos");
            ws.Cell(1, 1).Value = "Codigo";
            ws.Cell(1, 2).Value = "Nombre";
            ws.Cell(1, 3).Value = "Precio";
            ws.Cell(1, 4).Value = "Cantidad";
            ws.Cell(1, 5).Value = "Unidad";

            ws.Cell(2, 1).Value = "SKU-001";
            ws.Cell(2, 2).Value = "Agua 1L";
            ws.Cell(2, 3).Value = 11.30;
            ws.Cell(2, 4).Value = ""; // Vacío -> 0
            ws.Cell(2, 5).Value = ""; // Vacío -> PZA

            ws.Cell(3, 1).Value = "SKU-002";
            ws.Cell(3, 2).Value = "Azúcar";
            ws.Cell(3, 3).Value = 22.29;
            ws.Cell(3, 4).Value = 5;
            ws.Cell(3, 5).Value = "Kilo"; // Normalizado -> KG

            wb.SaveAs(ms);
        }

        ms.Position = 0;
        var service = new ExcelInventoryImportService(new ThrowingDbContextFactory(), new GeneradorCodigoBarrasService());
        var previewRes = service.AnalizarStreamExcel(ms, "celdas_vacias.xlsx", EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30);

        Assert.True(previewRes.IsSuccess);
        var preview = previewRes.Value!;
        Assert.True(preview.TieneColumnaStock);
        Assert.True(preview.TieneColumnaUnidad);
        Assert.Equal(2, preview.FilasValidas);
        Assert.Equal(0, preview.FilasConError);

        Assert.Equal(0m, preview.Filas[0].StockInicial);
        Assert.Equal("PZA", preview.Filas[0].UnidadMedida);
        Assert.Equal(12.00m, preview.Filas[0].PrecioVentaFinal); // 11.30 -> 12.00

        Assert.Equal(5m, preview.Filas[1].StockInicial);
        Assert.Equal("KG", preview.Filas[1].UnidadMedida);
        Assert.Equal(22.00m, preview.Filas[1].PrecioVentaFinal); // 22.29 -> 22.00
    }

    [Fact]
    public void QuickAccessHierarchy_OrdersRootDepartmentsSubdepartmentsAndDirectProductsAlphabetically()
    {
        var departamentos = new[]
        {
            new DepartamentoDto(1, 1, "Lácteos", null, true, null, "#EFF6FF", 1, null, null, 0),
            new DepartamentoDto(2, 1, "Abarrotes", null, true, null, "#EFF6FF", 9, null, null, 0),
            new DepartamentoDto(3, 1, "Bebidas", null, true, null, "#EFF6FF", 2, null, null, 2),
            new DepartamentoDto(4, 1, "Inactivo", null, false, null, "#EFF6FF", 0, null, null, 0),
            new DepartamentoDto(10, 1, "Refrescos", null, true, null, "#EFF6FF", 1, 3, "Bebidas", 0),
            new DepartamentoDto(11, 1, "Aguas", null, true, null, "#EFF6FF", 5, 3, "Bebidas", 0),
            new DepartamentoDto(12, 1, "Jugos Inactivos", null, false, null, "#EFF6FF", 0, 3, "Bebidas", 0)
        };

        // 1. Nivel raíz: SOLO departamentos principales activos ordenados alfabéticamente
        var raices = AccesoRapidoPosService.ObtenerDepartamentosRaizOrdenados(departamentos);
        Assert.Equal(new[] { "Abarrotes", "Bebidas", "Lácteos" }, raices.Select(d => d.Nombre).ToArray());

        // 2. Subdepartamentos de Bebidas ordenados alfabéticamente (sin inactivos)
        var subsBebidas = AccesoRapidoPosService.ObtenerSubdepartamentosOrdenados(departamentos, 3);
        Assert.Equal(new[] { "Aguas", "Refrescos" }, subsBebidas.Select(d => d.Nombre).ToArray());

        // 3. Productos directos de un departamento ordenados alfabéticamente (sin productos de subdeptos ni GENERAL ni inactivos)
        var productos = new[]
        {
            CrearProducto("P1", 3, "Té Helado", true),
            CrearProducto("P2", 3, "Café Frío", true),
            CrearProducto("P3", 10, "Cola 600ml", true), // En subdepto Refrescos (no directo de Bebidas)
            CrearProducto("P4", 3, "Descontinuado", false),
            CrearProducto(ProductoSistemaConstants.CodigoGeneral, 3, "General", true),
            CrearProducto("P5", 10, "Agua Mineral", true)
        };

        var directosBebidas = AccesoRapidoPosService.ObtenerProductosDirectosOrdenados(productos, 3);
        Assert.Equal(new[] { "Café Frío", "Té Helado" }, directosBebidas.Select(p => p.Nombre).ToArray());

        var directosRefrescos = AccesoRapidoPosService.ObtenerProductosDirectosOrdenados(productos, 10);
        Assert.Equal(new[] { "Agua Mineral", "Cola 600ml" }, directosRefrescos.Select(p => p.Nombre).ToArray());
    }

    [Fact]
    public void NavigationService_RoutesSeparatePurchasesReturnsAndSettingsOptions()
    {
        Assert.Equal(typeof(PurchasesPage), NavigationService.ResolveRoutePageType("Purchases"));
        Assert.Equal(typeof(ReturnsPage), NavigationService.ResolveRoutePageType("Returns"));
        Assert.Null(NavigationService.ResolveRoutePageType("PurchasesReturns"));
        Assert.Equal(typeof(HardwareSettingsPage), NavigationService.ResolveRoutePageType("HardwareSettings"));
        Assert.Equal(typeof(ExcelInventoryImportPage), NavigationService.ResolveRoutePageType("ExcelInventoryImport"));
    }

    private static ProductoDto CrearProducto(string codigo, int departamentoId, string nombre, bool activo) =>
        new(
            codigo, 1, departamentoId, "Depto", nombre, null, "INTERNO", false, false, true,
            "PZA", 10m, 20m, null, 5m, 0m, 5m, 1m, activo, null, "#F8FAFC", false);

    private sealed class ThrowingDbContextFactory : IDbContextFactory<TakiOneDbContext>
    {
        public TakiOneDbContext CreateDbContext() =>
            throw new InvalidOperationException("No debería abrirse conexión DB al analizar archivo Excel en memoria.");
    }
}
