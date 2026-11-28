using TakiOneWUI.Modules.Sales.CashFlow;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.CashFlow;

public sealed class CashFlowViewModel : ViewModelBase
{
    private readonly FlujoEfectivoService _flujoService;
    private readonly CategoriasMovimientoService _categoriasService;
    private readonly ISessionContext _session;

    public CashFlowViewModel(
        FlujoEfectivoService flujoService,
        CategoriasMovimientoService categoriasService,
        ISessionContext session)
    {
        _flujoService = flujoService;
        _categoriasService = categoriasService;
        _session = session;
    }

    public ISessionContext Session => _session;

    public Task<Result<IReadOnlyList<CategoriaMovimientoDto>>> ListarCategoriasAsync(string? naturaleza = null) =>
        _categoriasService.ListarAsync(_session.NegocioId ?? 0, naturaleza, incluirInactivas: false);

    public Task<Result<IReadOnlyList<MovimientoCajaDto>>> ListarMovimientosPendientesAsync() =>
        _session.CajaId.HasValue
            ? _flujoService.ListarPendientesPorCajaAsync(_session.CajaId.Value)
            : Task.FromResult(Result.Ok<IReadOnlyList<MovimientoCajaDto>>(Array.Empty<MovimientoCajaDto>()));

    public Task<Result<MovimientoCajaDto>> RegistrarAsync(
        CategoriaMovimientoDto categoria,
        decimal monto,
        string? concepto,
        string? pinAdmin)
    {
        if (!_session.CajaId.HasValue || _session.CajaId.Value <= 0)
            return Task.FromResult(Result.Fail<MovimientoCajaDto>(ErrorCodes.ValidationError, "No hay una estación de caja activa."));

        return _flujoService.RegistrarMovimientoManualAsync(new RegistrarMovimientoCajaManualRequestDto(
            _session.CajaId.Value,
            _session.UsuarioId ?? 0,
            categoria.NaturalezaCodigo,
            categoria.CategoriaMovimientoId,
            monto,
            concepto,
            PinAutorizacionAdmin: pinAdmin));
    }
}
