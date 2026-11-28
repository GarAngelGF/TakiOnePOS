using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Auth;

public sealed class AdminLoginViewModel : ViewModelBase
{
    private readonly AuthService _authService;

    public AdminLoginViewModel(AuthService authService)
    {
        _authService = authService;
    }

    public Task<Result<LoginResponseDto>> LoginCorreoAsync(string correo, string password) =>
        _authService.IniciarSesionConCorreoAsync(new LoginRequestDto(correo, password));
}
