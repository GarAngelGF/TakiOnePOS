namespace TakiOneWUI.Data.Generated.Entities;

public partial class Negocios
{
    public int NegocioId { get; set; }

    public Guid SyncId { get; set; }

    public string NombreComercial { get; set; } = null!;

    public string Giro { get; set; } = null!;

    public string? Rfc { get; set; }

    public decimal MargenGananciaDefault { get; set; }

    public string ModoRedondeoPrecio { get; set; } = "SinRedondeo";

    public bool PermitirAperturaCajonSinVenta { get; set; } = true;

    public string? TicketEncabezadoTexto { get; set; }

    public string? TicketPieTexto { get; set; }

    public string? LogoImagenRuta { get; set; }

    public bool IncluirLogoEnTicket { get; set; }

    public bool ConfiguracionInicialCompleta { get; set; }

    public bool Activo { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaActualizacionUtc { get; set; }

    public virtual ICollection<AuditoriaEventos> AuditoriaEventos { get; set; } = new List<AuditoriaEventos>();

    public virtual ICollection<CategoriasMovimientoCaja> CategoriasMovimientoCaja { get; set; } = new List<CategoriasMovimientoCaja>();

    public virtual ICollection<Clientes> Clientes { get; set; } = new List<Clientes>();

    public virtual ICollection<CuentasVinculadas> CuentasVinculadas { get; set; } = new List<CuentasVinculadas>();

    public virtual ICollection<Departamentos> Departamentos { get; set; } = new List<Departamentos>();

    public virtual ICollection<Licencias> Licencias { get; set; } = new List<Licencias>();

    public virtual ICollection<OAuthSesiones> OAuthSesiones { get; set; } = new List<OAuthSesiones>();

    public virtual ICollection<Productos> Productos { get; set; } = new List<Productos>();

    public virtual ICollection<Promociones> Promociones { get; set; } = new List<Promociones>();

    public virtual ICollection<Proveedores> Proveedores { get; set; } = new List<Proveedores>();

    public virtual ICollection<Sucursales> Sucursales { get; set; } = new List<Sucursales>();

    public virtual ICollection<Usuarios> Usuarios { get; set; } = new List<Usuarios>();
}
