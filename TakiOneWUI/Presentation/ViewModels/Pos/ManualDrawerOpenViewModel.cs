using TakiOneWUI.Modules.Sales.CashClosings;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Pos;

public sealed class ManualDrawerOpenViewModel : ViewModelBase
{
    private readonly AperturaCajonService _aperturaService;
    private readonly ISessionContext _session;

    public ManualDrawerOpenViewModel(
        AperturaCajonService aperturaService,
        ISessionContext session)
    {
        _aperturaService = aperturaService;
        _session = session;
    }

    public ISessionContext Session => _session;

    public bool PermitirAperturaManual => _session.PermitirAperturaCajonSinVenta;

    public Task<Result<long>> AbrirCajonManualAsync(string? motivo)
    {
        if (!_session.PermitirAperturaCajonSinVenta)
        {
            return Task.FromResult(Result.Fail<long>(
                ErrorCodes.Forbidden,
                "La apertura manual de cajón sin venta fue deshabilitada por el Administrador Principal."));
        }

        if (!_session.CajaId.HasValue || !_session.UsuarioId.HasValue)
            return Task.FromResult(Result.Fail<long>(ErrorCodes.ValidationError, "No hay una estación de caja o usuario activo."));

        var req = new RegistrarAperturaCajonRequestDto(
            _session.CajaId.Value,
            _session.UsuarioId.Value,
            "MANUAL_SIN_VENTA",
            Observacion: motivo,
            EnviarPulsoFisico: true);

        return _aperturaService.RegistrarYAbrirCajonAsync(req);
    }
}
