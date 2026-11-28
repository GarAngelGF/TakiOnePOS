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

    public bool Activo { get; set; }

    public virtual ICollection<CajasPosMp> CajasPosMp { get; set; } = new List<CajasPosMp>();

    public virtual ICollection<SesionesCaja> SesionesCaja { get; set; } = new List<SesionesCaja>();

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual ICollection<TerminalesPoint> TerminalesPoint { get; set; } = new List<TerminalesPoint>();
}
