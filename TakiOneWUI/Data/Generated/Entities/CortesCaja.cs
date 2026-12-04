namespace TakiOneWUI.Data.Generated.Entities;

public partial class CortesCaja
{
    public long CorteCajaId { get; set; }

    public Guid SyncId { get; set; }

    public int CajaId { get; set; }

    public int UsuarioCierreId { get; set; }

    public DateTime FechaInicioPeriodoUtc { get; set; }

    public DateTime FechaCierreUtc { get; set; }

    public decimal TotalVentasEfectivo { get; set; }

    public decimal TotalVentasTarjetaMp { get; set; }

    public decimal TotalVentasTransf { get; set; }

    public decimal TotalIngresosExtra { get; set; }

    public decimal TotalGastosOperativos { get; set; }

    public decimal TotalRetirosCaja { get; set; }

    public decimal TotalDevolucionesEf { get; set; }

    public decimal EfectivoEsperado { get; set; }

    public decimal EfectivoContado { get; set; }

    public decimal? DiferenciaCierre { get; set; }

    public string? ObservacionesCierre { get; set; }

    public bool EsCorteAutomatico { get; set; }

    public bool ConteoPendiente { get; set; }

    public int? UsuarioConteoId { get; set; }

    public DateTime? FechaConteoRealUtc { get; set; }

    public virtual ICollection<AbonosPedidoCliente> AbonosPedidoCliente { get; set; } = new List<AbonosPedidoCliente>();

    public virtual ICollection<AperturasCajon> AperturasCajon { get; set; } = new List<AperturasCajon>();

    public virtual Cajas Caja { get; set; } = null!;

    public virtual ICollection<Compras> Compras { get; set; } = new List<Compras>();

    public virtual ICollection<Devoluciones> Devoluciones { get; set; } = new List<Devoluciones>();

    public virtual ICollection<MovimientosCaja> MovimientosCaja { get; set; } = new List<MovimientosCaja>();

    public virtual Usuarios UsuarioCierre { get; set; } = null!;

    public virtual Usuarios? UsuarioConteo { get; set; }

    public virtual ICollection<Ventas> Ventas { get; set; } = new List<Ventas>();
}
