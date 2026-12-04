using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI;
using TakiOneWUI.Data.Initialization;
using TakiOneWUI.Infrastructure.Platform.Configuration;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Reports;
using TakiOneWUI.Presentation.Views.Reports;
using Xunit;

namespace TakiOne.Tests.Unit;

public sealed class DeploymentAndHistoryTests
{
    [Fact]
    public void SqlBatchSplitter_SplitsByGoStatementsWithoutBreakingStringsOrEmptyBlocks()
    {
        const string sql = """
            -- Header comment
            IF DB_ID(N'TakiOneBD') IS NULL
            BEGIN
                CREATE DATABASE [TakiOneBD];
            END
            GO

            USE [TakiOneBD];
            go -- inline comment after GO

            -- Comment-only batch should be ignored
            GO

            CREATE TABLE [dbo].[Sample] (
                [Id] INT NOT NULL,
                [Note] NVARCHAR(50) NOT NULL DEFAULT N'GO inside string stays intact'
            );
            GO 2
            """;

        var batches = SqlBatchSplitter.SplitByGo(sql);

        Assert.Equal(3, batches.Count);
        Assert.True(SqlBatchSplitter.IsDatabaseCreationOrSwitchOnlyBatch(batches[0]));
        Assert.True(SqlBatchSplitter.IsDatabaseCreationOrSwitchOnlyBatch(batches[1]));
        Assert.False(SqlBatchSplitter.IsDatabaseCreationOrSwitchOnlyBatch(batches[2]));
        Assert.Contains("GO inside string stays intact", batches[2]);
    }

    [Fact]
    public void DatabaseInitializerService_ComputePendingMigrations_OrdersChronologicallyAndIsIdempotent()
    {
        var available = new[]
        {
            @"C:\app\database\migrations\20261204_05_redondeo_precios_negocios.sql",
            @"C:\app\database\migrations\20261128_01_mp_oauth_pkce_point.sql",
            @"C:\app\database\migrations\20261204_03_subdeptos.sql",
            @"C:\app\database\migrations\20261205_06_nuevo_cambio.sql"
        };

        var applied = new[]
        {
            "20261128_01_mp_oauth_pkce_point.sql",
            "20261204_03_SUBDEPTOS.sql" // Case-insensitive check
        };

        var pending = DatabaseInitializerService.ComputePendingMigrations(available, applied);

        Assert.Equal(2, pending.Count);
        Assert.Equal("20261204_05_redondeo_precios_negocios.sql", pending[0]);
        Assert.Equal("20261205_06_nuevo_cambio.sql", pending[1]);

        var nonePending = DatabaseInitializerService.ComputePendingMigrations(
            available,
            applied.Concat(pending));
        Assert.Empty(nonePending);
    }

    [Fact]
    public void AppConfigurationService_CopiesBaseOnceAndPreservesUserChangesAcrossUpdates()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"takione_cfg_test_{Guid.NewGuid():N}");
        var baseDir = Path.Combine(tempRoot, "install");
        var userDir = Path.Combine(tempRoot, "localappdata");
        Directory.CreateDirectory(baseDir);

        try
        {
            var baseSettingsPath = Path.Combine(baseDir, "appsettings.json");
            File.WriteAllText(baseSettingsPath, """
                {
                  "ConnectionStrings": {
                    "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;"
                  },
                  "MercadoPagoGateway": {
                    "BaseUrl": "https://localhost:7145",
                    "GatewayApiKey": "base-key"
                  }
                }
                """);

            var svc = new AppConfigurationService(userDir, baseDir);
            var firstLoad = svc.LoadSettings();

            Assert.True(File.Exists(firstLoad.ConfigFilePath));
            Assert.Contains(@"(localdb)\MSSQLLocalDB", firstLoad.ConnectionString);

            // Simular personalización del cliente + actualización del instalador con un appsettings.json nuevo
            File.WriteAllText(firstLoad.ConfigFilePath, """
                {
                  "ConnectionStrings": {
                    "DefaultConnection": "Server=.\\SQLEXPRESS;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;"
                  },
                  "MercadoPagoGateway": {
                    "BaseUrl": "https://gateway.cliente.local",
                    "GatewayApiKey": "custom-secret"
                  }
                }
                """);

            File.WriteAllText(baseSettingsPath, """
                {
                  "ConnectionStrings": {
                    "DefaultConnection": "Server=UPDATED_SHOULD_NOT_OVERWRITE;Database=TakiOneBD;Trusted_Connection=True;"
                  }
                }
                """);

            var secondLoad = svc.LoadSettings();
            Assert.Contains(@".\SQLEXPRESS", secondLoad.ConnectionString);
            Assert.Equal("https://gateway.cliente.local", secondLoad.GatewayOptions.BaseUrl);
            Assert.Equal("custom-secret", secondLoad.GatewayOptions.GatewayApiKey);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void NavigationAndDi_ResolveAllSeparatedHistoryRoutesAndViewModels()
    {
        Assert.Equal(typeof(PurchasesHistoryPage), NavigationService.ResolveRoutePageType("PurchasesHistory"));
        Assert.Equal(typeof(SuppliersHistoryPage), NavigationService.ResolveRoutePageType("SuppliersHistory"));
        Assert.Equal(typeof(PurchaseOrdersHistoryPage), NavigationService.ResolveRoutePageType("PurchaseOrdersHistory"));

        using var provider = App.ConfigureServices("Server=localhost;Database=TakiOneBD;Trusted_Connection=True;TrustServerCertificate=True;");
        Assert.NotNull(provider.GetRequiredService<PurchasesHistoryViewModel>());
        Assert.NotNull(provider.GetRequiredService<SuppliersHistoryViewModel>());
        Assert.NotNull(provider.GetRequiredService<PurchaseOrdersHistoryViewModel>());
        Assert.NotNull(provider.GetRequiredService<AppConfigurationService>());
        Assert.NotNull(provider.GetRequiredService<DatabaseInitializerService>());
    }
}
