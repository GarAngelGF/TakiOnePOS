namespace TakiOneWUI.Data.Generated.Entities;

public partial class DetallePedidosClientes
{
    public long DetallePedidoId { get; set; }

    public long PedidoClienteId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public decimal Cantidad { get; set; }

    public decimal CostoUnitarioHistorico { get; set; }

    public decimal PrecioUnitarioCobrado { get; set; }

    public decimal DescuentoRapidoItem { get; set; }

    public decimal DescuentoPromoItem { get; set; }

    public decimal? SubtotalNeto { get; set; }

    public virtual Productos CodigoProductoNavigation { get; set; } = null!;

    public virtual PedidosClientes PedidoCliente { get; set; } = null!;
}
