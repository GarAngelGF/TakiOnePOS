namespace TakiOneWUI.Modules.Auth.DTOs;

public sealed record UsuarioDto(
    int UsuarioId,
    Guid SyncId,
    int NegocioId,
    int? SucursalId,
    string? NombreSucursal,
    string RolCodigo,
    string NombreMostrar,
    string? Correo,
    byte PinLongitud,
    bool EsAdministradorPrincipal,
    string ColorTarjetaHex,
    bool Activo,
    DateTime? UltimoAccesoUtc,
    DateTime FechaCreacionUtc);

public sealed record CrearUsuarioRequestDto(
    int NegocioId,
    int? SucursalId,
    string RolCodigo,
    string NombreMostrar,
    string Pin,
    string? Correo = null,
    string? Password = null,
    string ColorTarjetaHex = "#2563EB",
    string? PinAutorizacionAdmin = null);

public sealed record ActualizarUsuarioRequestDto(
    int UsuarioId,
    int? SucursalId,
    string RolCodigo,
    string NombreMostrar,
    string ColorTarjetaHex,
    string? Correo = null,
    string? NuevoPassword = null,
    string? NuevoPin = null,
    string? PinAutorizacionAdmin = null);
