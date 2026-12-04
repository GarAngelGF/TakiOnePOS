using Microsoft.Extensions.DependencyInjection;
using TakiOneWUI.Modules.Reports.Exporters;
using TakiOneWUI.Modules.Reports.Services;

namespace TakiOneWUI.Modules.Reports;

public static class DependencyInjection
{
    public static IServiceCollection AddReportsModule(this IServiceCollection services)
    {
        services.AddTransient<ReporteVentasService>();
        services.AddTransient<ReporteCorteCajaService>();
        services.AddTransient<ReporteAperturasCajonService>();
        services.AddTransient<ReportePedidosService>();
        services.AddTransient<ReporteGastosService>();
        services.AddTransient<ReporteStockService>();
        services.AddSingleton<CsvReportExporter>();
        services.AddSingleton<PdfReportExporter>();
        services.AddTransient<ReportDirectPrinter>();
        return services;
    }
}
