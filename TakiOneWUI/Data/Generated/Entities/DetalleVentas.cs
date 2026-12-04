namespace TakiOneWUI.Data.Generated.Entities;

public partial class DetalleVentas
{
    public long DetalleVentaId { get; set; }

    public long VentaId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public string? DescripcionPersonalizada { get; set; }

    public decimal Cantidad { get; set; }

    public decimal CostoUnitarioHistorico { get; set; }

    public decimal PrecioUnitarioCobrado { get; set; }

    public decimal DescuentoRapidoItem { get; set; }

    public decimal DescuentoPromoItem { get; set; }

    public bool EsProductoRegalo { get; set; }

    public decimal? SubtotalNeto { get; set; }

    public virtual Productos CodigoProductoNavigation { get; set; } = null!;

    public virtual Ventas Venta { get; set; } = null!;
}
