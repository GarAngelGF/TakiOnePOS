namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record CategoriaMovimientoDto(
    int CategoriaMovimientoId,
    int NegocioId,
    string NaturalezaCodigo,
    string NaturalezaNombre,
    short Signo,
    bool AfectaUtilidadOperativa,
    string Nombre,
    string? Descripcion,
    bool RequiereAutorizacionAdmin,
    bool RequiereConcepto,
    bool Activo);

public sealed record GuardarCategoriaMovimientoRequestDto(
    int? CategoriaMovimientoId,
    int NegocioId,
    string NaturalezaCodigo,
    string Nombre,
    string? Descripcion = null,
    bool RequiereAutorizacionAdmin = false,
    bool RequiereConcepto = false,
    bool Activo = true,
    string? PinAutorizacionAdmin = null);
