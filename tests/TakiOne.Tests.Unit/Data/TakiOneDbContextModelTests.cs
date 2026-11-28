using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Data.Extensions;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Data.Generated.Views;
using Xunit;

namespace TakiOne.Tests.Unit.Data;

public sealed class TakiOneDbContextModelTests
{
    private const string DummyConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;";

    [Fact]
    public void Model_ShouldBuildCleanly_WithAllTablesViewsAndTriggers()
    {
        var services = new ServiceCollection();
        services.AddTakiOneData(DummyConnectionString);

        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IDbContextFactory<TakiOneDbContext>>();
        using var context = factory.CreateDbContext();

        var model = context.Model;

        // 40 tablas + 5 vistas keyless = 45 tipos de entidad
        Assert.Equal(45, model.GetEntityTypes().Count());

        // Verificar triggers explícitos en Partials/TakiOneDbContext.Partial.cs (Regla 4.4)
        var movimientosCaja = model.FindEntityType(typeof(MovimientosCaja))!;
        Assert.Contains(movimientosCaja.GetTriggers(), t => t.GetDatabaseName() == "TR_MovimientosCaja_ValidarSigno");

        var abonosPedido = model.FindEntityType(typeof(AbonosPedidoCliente))!;
        Assert.Contains(abonosPedido.GetTriggers(), t => t.GetDatabaseName() == "TR_AbonosPedidoCliente_ValidarLimite");

        // Verificar las 5 vistas keyless (Regla 4.3)
        AssertKeylessView(model, typeof(VwSesionesCajaResumen), "vw_SesionesCajaResumen", "pos");
        AssertKeylessView(model, typeof(VwPedidosClientesResumen), "vw_PedidosClientesResumen", "pos");
        AssertKeylessView(model, typeof(VwReporteVentasSeparado), "vw_ReporteVentasSeparado", "pos");
        AssertKeylessView(model, typeof(VwGastosRecurrentesPendientes), "vw_GastosRecurrentesPendientes", "pos");
        AssertKeylessView(model, typeof(VwAlertasStockBajo), "vw_AlertasStockBajo", "inv");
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
