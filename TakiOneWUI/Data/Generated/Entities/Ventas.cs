namespace TakiOneWUI.Data.Generated.Entities;

public partial class Ventas
{
    public long VentaId { get; set; }

    public Guid SyncId { get; set; }

    public int SucursalId { get; set; }

    public int CajaId { get; set; }

    public long? CorteCajaId { get; set; }

    public int UsuarioId { get; set; }

    public string FolioVenta { get; set; } = null!;

    public decimal SubtotalBruto { get; set; }

    public decimal DescuentoRapidoGlobal { get; set; }

    public decimal DescuentoPromociones { get; set; }

    public decimal? TotalVenta { get; set; }

    public string Estado { get; set; } = null!;

    public DateTime FechaHoraUtc { get; set; }

    public string? MotivoCancelacion { get; set; }

    public virtual Cajas Caja { get; set; } = null!;

    public virtual CortesCaja? CorteCaja { get; set; }

    public virtual ICollection<DetalleVentas> DetalleVentas { get; set; } = new List<DetalleVentas>();

    public virtual ICollection<Devoluciones> Devoluciones { get; set; } = new List<Devoluciones>();

    public virtual ICollection<HistorialAplicaciones> HistorialAplicaciones { get; set; } = new List<HistorialAplicaciones>();

    public virtual ICollection<PagosVenta> PagosVenta { get; set; } = new List<PagosVenta>();

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
