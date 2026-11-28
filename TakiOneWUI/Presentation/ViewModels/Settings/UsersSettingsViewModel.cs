using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Settings;

public sealed class UsersSettingsViewModel : ViewModelBase
{
    private readonly UsuarioService _usuarioService;
    private readonly ISessionContext _session;

    public UsersSettingsViewModel(UsuarioService usuarioService, ISessionContext session)
    {
        _usuarioService = usuarioService;
        _session = session;
    }

    public Task<Result<IReadOnlyList<UsuarioDto>>> ListarAsync() =>
        _usuarioService.ListarUsuariosAsync(_session.NegocioId ?? 0, incluirInactivos: true);

    public Task<Result<UsuarioDto>> CrearAsync(string rol, string nombre, string pin, string? correo, string? password, string colorHex) =>
        _usuarioService.CrearUsuarioAsync(new CrearUsuarioRequestDto(
            _session.NegocioId ?? 0,
            _session.SucursalId,
            rol,
            nombre,
            pin,
            string.IsNullOrWhiteSpace(correo) ? null : correo,
            string.IsNullOrWhiteSpace(password) ? null : password,
            string.IsNullOrWhiteSpace(colorHex) ? "#2563EB" : colorHex));

    public Task<Result> CambiarEstadoAsync(int usuarioId, bool activo) =>
        _usuarioService.CambiarEstadoUsuarioAsync(usuarioId, activo);
}
