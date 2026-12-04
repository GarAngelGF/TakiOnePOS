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
    string UsuarioNombre,
    bool EsAutomatico = false,
    decimal MontoNeto = 0m,
    decimal SaldoPrevio = 0m,
    decimal SaldoPosterior = 0m,
    string? AutorizadoPorNombre = null,
    long? CorteCajaId = null,
    string NombreCaja = "")
{
    public string FechaHoraLocalTexto => FechaHoraUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm");

    public string MontoNetoTexto => MontoNeto >= 0m ? $"+{MontoNeto:C2}" : MontoNeto.ToString("C2");

    public string SaldosTexto => $"Saldo: {SaldoPrevio:C2} → {SaldoPosterior:C2}";

    public string EstadoCorteTexto => CorteCajaId.HasValue ? $"Corte #{CorteCajaId.Value}" : "Pendiente de corte";

    public string AuditoriaTexto => string.IsNullOrWhiteSpace(AutorizadoPorNombre)
        ? $"Registró: {UsuarioNombre} · {NombreCaja} · {EstadoCorteTexto}"
        : $"Registró: {UsuarioNombre} · Autorizó: {AutorizadoPorNombre} · {NombreCaja} · {EstadoCorteTexto}";
}

public sealed record ReporteGastosDto(
    int SucursalId,
    DateTime DesdeUtc,
    DateTime HastaUtc,
    decimal TotalGastosOperativos,
    decimal TotalRetirosSangrias,
    decimal TotalIngresosExtra,
    IReadOnlyList<LineaReporteGastoDto> Movimientos);
