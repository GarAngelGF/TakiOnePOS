namespace TakiOneWUI.Modules.Auth.DTOs;

/// <summary>
/// Inicio de sesión directo por correo y contraseña (Administrador principal / cuenta unificada app móvil).
/// </summary>
public sealed record LoginRequestDto(
    string Correo,
    string Password,
    int? CajaId = null);

/// <summary>
/// Paso 2 del acceso táctil diario al POS (tarjeta seleccionada + PIN numérico de 4 a 8 dígitos).
/// </summary>
public sealed record PinLoginRequestDto(
    int UsuarioId,
    string Pin,
    int? CajaId = null);

/// <summary>
/// Tarjeta táctil para el Paso 1 del acceso diario al POS.
/// </summary>
public sealed record UsuarioTarjetaDto(
    int UsuarioId,
    string NombreMostrar,
    string RolCodigo,
    string ColorTarjetaHex,
    byte PinLongitud,
    bool EsAdministradorPrincipal,
    int? SucursalId);

public sealed record LoginResponseDto(
    UsuarioDto Usuario,
    int NegocioId,
    string NombreNegocio,
    int SucursalId,
    string NombreSucursal,
    int CajaId,
    string NombreCaja,
    string TecladoVirtualModo);

public sealed record CambiarPinRequestDto(
    int UsuarioId,
    string PinActual,
    string NuevoPin);

public sealed record CambiarPasswordRequestDto(
    int UsuarioId,
    string PasswordActual,
    string NuevoPassword);
