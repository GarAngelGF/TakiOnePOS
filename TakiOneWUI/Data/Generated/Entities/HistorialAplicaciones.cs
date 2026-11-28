namespace TakiOneWUI.Data.Generated.Entities;

public partial class HistorialAplicaciones
{
    public long HistorialPromoId { get; set; }

    public int PromocionId { get; set; }

    public long? VentaId { get; set; }

    public long? PedidoClienteId { get; set; }

    public string NombrePromocionSnapshot { get; set; } = null!;

    public string TipoPromocionSnapshot { get; set; } = null!;

    public decimal MontoDescontado { get; set; }

    public DateTime FechaAplicacionUtc { get; set; }

    public virtual PedidosClientes? PedidoCliente { get; set; }

    public virtual Promociones Promocion { get; set; } = null!;

    public virtual Ventas? Venta { get; set; }
}
