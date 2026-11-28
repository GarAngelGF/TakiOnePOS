using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Modules.Promotions.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Promotions;

public sealed class PromotionsViewModel : ViewModelBase
{
    private readonly PromocionService _service;
    private readonly ISessionContext _session;

    public PromotionsViewModel(PromocionService service, ISessionContext session)
    {
        _service = service;
        _session = session;
    }

    public Task<Result<IReadOnlyList<PromocionDto>>> ListarAsync() =>
        _service.ListarAsync(_session.NegocioId ?? 0, soloVigentes: false);

    public Task<Result<PromocionDto>> ReactivarAsync(int promocionId, DateTime nuevaFechaFin, string? motivo) =>
        _service.ReactivarPromocionAsync(new ReactivarPromocionRequestDto(
            promocionId,
            _session.NegocioId ?? 0,
            _session.UsuarioId ?? 0,
            DateTime.UtcNow,
            nuevaFechaFin,
            motivo));

    public Task<Result> DesactivarAsync(int promocionId) =>
        _service.DesactivarAsync(_session.NegocioId ?? 0, promocionId);

    public Task<Result<IReadOnlyList<HistorialAplicacionDto>>> ObtenerHistorialAplicacionesAsync() =>
        _service.ObtenerHistorialAplicacionesAsync(_session.NegocioId ?? 0);
}
