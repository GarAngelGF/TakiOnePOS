namespace TakiOneWUI.Data.Generated.Entities;

public partial class CuentasVinculadas
{
    public long MpUserId { get; set; }

    public int NegocioId { get; set; }

    public int VinculadoPorUsuarioId { get; set; }

    public string? CorreoCuentaMp { get; set; }

    public string? NombreTitularMp { get; set; }

    public byte[] AccessTokenCifrado { get; set; } = null!;

    public byte[] RefreshTokenCifrado { get; set; } = null!;

    public DateTime TokenExpiraEnUtc { get; set; }

    public string? ScopeAutorizado { get; set; }

    public string EstadoVinculacion { get; set; } = null!;

    public DateTime? UltimoRefreshUtc { get; set; }

    public DateTime FechaVinculacionUtc { get; set; }

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<TerminalesPoint> TerminalesPoint { get; set; } = new List<TerminalesPoint>();

    public virtual Usuarios VinculadoPorUsuario { get; set; } = null!;
}
