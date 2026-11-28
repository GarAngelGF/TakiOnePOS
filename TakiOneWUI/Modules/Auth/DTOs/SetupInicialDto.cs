using TakiOneWUI.Shared.Constants;

namespace TakiOneWUI.Modules.Auth.DTOs;

public sealed record SetupEstadoDto(
    bool RequiereConfiguracionInicial,
    int? NegocioId,
    string? NombreComercial,
    int? SucursalDefaultId,
    string? NombreSucursalDefault,
    int? CajaDefaultId,
    string? NombreCajaDefault,
    int TotalUsuariosActivos);

public sealed record UsuarioInicialExtraDto(
    string NombreMostrar,
    string RolCodigo,
    string Pin,
    string? Correo = null,
    string? Password = null,
    string ColorTarjetaHex = "#10B981");

public sealed record SetupInicialDto(
    string NombreComercial,
    string Giro,
    string AdminNombreMostrar,
    string AdminCorreo,
    string AdminPassword,
    string AdminPin,
    string? Rfc = null,
    decimal MargenGananciaDefault = 30.00m,
    string CodigoSucursal = "MATRIZ",
    string NombreSucursal = "Sucursal Principal",
    string? DireccionSucursal = null,
    string? TelefonoSucursal = null,
    string? MensajeTicketPie = "Gracias por su compra",
    string NombreCaja = "Caja Principal",
    short AnchoPapelMm = 80,
    string ImpresoraModo = "SPOOLER",
    string? ImpresoraNombre = null,
    string AdminColorTarjetaHex = "#2563EB",
    UsuarioInicialExtraDto? UsuarioExtra = null);

public sealed record SetupInicialResultadoDto(
    int NegocioId,
    int SucursalId,
    int CajaId,
    int AdminPrincipalUsuarioId,
    int? UsuarioExtraId,
    string RolAdmin = RolesConstants.Admin);
