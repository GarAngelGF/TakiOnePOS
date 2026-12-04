using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Modules.Reports.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Reports;

public enum PeriodoAuditoriaCajon
{
    Hoy,
    Ayer,
    Semana,
    Mes,
    TresMeses,
    Personalizado
}

public sealed class DrawerOpeningsReportViewModel : ViewModelBase
{
    private readonly ReporteAperturasCajonService _service;
    private readonly ISessionContext _session;

    public DrawerOpeningsReportViewModel(
        ReporteAperturasCajonService service,
        ISessionContext session)
    {
        _service = service;
        _session = session;
    }

    public ISessionContext Session => _session;

    public static (DateTime DesdeUtc, DateTime HastaUtc) CalcularRangoLocalAUte(
        PeriodoAuditoriaCajon periodo,
        DateTime? desdeLocal = null,
        DateTime? hastaLocal = null)
    {
        var hoyLocal = DateTime.Today;
        DateTime inicioLocal;
        DateTime finLocal;

        switch (periodo)
        {
            case PeriodoAuditoriaCajon.Hoy:
                inicioLocal = hoyLocal;
                finLocal = hoyLocal.AddDays(1).AddTicks(-1);
                break;
            case PeriodoAuditoriaCajon.Ayer:
                inicioLocal = hoyLocal.AddDays(-1);
                finLocal = hoyLocal.AddTicks(-1);
                break;
            case PeriodoAuditoriaCajon.Semana:
                inicioLocal = hoyLocal.AddDays(-6);
                finLocal = hoyLocal.AddDays(1).AddTicks(-1);
                break;
            case PeriodoAuditoriaCajon.Mes:
                inicioLocal = hoyLocal.AddMonths(-1);
                finLocal = hoyLocal.AddDays(1).AddTicks(-1);
                break;
            case PeriodoAuditoriaCajon.TresMeses:
                inicioLocal = hoyLocal.AddMonths(-3);
                finLocal = hoyLocal.AddDays(1).AddTicks(-1);
                break;
            default:
                inicioLocal = (desdeLocal ?? hoyLocal.AddDays(-7)).Date;
                finLocal = (hastaLocal ?? hoyLocal).Date.AddDays(1).AddTicks(-1);
                break;
        }

        return (inicioLocal.ToUniversalTime(), finLocal.ToUniversalTime());
    }

    public Task<Result<ReporteAperturasCajonDto>> CargarAsync(
        PeriodoAuditoriaCajon periodo,
        bool soloManualesSinVenta,
        DateTime? desdeLocal = null,
        DateTime? hastaLocal = null)
    {
        var (desdeUtc, hastaUtc) = CalcularRangoLocalAUte(periodo, desdeLocal, hastaLocal);
        return _service.GenerarAsync(_session.SucursalId ?? 0, desdeUtc, hastaUtc, soloManualesSinVenta);
    }
}
