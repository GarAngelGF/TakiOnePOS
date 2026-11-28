namespace TakiOneWUI.Data.Generated.Views;

public partial class VwPendienteCorteCaja
{
    public int CajaId { get; set; }

    public int SucursalId { get; set; }

    public string NombreCaja { get; set; } = null!;

    public DateTime FechaInicioPeriodoUtc { get; set; }

    public decimal TotalVentasEfectivo { get; set; }

    public decimal TotalVentasTarjetaMp { get; set; }

    public decimal TotalVentasTransf { get; set; }

    public decimal TotalIngresosExtra { get; set; }

    public decimal TotalGastosOperativos { get; set; }

    public decimal TotalRetirosCaja { get; set; }

    public decimal TotalDevolucionesEf { get; set; }

    public decimal TotalComprasCaja { get; set; }

    public decimal EfectivoEsperado { get; set; }

    public int TotalAperturasCajon { get; set; }

    public int AperturasManualesSinVenta { get; set; }

    public int OperacionesPendientes { get; set; }
}
