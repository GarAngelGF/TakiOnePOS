using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Auth;

public sealed class UserSelectorViewModel : ViewModelBase
{
    private readonly AuthService _authService;

    public UserSelectorViewModel(AuthService authService)
    {
        _authService = authService;
    }

    public Task<Result<IReadOnlyList<UsuarioTarjetaDto>>> CargarTarjetasAsync() =>
        _authService.ObtenerTarjetasUsuariosAsync();
}
