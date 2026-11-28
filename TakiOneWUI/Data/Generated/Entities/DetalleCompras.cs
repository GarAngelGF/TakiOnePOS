namespace TakiOneWUI.Data.Generated.Entities;

public partial class DetalleCompras
{
    public long DetalleCompraId { get; set; }

    public long CompraId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public decimal Cantidad { get; set; }

    public decimal CostoUnitario { get; set; }

    public decimal? Subtotal { get; set; }

    public virtual Productos CodigoProductoNavigation { get; set; } = null!;

    public virtual Compras Compra { get; set; } = null!;
}
