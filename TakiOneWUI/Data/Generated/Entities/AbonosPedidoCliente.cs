namespace TakiOneWUI.Data.Generated.Entities;

public partial class AbonosPedidoCliente
{
    public long AbonoPedidoId { get; set; }

    public long PedidoClienteId { get; set; }

    public int CajaId { get; set; }

    public long? CorteCajaId { get; set; }

    public int UsuarioId { get; set; }

    public string MetodoPagoCodigo { get; set; } = null!;

    public string TipoAbono { get; set; } = null!;

    public decimal MontoAbonado { get; set; }

    public decimal? MontoRecibido { get; set; }

    public decimal CambioEntregado { get; set; }

    public string? ReferenciaExterna { get; set; }

    public DateTime FechaAbonoUtc { get; set; }

    public virtual Cajas Caja { get; set; } = null!;

    public virtual CortesCaja? CorteCaja { get; set; }

    public virtual ICollection<IntencionesPago> IntencionesPago { get; set; } = new List<IntencionesPago>();

    public virtual MetodosPago MetodoPagoCodigoNavigation { get; set; } = null!;

    public virtual PedidosClientes PedidoCliente { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
