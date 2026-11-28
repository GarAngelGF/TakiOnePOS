namespace TakiOneWUI.Data.Generated.Entities;

public partial class DetalleDevoluciones
{
    public long DetalleDevolucionId { get; set; }

    public long DevolucionId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public decimal Cantidad { get; set; }

    public decimal MontoUnitario { get; set; }

    public bool ReingresaInventario { get; set; }

    public decimal? Subtotal { get; set; }

    public virtual Productos CodigoProductoNavigation { get; set; } = null!;

    public virtual Devoluciones Devolucion { get; set; } = null!;
}
