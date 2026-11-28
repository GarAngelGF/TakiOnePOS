namespace TakiOneWUI.Data.Generated.Entities;

public partial class CategoriasMovimientoCaja
{
    public int CategoriaMovimientoId { get; set; }

    public Guid SyncId { get; set; }

    public int NegocioId { get; set; }

    public string NaturalezaCodigo { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public bool RequiereAutorizacionAdmin { get; set; }

    public bool RequiereConcepto { get; set; }

    public bool Activo { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public virtual ICollection<GastosRecurrentes> GastosRecurrentes { get; set; } = new List<GastosRecurrentes>();

    public virtual ICollection<MovimientosCaja> MovimientosCaja { get; set; } = new List<MovimientosCaja>();

    public virtual NaturalezasMovimientoCaja NaturalezaCodigoNavigation { get; set; } = null!;

    public virtual Negocios Negocio { get; set; } = null!;
}
