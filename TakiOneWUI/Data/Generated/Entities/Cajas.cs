namespace TakiOneWUI.Data.Generated.Entities;

public partial class Cajas
{
    public int CajaId { get; set; }

    public Guid SyncId { get; set; }

    public int SucursalId { get; set; }

    public string NombreCaja { get; set; } = null!;

    public string? NombreEquipoWindows { get; set; }

    public string? ImpresoraNombre { get; set; }

    public string ImpresoraModo { get; set; } = null!;

    public string? ImpresoraPuertoOIp { get; set; }

    public short AnchoPapelMm { get; set; }

    public string ComandoAbrirCajonHex { get; set; } = null!;

    public bool ImprimirTicketAutomatico { get; set; }

    public string TecladoVirtualModo { get; set; } = "COMPLETO";

    public bool MostrarPadNumericoPos { get; set; } = true;

    public bool MostrarCuadriculaRapidaPos { get; set; } = true;

    public byte ColumnasCuadriculaPos { get; set; } = 4;

    public bool Activo { get; set; }

    public virtual ICollection<AbonosPedidoCliente> AbonosPedidoCliente { get; set; } = new List<AbonosPedidoCliente>();

    public virtual ICollection<AperturasCajon> AperturasCajon { get; set; } = new List<AperturasCajon>();

    public virtual ICollection<CajasPosMp> CajasPosMp { get; set; } = new List<CajasPosMp>();

    public virtual ICollection<Compras> Compras { get; set; } = new List<Compras>();

    public virtual ICollection<CortesCaja> CortesCaja { get; set; } = new List<CortesCaja>();

    public virtual ICollection<Devoluciones> Devoluciones { get; set; } = new List<Devoluciones>();

    public virtual ICollection<MovimientosCaja> MovimientosCaja { get; set; } = new List<MovimientosCaja>();

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual ICollection<TerminalesPoint> TerminalesPoint { get; set; } = new List<TerminalesPoint>();

    public virtual ICollection<Ventas> Ventas { get; set; } = new List<Ventas>();
}
