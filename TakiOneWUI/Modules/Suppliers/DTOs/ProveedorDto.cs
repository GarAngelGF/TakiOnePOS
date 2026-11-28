namespace TakiOneWUI.Modules.Suppliers.DTOs;

public sealed record ProveedorDto(
    int ProveedorId,
    int NegocioId,
    string NombreComercial,
    string? NombreContacto,
    string Telefono,
    string? Correo,
    string? Rfc,
    string? Notas,
    bool Activo,
    DateTime FechaCreacionUtc);

public sealed record GuardarProveedorRequestDto(
    int? ProveedorId,
    int NegocioId,
    string NombreComercial,
    string? NombreContacto,
    string Telefono,
    string? Correo = null,
    string? Rfc = null,
    string? Notas = null,
    bool Activo = true);
