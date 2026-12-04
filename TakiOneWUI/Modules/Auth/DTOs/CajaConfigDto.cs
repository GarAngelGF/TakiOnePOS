using TakiOneWUI.Shared.Constants;

namespace TakiOneWUI.Modules.Auth.DTOs;

public sealed record CajaConfigDto(
    int CajaId,
    int SucursalId,
    string NombreCaja,
    string? NombreEquipoWindows,
    string? ImpresoraNombre,
    string ImpresoraModo,
    string? ImpresoraPuertoOIp,
    short AnchoPapelMm,
    string ComandoAbrirCajonHex,
    bool ImprimirTicketAutomatico,
    bool Activo,
    string TecladoVirtualModo = EstadosConstants.TecladoVirtual.Completo,
    bool MostrarPadNumericoPos = true,
    bool MostrarCuadriculaRapidaPos = true,
    byte ColumnasCuadriculaPos = 4);

public sealed record SucursalDto(
    int SucursalId,
    int NegocioId,
    string CodigoSucursal,
    string Nombre,
    string? Direccion,
    string? Telefono,
    string? MensajeTicketPie,
    bool Activo);

public sealed record NegocioConfigDto(
    int NegocioId,
    string NombreComercial,
    string Giro,
    string? Rfc,
    decimal MargenGananciaDefault,
    bool ConfiguracionInicialCompleta,
    bool Activo,
    bool PermitirAperturaCajonSinVenta = true,
    string? TicketEncabezadoTexto = null,
    string? TicketPieTexto = null,
    string? LogoImagenRuta = null,
    bool IncluirLogoEnTicket = false,
    string ModoRedondeoPrecio = EstadosConstants.ModoRedondeoPrecio.SinRedondeo);
