using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Settings;

public sealed class UsersSettingsViewModel : ViewModelBase
{
    private readonly UsuarioService _usuarioService;
    private readonly ISessionContext _session;

    private string _rol = "VENDEDOR";
    private string _nombre = string.Empty;
    private string _pin = string.Empty;
    private string _correo = string.Empty;
    private string _password = string.Empty;
    private string _colorHex = "#0F2744";

    public UsersSettingsViewModel(UsuarioService usuarioService, ISessionContext session)
    {
        _usuarioService = usuarioService;
        _session = session;
    }

    public string Rol
    {
        get => _rol;
        set => SetProperty(ref _rol, value);
    }

    public string Nombre
    {
        get => _nombre;
        set => SetProperty(ref _nombre, value);
    }

    public string Pin
    {
        get => _pin;
        set => SetProperty(ref _pin, value);
    }

    public string Correo
    {
        get => _correo;
        set => SetProperty(ref _correo, value);
    }

    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public string ColorHex
    {
        get => _colorHex;
        set => SetProperty(ref _colorHex, value);
    }

    public void LimpiarFormulario()
    {
        Rol = "VENDEDOR";
        Nombre = string.Empty;
        Pin = string.Empty;
        Correo = string.Empty;
        Password = string.Empty;
        ColorHex = "#0F2744";
    }

    public Task<Result<IReadOnlyList<UsuarioDto>>> ListarAsync() =>
        _usuarioService.ListarUsuariosAsync(_session.NegocioId ?? 0, incluirInactivos: true);

    public async Task<Result<UsuarioDto>> CrearAsync(string rol, string nombre, string pin, string? correo, string? password, string colorHex)
    {
        var res = await _usuarioService.CrearUsuarioAsync(new CrearUsuarioRequestDto(
            _session.NegocioId ?? 0,
            _session.SucursalId,
            rol,
            nombre,
            pin,
            string.IsNullOrWhiteSpace(correo) ? null : correo,
            string.IsNullOrWhiteSpace(password) ? null : password,
            string.IsNullOrWhiteSpace(colorHex) ? "#0F2744" : colorHex)).ConfigureAwait(false);

        if (res.IsSuccess)
            LimpiarFormulario();

        return res;
    }

    public Task<Result> CambiarEstadoAsync(int usuarioId, bool activo) =>
        _usuarioService.CambiarEstadoUsuarioAsync(usuarioId, activo);
}
