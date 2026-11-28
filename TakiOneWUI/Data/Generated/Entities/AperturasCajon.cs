namespace TakiOneWUI.Data.Generated.Entities;

public partial class AperturasCajon
{
    public long AperturaCajonId { get; set; }

    public long SesionCajaId { get; set; }

    public int UsuarioId { get; set; }

    public string MotivoApertura { get; set; } = null!;

    public string? ReferenciaTipo { get; set; }

    public long? ReferenciaId { get; set; }

    public string? Observacion { get; set; }

    public DateTime FechaHoraUtc { get; set; }

    public virtual SesionesCaja SesionCaja { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
