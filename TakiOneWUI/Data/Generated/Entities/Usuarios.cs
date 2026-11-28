namespace TakiOneWUI.Data.Generated.Entities;

public partial class Usuarios
{
    public int UsuarioId { get; set; }

    public Guid SyncId { get; set; }

    public int NegocioId { get; set; }

    public int? SucursalId { get; set; }

    public string RolCodigo { get; set; } = null!;

    public string NombreMostrar { get; set; } = null!;

    public string? Correo { get; set; }

    public string? PasswordHash { get; set; }

    public string PinHash { get; set; } = null!;

    public byte PinLongitud { get; set; }

    public bool EsAdministradorPrincipal { get; set; }

    public string ColorTarjetaHex { get; set; } = null!;

    public bool Activo { get; set; }

    public DateTime? UltimoAccesoUtc { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaActualizacionUtc { get; set; }

    public virtual ICollection<AbonosPedidoCliente> AbonosPedidoCliente { get; set; } = new List<AbonosPedidoCliente>();

    public virtual ICollection<AperturasCajon> AperturasCajon { get; set; } = new List<AperturasCajon>();

    public virtual ICollection<AuditoriaEventos> AuditoriaEventos { get; set; } = new List<AuditoriaEventos>();

    public virtual ICollection<Compras> Compras { get; set; } = new List<Compras>();

    public virtual ICollection<CuentasVinculadas> CuentasVinculadas { get; set; } = new List<CuentasVinculadas>();

    public virtual ICollection<Devoluciones> Devoluciones { get; set; } = new List<Devoluciones>();

    public virtual ICollection<GastosRecurrentes> GastosRecurrentes { get; set; } = new List<GastosRecurrentes>();

    public virtual ICollection<HistorialReactivaciones> HistorialReactivaciones { get; set; } = new List<HistorialReactivaciones>();

    public virtual ICollection<IntencionesPago> IntencionesPago { get; set; } = new List<IntencionesPago>();

    public virtual ICollection<KardexInventario> KardexInventario { get; set; } = new List<KardexInventario>();

    public virtual ICollection<MovimientosCaja> MovimientosCajaAutorizadoPorUsuario { get; set; } = new List<MovimientosCaja>();

    public virtual ICollection<MovimientosCaja> MovimientosCajaUsuario { get; set; } = new List<MovimientosCaja>();

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<OAuthSesiones> OAuthSesiones { get; set; } = new List<OAuthSesiones>();

    public virtual ICollection<OrdenesCompra> OrdenesCompra { get; set; } = new List<OrdenesCompra>();

    public virtual ICollection<PedidosClientes> PedidosClientesUsuarioEntrega { get; set; } = new List<PedidosClientes>();

    public virtual ICollection<PedidosClientes> PedidosClientesUsuarioRegistro { get; set; } = new List<PedidosClientes>();

    public virtual ICollection<Promociones> Promociones { get; set; } = new List<Promociones>();

    public virtual Roles RolCodigoNavigation { get; set; } = null!;

    public virtual ICollection<SesionesCaja> SesionesCajaUsuarioApertura { get; set; } = new List<SesionesCaja>();

    public virtual ICollection<SesionesCaja> SesionesCajaUsuarioCierre { get; set; } = new List<SesionesCaja>();

    public virtual Sucursales? Sucursal { get; set; }

    public virtual ICollection<Ventas> Ventas { get; set; } = new List<Ventas>();
}
