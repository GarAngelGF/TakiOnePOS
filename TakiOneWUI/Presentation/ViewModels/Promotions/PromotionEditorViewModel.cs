using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Modules.Promotions.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Promotions;

public sealed class PromotionEditorViewModel : ViewModelBase
{
    private readonly PromocionService _service;
    private readonly ISessionContext _session;

    private int? _promocionEditandoId;
    private string _nombre = string.Empty;
    private string _tipo = "PORCENTAJE";
    private string _alcance = "COMPRA_GENERAL";
    private string _valorDescuentoTexto = "10";
    private string _nCompraTexto = string.Empty;
    private string _mPagaTexto = string.Empty;
    private string _montoMinimoTexto = string.Empty;
    private string _codigoCondicion = string.Empty;
    private string _cantidadCondicionTexto = "1";
    private string _codigoBeneficio = string.Empty;
    private string _cantidadBeneficioTexto = "1";

    public PromotionEditorViewModel(PromocionService service, ISessionContext session)
    {
        _service = service;
        _session = session;
    }

    public int? PromocionEditandoId
    {
        get => _promocionEditandoId;
        set => SetProperty(ref _promocionEditandoId, value);
    }

    public string Nombre
    {
        get => _nombre;
        set => SetProperty(ref _nombre, value);
    }

    public string Tipo
    {
        get => _tipo;
        set => SetProperty(ref _tipo, value);
    }

    public string Alcance
    {
        get => _alcance;
        set => SetProperty(ref _alcance, value);
    }

    public string ValorDescuentoTexto
    {
        get => _valorDescuentoTexto;
        set => SetProperty(ref _valorDescuentoTexto, value);
    }

    public string NCompraTexto
    {
        get => _nCompraTexto;
        set => SetProperty(ref _nCompraTexto, value);
    }

    public string MPagaTexto
    {
        get => _mPagaTexto;
        set => SetProperty(ref _mPagaTexto, value);
    }

    public string MontoMinimoTexto
    {
        get => _montoMinimoTexto;
        set => SetProperty(ref _montoMinimoTexto, value);
    }

    public string CodigoCondicion
    {
        get => _codigoCondicion;
        set => SetProperty(ref _codigoCondicion, value);
    }

    public string CantidadCondicionTexto
    {
        get => _cantidadCondicionTexto;
        set => SetProperty(ref _cantidadCondicionTexto, value);
    }

    public string CodigoBeneficio
    {
        get => _codigoBeneficio;
        set => SetProperty(ref _codigoBeneficio, value);
    }

    public string CantidadBeneficioTexto
    {
        get => _cantidadBeneficioTexto;
        set => SetProperty(ref _cantidadBeneficioTexto, value);
    }

    public void LimpiarFormulario()
    {
        PromocionEditandoId = null;
        Nombre = string.Empty;
        Tipo = "PORCENTAJE";
        Alcance = "COMPRA_GENERAL";
        ValorDescuentoTexto = "10";
        NCompraTexto = string.Empty;
        MPagaTexto = string.Empty;
        MontoMinimoTexto = string.Empty;
        CodigoCondicion = string.Empty;
        CantidadCondicionTexto = "1";
        CodigoBeneficio = string.Empty;
        CantidadBeneficioTexto = "1";
    }

    public async Task<Result<PromocionDto>> GuardarAsync(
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

        var res = await _service.GuardarAsync(new GuardarPromocionRequestDto(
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
            beneficios)).ConfigureAwait(false);

        if (res.IsSuccess)
            LimpiarFormulario();

        return res;
    }
}
