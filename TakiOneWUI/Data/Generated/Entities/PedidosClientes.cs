namespace TakiOneWUI.Data.Generated.Entities;

public partial class PedidosClientes
{
    public long PedidoClienteId { get; set; }

    public Guid SyncId { get; set; }

    public int SucursalId { get; set; }

    public int ClienteId { get; set; }

    public int UsuarioRegistroId { get; set; }

    public int? UsuarioEntregaId { get; set; }

    public string FolioPedido { get; set; } = null!;

    public decimal SubtotalBruto { get; set; }

    public decimal DescuentoRapidoGlobal { get; set; }

    public decimal DescuentoPromociones { get; set; }

    public decimal? TotalPedido { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateOnly? FechaEstimadaEntrega { get; set; }

    public DateTime? FechaEntregaRealUtc { get; set; }

    public bool DescontarInventario { get; set; } = true;

    public string Estado { get; set; } = null!;

    public string? Observaciones { get; set; }

    public virtual ICollection<AbonosPedidoCliente> AbonosPedidoCliente { get; set; } = new List<AbonosPedidoCliente>();

    public virtual Clientes Cliente { get; set; } = null!;

    public virtual ICollection<DetallePedidosClientes> DetallePedidosClientes { get; set; } = new List<DetallePedidosClientes>();

    public virtual ICollection<Devoluciones> Devoluciones { get; set; } = new List<Devoluciones>();

    public virtual ICollection<HistorialAplicaciones> HistorialAplicaciones { get; set; } = new List<HistorialAplicaciones>();

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual Usuarios? UsuarioEntrega { get; set; }

    public virtual Usuarios UsuarioRegistro { get; set; } = null!;
}
