namespace TakiOneWUI.Data.Generated.Views;

public partial class VwCortesCajaResumen
{
    public long CorteCajaId { get; set; }

    public int CajaId { get; set; }

    public int SucursalId { get; set; }

    public string NombreCaja { get; set; } = null!;

    public int UsuarioCierreId { get; set; }

    public string UsuarioCierreNombre { get; set; } = null!;

    public DateTime FechaInicioPeriodoUtc { get; set; }

    public DateTime FechaCierreUtc { get; set; }

    public decimal TotalVentasEfectivo { get; set; }

    public decimal TotalVentasTarjetaMp { get; set; }

    public decimal TotalVentasTransf { get; set; }

    public decimal TotalIngresosExtra { get; set; }

    public decimal TotalGastosOperativos { get; set; }

    public decimal TotalRetirosCaja { get; set; }

    public decimal TotalDevolucionesEf { get; set; }

    public decimal EfectivoEsperado { get; set; }

    public decimal EfectivoContado { get; set; }

    public decimal? DiferenciaCierre { get; set; }

    public string? ObservacionesCierre { get; set; }

    public bool EsCorteAutomatico { get; set; }

    public bool ConteoPendiente { get; set; }

    public int? UsuarioConteoId { get; set; }

    public string? UsuarioConteoNombre { get; set; }

    public DateTime? FechaConteoRealUtc { get; set; }

    public int TotalAperturasCajon { get; set; }

    public int AperturasManualesSinVenta { get; set; }
}
