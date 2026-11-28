using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Auth;

public sealed class PinLoginViewModel : ViewModelBase
{
    private readonly AuthService _authService;

    public PinLoginViewModel(AuthService authService)
    {
        _authService = authService;
    }

    public Task<Result<LoginResponseDto>> LoginConPinAsync(int usuarioId, string pin) =>
        _authService.IniciarSesionConPinAsync(new PinLoginRequestDto(usuarioId, pin));
}
