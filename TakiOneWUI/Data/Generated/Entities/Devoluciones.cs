namespace TakiOneWUI.Data.Generated.Entities;

public partial class Devoluciones
{
    public long DevolucionId { get; set; }

    public Guid SyncId { get; set; }

    public int SucursalId { get; set; }

    public long? SesionCajaId { get; set; }

    public int UsuarioId { get; set; }

    public string TipoDevolucion { get; set; } = null!;

    public long? VentaId { get; set; }

    public long? PedidoClienteId { get; set; }

    public long? CompraId { get; set; }

    public decimal MontoReembolsado { get; set; }

    public bool AfectaCajaEfectivo { get; set; }

    public string Motivo { get; set; } = null!;

    public DateTime FechaDevolucionUtc { get; set; }

    public virtual Compras? Compra { get; set; }

    public virtual ICollection<DetalleDevoluciones> DetalleDevoluciones { get; set; } = new List<DetalleDevoluciones>();

    public virtual PedidosClientes? PedidoCliente { get; set; }

    public virtual SesionesCaja? SesionCaja { get; set; }

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;

    public virtual Ventas? Venta { get; set; }
}
