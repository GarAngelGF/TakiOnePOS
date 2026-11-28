namespace TakiOneWUI.Data.Generated.Entities;

public partial class Sucursales
{
    public int SucursalId { get; set; }

    public Guid SyncId { get; set; }

    public int NegocioId { get; set; }

    public string CodigoSucursal { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public string? Direccion { get; set; }

    public string? Telefono { get; set; }

    public string? MensajeTicketPie { get; set; }

    public bool Activo { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaActualizacionUtc { get; set; }

    public virtual ICollection<AccesosRapidosPos> AccesosRapidosPos { get; set; } = new List<AccesosRapidosPos>();

    public virtual ICollection<AuditoriaEventos> AuditoriaEventos { get; set; } = new List<AuditoriaEventos>();

    public virtual ICollection<Cajas> Cajas { get; set; } = new List<Cajas>();

    public virtual ICollection<Compras> Compras { get; set; } = new List<Compras>();

    public virtual ICollection<Devoluciones> Devoluciones { get; set; } = new List<Devoluciones>();

    public virtual ICollection<GastosRecurrentes> GastosRecurrentes { get; set; } = new List<GastosRecurrentes>();

    public virtual ICollection<InventarioSucursal> InventarioSucursal { get; set; } = new List<InventarioSucursal>();

    public virtual ICollection<KardexInventario> KardexInventario { get; set; } = new List<KardexInventario>();

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<OAuthSesiones> OAuthSesiones { get; set; } = new List<OAuthSesiones>();

    public virtual ICollection<OrdenesCompra> OrdenesCompra { get; set; } = new List<OrdenesCompra>();

    public virtual ICollection<PedidosClientes> PedidosClientes { get; set; } = new List<PedidosClientes>();

    public virtual ICollection<SucursalesMp> SucursalesMp { get; set; } = new List<SucursalesMp>();

    public virtual ICollection<TerminalesPoint> TerminalesPoint { get; set; } = new List<TerminalesPoint>();

    public virtual ICollection<Usuarios> Usuarios { get; set; } = new List<Usuarios>();

    public virtual ICollection<Ventas> Ventas { get; set; } = new List<Ventas>();
}
