namespace TakiOneWUI.Data.Generated.Entities;

public partial class GastosRecurrentes
{
    public int GastoRecurrenteId { get; set; }

    public Guid SyncId { get; set; }

    public int SucursalId { get; set; }

    public string NaturalezaCodigo { get; set; } = null!;

    public int CategoriaMovimientoId { get; set; }

    public string ConceptoBase { get; set; } = null!;

    public decimal MontoEstimado { get; set; }

    public bool EsMontoVariable { get; set; }

    public string Frecuencia { get; set; } = null!;

    public byte? DiaVencimiento { get; set; }

    public DateOnly FechaInicio { get; set; }

    public DateOnly ProximaFechaPago { get; set; }

    public DateOnly? FechaFin { get; set; }

    public byte DiasAnticipacionAlerta { get; set; }

    public bool Activo { get; set; }

    public int CreadoPorUsuarioId { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public virtual CategoriasMovimientoCaja CategoriaMovimiento { get; set; } = null!;

    public virtual Usuarios CreadoPorUsuario { get; set; } = null!;

    public virtual ICollection<MovimientosCaja> MovimientosCaja { get; set; } = new List<MovimientosCaja>();

    public virtual Sucursales Sucursal { get; set; } = null!;
}
