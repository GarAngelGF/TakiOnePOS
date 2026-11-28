namespace TakiOneWUI.Data.Generated.Entities;

public partial class DetalleOrdenesCompra
{
    public long OrdenCompraId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public decimal CantidadSolicitada { get; set; }

    public decimal CostoUnitarioEstimado { get; set; }

    public decimal? SubtotalEstimado { get; set; }

    public virtual Productos CodigoProductoNavigation { get; set; } = null!;

    public virtual OrdenesCompra OrdenCompra { get; set; } = null!;
}
