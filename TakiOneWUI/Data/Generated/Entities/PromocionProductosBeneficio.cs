namespace TakiOneWUI.Data.Generated.Entities;

public partial class PromocionProductosBeneficio
{
    public int PromocionId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public decimal CantidadBeneficio { get; set; }

    public bool EsRegalo { get; set; }

    public virtual Productos CodigoProductoNavigation { get; set; } = null!;

    public virtual Promociones Promocion { get; set; } = null!;
}
