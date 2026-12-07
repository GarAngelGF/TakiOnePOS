using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI;
using TakiOneWUI.Presentation.ViewModels.Inventory;
using TakiOneWUI.Presentation.ViewModels.Settings;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;
using Xunit;

namespace TakiOne.Tests.Unit;

public sealed class UiUxNavigationAndTopBarTests
{
    private const string DummyConn = "Server=localhost;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;";

    [Fact]
    public void MainWindow_CalcularLayoutBarraSuperior_CompactsAcrossBreakpointsWithoutWrapping()
    {
        // Amplio (1366x768)
        var wide = MainWindow.CalcularLayoutBarraSuperior(1366, 768, EstadosConstants.TecladoVirtual.Completo);
        Assert.False(wide.EsCompacto);
        Assert.False(wide.EsUltraCompacto);
        Assert.Equal(46.0, wide.ButtonMinHeight);
        Assert.Equal("← Punto de Venta", wide.PosLabel);
        Assert.Equal("☰ Menú", wide.MenuLabel);
        Assert.Equal("Cambiar Usuario", wide.SwitchUserLabel);
        Assert.Equal("Salir", wide.LogoutLabel);
        Assert.Equal("⌨ Teclado: Completo", wide.KeyboardLabel);
        Assert.True(wide.MostrarSubtitulo);

        // Mediano (1024x768 y 900x700)
        var medium = MainWindow.CalcularLayoutBarraSuperior(960, 700, EstadosConstants.TecladoVirtual.SoloNumerico);
        Assert.True(medium.EsCompacto);
        Assert.False(medium.EsUltraCompacto);
        Assert.Equal(40.0, medium.ButtonMinHeight);
        Assert.Equal("← POS", medium.PosLabel);
        Assert.Equal("☰ Menú", medium.MenuLabel);
        Assert.Equal("Usuario", medium.SwitchUserLabel);
        Assert.Equal("⌨ Numérico", medium.KeyboardLabel);
        Assert.True(medium.MostrarSubtitulo);

        // Angosto (720x600)
        var narrow = MainWindow.CalcularLayoutBarraSuperior(720, 600, EstadosConstants.TecladoVirtual.Desactivado);
        Assert.True(narrow.EsCompacto);
        Assert.True(narrow.EsUltraCompacto);
        Assert.Equal(36.0, narrow.ButtonMinHeight);
        Assert.Equal("← POS", narrow.PosLabel);
        Assert.Equal("☰", narrow.MenuLabel);
        Assert.Equal("⌨", narrow.KeyboardLabel);
        Assert.Equal("Usuario", narrow.SwitchUserLabel);
        Assert.True(narrow.MostrarSubtitulo);

        // Muy angosto (< 640px): oculta subtítulo para conservar espacio en 1 fila
        var tiny = MainWindow.CalcularLayoutBarraSuperior(580, 500, EstadosConstants.TecladoVirtual.Completo);
        Assert.True(tiny.EsUltraCompacto);
        Assert.False(tiny.MostrarSubtitulo);
    }

    [Fact]
    public void ViewModels_ProvideSafeDefaultsWithoutColorOrOrderUiInputs()
    {
        using var sp = App.ConfigureServices(DummyConn);

        var prodVm = sp.GetRequiredService<ProductEditorViewModel>();
        Assert.Equal("#F5F7FA", prodVm.ColorTarjetaHex);
        prodVm.Nombre = "Producto Prueba";
        prodVm.LimpiarFormulario();
        Assert.Equal(string.Empty, prodVm.Nombre);
        Assert.Equal("#F5F7FA", prodVm.ColorTarjetaHex);

        var usrVm = sp.GetRequiredService<UsersSettingsViewModel>();
        Assert.Equal("#0F2744", usrVm.ColorHex);
        usrVm.LimpiarFormulario();
        Assert.Equal("#0F2744", usrVm.ColorHex);
    }

    [Fact]
    public async Task ProductAndInventoryViewModels_ValidateBeforeDbWhenSessionOrInputMissing()
    {
        using var sp = App.ConfigureServices(DummyConn);

        var prodVm = sp.GetRequiredService<ProductEditorViewModel>();
        var desactFail = await prodVm.DesactivarAsync(string.Empty);
        Assert.True(desactFail.IsFailure);
        Assert.Equal(ErrorCodes.ValidationError, desactFail.ErrorCode);

        var invVm = sp.GetRequiredService<InventoryViewModel>();
        var deptoFail = await invVm.GuardarDepartamentoAsync(null, string.Empty);
        Assert.True(deptoFail.IsFailure);
        Assert.Equal(ErrorCodes.ValidationError, deptoFail.ErrorCode);
    }
}
