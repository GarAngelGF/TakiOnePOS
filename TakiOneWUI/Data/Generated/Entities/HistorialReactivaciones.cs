namespace TakiOneWUI.Data.Generated.Entities;

public partial class HistorialReactivaciones
{
    public long HistorialReactivacionId { get; set; }

    public int PromocionId { get; set; }

    public int UsuarioId { get; set; }

    public DateTime FechaInicioAnterior { get; set; }

    public DateTime? FechaFinAnterior { get; set; }

    public DateTime FechaInicioNueva { get; set; }

    public DateTime? FechaFinNueva { get; set; }

    public string? Motivo { get; set; }

    public DateTime FechaRegistroUtc { get; set; }

    public virtual Promociones Promocion { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
