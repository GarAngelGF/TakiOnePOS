namespace TakiOneWUI.Modules.Inventory.DTOs;

public sealed record DepartamentoDto(
    int DepartamentoId,
    int NegocioId,
    string Nombre,
    string? Descripcion,
    bool Activo,
    string? ImagenRuta = null,
    string ColorTarjetaHex = "#EFF6FF",
    int OrdenVisual = 0,
    int? DepartamentoPadreId = null,
    string? DepartamentoPadreNombre = null,
    int TotalSubdepartamentos = 0)
{
    public bool EsSubdepartamento => DepartamentoPadreId.HasValue;

    public string NombreJerarquico => string.IsNullOrWhiteSpace(DepartamentoPadreNombre)
        ? Nombre
        : $"{DepartamentoPadreNombre} › {Nombre}";
}

public sealed record GuardarDepartamentoRequestDto(
    int? DepartamentoId,
    int NegocioId,
    string Nombre,
    string? Descripcion = null,
    bool Activo = true,
    string? ImagenRuta = null,
    string ColorTarjetaHex = "#EFF6FF",
    int OrdenVisual = 0,
    int? DepartamentoPadreId = null);
