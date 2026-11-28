namespace TakiOneWUI.Data.Generated.Entities;

public partial class SesionesCaja
{
    public long SesionCajaId { get; set; }

    public Guid SyncId { get; set; }

    public int CajaId { get; set; }

    public int UsuarioAperturaId { get; set; }

    public int? UsuarioCierreId { get; set; }

    public DateTime FechaAperturaUtc { get; set; }

    public DateTime? FechaCierreUtc { get; set; }

    public decimal FondoInicial { get; set; }

    public decimal? EfectivoEsperadoCierre { get; set; }

    public decimal? EfectivoContadoCierre { get; set; }

    public decimal? DiferenciaCierre { get; set; }

    public string Estado { get; set; } = null!;

    public string? ObservacionesCierre { get; set; }

    public virtual ICollection<AbonosPedidoCliente> AbonosPedidoCliente { get; set; } = new List<AbonosPedidoCliente>();

    public virtual ICollection<AperturasCajon> AperturasCajon { get; set; } = new List<AperturasCajon>();

    public virtual Cajas Caja { get; set; } = null!;

    public virtual ICollection<Compras> Compras { get; set; } = new List<Compras>();

    public virtual ICollection<Devoluciones> Devoluciones { get; set; } = new List<Devoluciones>();

    public virtual ICollection<MovimientosCaja> MovimientosCaja { get; set; } = new List<MovimientosCaja>();

    public virtual Usuarios UsuarioApertura { get; set; } = null!;

    public virtual Usuarios? UsuarioCierre { get; set; }

    public virtual ICollection<Ventas> Ventas { get; set; } = new List<Ventas>();
}
