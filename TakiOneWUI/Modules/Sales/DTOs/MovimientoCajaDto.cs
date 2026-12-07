namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record MovimientoCajaDto(
    long MovimientoCajaId,
    int CajaId,
    long? CorteCajaId,
    int UsuarioId,
    string UsuarioNombre,
    int? AutorizadoPorUsuarioId,
    string NaturalezaCodigo,
    string NaturalezaNombre,
    bool AfectaUtilidadOperativa,
    int? CategoriaMovimientoId,
    string? CategoriaNombre,
    string Concepto,
    decimal SaldoPrevio,
    decimal MontoNeto,
    decimal SaldoPosterior,
    string? ReferenciaTipo,
    long? ReferenciaId,
    DateTime FechaHoraUtc,
    bool CajonAbierto = false,
    string? AvisoCajon = null);

public sealed record RegistrarMovimientoCajaManualRequestDto(
    int CajaId,
    int UsuarioId,
    string NaturalezaCodigo,
    int CategoriaMovimientoId,
    decimal MontoAbsoluto,
    string? Concepto = null,
    string? PinAutorizacionAdmin = null,
    bool AbrirCajon = true,
    string MetodoPagoCodigo = "EFECTIVO");

public sealed record ResumenEfectivoCajaDto(
    int CajaId,
    string NombreCaja,
    decimal EfectivoActualEnCaja,
    decimal TotalEntradasEfectivoPeriodo,
    decimal TotalRetirosSalidasEfectivoPeriodo,
    int CantidadOperacionesPeriodo);
