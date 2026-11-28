namespace TakiOneWUI.Data.Generated.Entities;

public partial class Licencias
{
    public string ClaveLicencia { get; set; } = null!;

    public int NegocioId { get; set; }

    public string PlanTipo { get; set; } = null!;

    public string Estado { get; set; } = null!;

    public short MaxSucursales { get; set; }

    public short MaxCajas { get; set; }

    public string? HuellaHardware { get; set; }

    public DateTime? FechaActivacionUtc { get; set; }

    public DateTime? FechaVencimientoUtc { get; set; }

    public DateTime? UltimaValidacionUtc { get; set; }

    public virtual Negocios Negocio { get; set; } = null!;
}
