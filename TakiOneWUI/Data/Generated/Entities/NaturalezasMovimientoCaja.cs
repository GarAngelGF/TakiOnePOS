namespace TakiOneWUI.Data.Generated.Entities;

public partial class NaturalezasMovimientoCaja
{
    public string NaturalezaCodigo { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public short Signo { get; set; }

    public bool EsAutomatico { get; set; }

    public bool PermiteCategoriasUsuario { get; set; }

    public bool AfectaUtilidadOperativa { get; set; }

    public virtual ICollection<CategoriasMovimientoCaja> CategoriasMovimientoCaja { get; set; } = new List<CategoriasMovimientoCaja>();

    public virtual ICollection<MovimientosCaja> MovimientosCaja { get; set; } = new List<MovimientosCaja>();
}
