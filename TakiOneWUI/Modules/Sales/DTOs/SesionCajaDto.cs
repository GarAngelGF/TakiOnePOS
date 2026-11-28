namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record SesionCajaDto(
    long SesionCajaId,
    int CajaId,
    int SucursalId,
    string NombreCaja,
    int UsuarioAperturaId,
    int? UsuarioCierreId,
    DateTime FechaAperturaUtc,
    DateTime? FechaCierreUtc,
    decimal FondoInicial,
    decimal SaldoActualCalculado,
    decimal? EfectivoEsperadoCierre,
    decimal? EfectivoContadoCierre,
    decimal? DiferenciaCierre,
    string Estado,
    string? ObservacionesCierre,
    int TotalAperturasCajon,
    int AperturasManualesSinVenta);

public sealed record AbrirSesionCajaRequestDto(
    int CajaId,
    int UsuarioAperturaId,
    decimal FondoInicial);

public sealed record CerrarSesionCajaRequestDto(
    long SesionCajaId,
    int UsuarioCierreId,
    decimal EfectivoContadoCierre,
    string? ObservacionesCierre = null);

public sealed record RegistrarAperturaCajonRequestDto(
    long SesionCajaId,
    int UsuarioId,
    string MotivoApertura,
    string? ReferenciaTipo = null,
    long? ReferenciaId = null,
    string? Observacion = null,
    bool EnviarPulsoFisico = true);
