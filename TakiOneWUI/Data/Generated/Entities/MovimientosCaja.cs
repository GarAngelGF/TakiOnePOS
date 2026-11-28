namespace TakiOneWUI.Data.Generated.Entities;

public partial class MovimientosCaja
{
    public long MovimientoCajaId { get; set; }

    public Guid SyncId { get; set; }

    public int CajaId { get; set; }

    public long? CorteCajaId { get; set; }

    public int UsuarioId { get; set; }

    public int? AutorizadoPorUsuarioId { get; set; }

    public string NaturalezaCodigo { get; set; } = null!;

    public int? CategoriaMovimientoId { get; set; }

    public int? GastoRecurrenteId { get; set; }

    public string Concepto { get; set; } = null!;

    public decimal SaldoPrevio { get; set; }

    public decimal MontoNeto { get; set; }

    public decimal SaldoPosterior { get; set; }

    public string? ReferenciaTipo { get; set; }

    public long? ReferenciaId { get; set; }

    public DateTime FechaHoraUtc { get; set; }

    public virtual Usuarios? AutorizadoPorUsuario { get; set; }

    public virtual Cajas Caja { get; set; } = null!;

    public virtual CategoriasMovimientoCaja? CategoriaMovimiento { get; set; }

    public virtual CortesCaja? CorteCaja { get; set; }

    public virtual GastosRecurrentes? GastoRecurrente { get; set; }

    public virtual NaturalezasMovimientoCaja NaturalezaCodigoNavigation { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
