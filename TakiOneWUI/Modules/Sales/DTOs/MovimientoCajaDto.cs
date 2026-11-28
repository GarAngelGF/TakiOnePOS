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
    int? GastoRecurrenteId,
    string Concepto,
    decimal SaldoPrevio,
    decimal MontoNeto,
    decimal SaldoPosterior,
    string? ReferenciaTipo,
    long? ReferenciaId,
    DateTime FechaHoraUtc);

public sealed record RegistrarMovimientoCajaManualRequestDto(
    int CajaId,
    int UsuarioId,
    string NaturalezaCodigo,
    int CategoriaMovimientoId,
    decimal MontoAbsoluto,
    string? Concepto = null,
    int? GastoRecurrenteId = null,
    string? PinAutorizacionAdmin = null,
    bool AbrirCajon = true);
