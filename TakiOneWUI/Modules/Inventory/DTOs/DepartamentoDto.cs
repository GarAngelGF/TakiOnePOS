namespace TakiOneWUI.Modules.Inventory.DTOs;

public sealed record DepartamentoDto(
    int DepartamentoId,
    int NegocioId,
    string Nombre,
    string? Descripcion,
    bool Activo);

public sealed record GuardarDepartamentoRequestDto(
    int? DepartamentoId,
    int NegocioId,
    string Nombre,
    string? Descripcion = null,
    bool Activo = true);
