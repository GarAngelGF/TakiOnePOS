namespace TakiOneWUI.Data.Generated.Entities;

public partial class PagosVenta
{
    public long PagoVentaId { get; set; }

    public long VentaId { get; set; }

    public string MetodoPagoCodigo { get; set; } = null!;

    public decimal MontoAplicado { get; set; }

    public decimal? MontoRecibido { get; set; }

    public decimal CambioEntregado { get; set; }

    public string? ReferenciaExterna { get; set; }

    public DateTime FechaPagoUtc { get; set; }

    public virtual ICollection<IntencionesPago> IntencionesPago { get; set; } = new List<IntencionesPago>();

    public virtual MetodosPago MetodoPagoCodigoNavigation { get; set; } = null!;

    public virtual Ventas Venta { get; set; } = null!;
}
