namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record GastoRecurrenteDto(
    int GastoRecurrenteId,
    int SucursalId,
    int CategoriaMovimientoId,
    string CategoriaNombre,
    string ConceptoBase,
    decimal MontoEstimado,
    bool EsMontoVariable,
    string Frecuencia,
    byte? DiaVencimiento,
    DateOnly FechaInicio,
    DateOnly ProximaFechaPago,
    DateOnly? FechaFin,
    byte DiasAnticipacionAlerta,
    bool Activo);

public sealed record GuardarGastoRecurrenteRequestDto(
    int? GastoRecurrenteId,
    int SucursalId,
    int CategoriaMovimientoId,
    int UsuarioId,
    string ConceptoBase,
    decimal MontoEstimado,
    bool EsMontoVariable,
    string Frecuencia,
    byte? DiaVencimiento,
    DateOnly FechaInicio,
    DateOnly ProximaFechaPago,
    DateOnly? FechaFin,
    byte DiasAnticipacionAlerta = 3,
    bool Activo = true);

public sealed record GastoRecurrenteAlertaDto(
    int GastoRecurrenteId,
    int SucursalId,
    string CategoriaNombre,
    string ConceptoBase,
    decimal MontoEstimado,
    bool EsMontoVariable,
    string Frecuencia,
    DateOnly ProximaFechaPago,
    DateTime? UltimaFechaPagoUtc,
    int DiasRestantes,
    string EstadoAlerta);
