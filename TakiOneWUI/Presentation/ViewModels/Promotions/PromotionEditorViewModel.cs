using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Modules.Promotions.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Promotions;

public sealed class PromotionEditorViewModel : ViewModelBase
{
    private readonly PromocionService _service;
    private readonly ISessionContext _session;

    public PromotionEditorViewModel(PromocionService service, ISessionContext session)
    {
        _service = service;
        _session = session;
    }

    public Task<Result<PromocionDto>> GuardarAsync(
        int? id,
        string nombre,
        string tipo,
        string alcance,
        decimal? valorDescuento,
        int? nCompra,
        int? mPaga,
        decimal? montoMinimo,
        DateTime inicio,
        DateTime? fin,
        string? codigoCondicion,
        decimal cantCondicion,
        string? codigoBeneficio,
        decimal cantBeneficio)
    {
        var condiciones = string.IsNullOrWhiteSpace(codigoCondicion)
            ? new List<CondicionPromocionDto>()
            : new List<CondicionPromocionDto> { new(codigoCondicion.Trim(), cantCondicion > 0m ? cantCondicion : 1m) };

        var beneficios = string.IsNullOrWhiteSpace(codigoBeneficio)
            ? new List<BeneficioPromocionDto>()
            : new List<BeneficioPromocionDto> { new(codigoBeneficio.Trim(), cantBeneficio > 0m ? cantBeneficio : 1m, tipo == "REGALO_COMPRA") };

        return _service.GuardarAsync(new GuardarPromocionRequestDto(
            id,
            _session.NegocioId ?? 0,
            _session.UsuarioId ?? 0,
            nombre,
            null,
            tipo,
            alcance,
            valorDescuento,
            nCompra,
            mPaga,
            montoMinimo,
            CantidadMinimaCompra: null,
            inicio,
            fin,
            Activa: true,
            condiciones,
            beneficios));
    }
}
