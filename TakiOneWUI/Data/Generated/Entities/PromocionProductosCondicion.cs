namespace TakiOneWUI.Data.Generated.Entities;

public partial class PromocionProductosCondicion
{
    public int PromocionId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public decimal CantidadRequerida { get; set; }

    public virtual Productos CodigoProductoNavigation { get; set; } = null!;

    public virtual Promociones Promocion { get; set; } = null!;
}
