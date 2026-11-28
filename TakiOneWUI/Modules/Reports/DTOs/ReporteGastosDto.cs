namespace TakiOneWUI.Modules.Reports.DTOs;

public sealed record LineaReporteGastoDto(
    long MovimientoCajaId,
    DateTime FechaHoraUtc,
    string NaturalezaCodigo,
    string NaturalezaNombre,
    bool AfectaUtilidadOperativa,
    string CategoriaNombre,
    bool CategoriaActiva,
    string Concepto,
    decimal MontoAbsoluto,
    string UsuarioNombre);

public sealed record ReporteGastosDto(
    int SucursalId,
    DateTime DesdeUtc,
    DateTime HastaUtc,
    decimal TotalGastosOperativos,
    decimal TotalRetirosSangrias,
    decimal TotalIngresosExtra,
    IReadOnlyList<LineaReporteGastoDto> Movimientos);
