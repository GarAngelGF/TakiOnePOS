namespace TakiOneWUI.Data.Generated.Entities;

public partial class CuentasVinculadas
{
    public long MpUserId { get; set; }

    public int NegocioId { get; set; }

    public int VinculadoPorUsuarioId { get; set; }

    public string? CorreoCuentaMp { get; set; }

    public string? NombreTitularMp { get; set; }

    public string? SiteId { get; set; }

    public string? PublicKey { get; set; }

    public bool LiveMode { get; set; }

    public byte[] AccessTokenCifrado { get; set; } = null!;

    public byte[] RefreshTokenCifrado { get; set; } = null!;

    public string AlgoritmoCifrado { get; set; } = null!;

    public string KeyVersion { get; set; } = null!;

    public DateTime TokenExpiraEnUtc { get; set; }

    public DateTime? RefreshTokenExpiraEnUtc { get; set; }

    public string? ScopeAutorizado { get; set; }

    public string EstadoVinculacion { get; set; } = null!;

    public DateTime FechaAutorizacionUtc { get; set; }

    public DateTime? UltimoRefreshUtc { get; set; }

    public DateTime? FechaRevocacionUtc { get; set; }

    public byte IntentosRefreshFallidos { get; set; }

    public string? UltimoErrorRefresh { get; set; }

    public DateTime FechaVinculacionUtc { get; set; }

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<SucursalesMp> SucursalesMp { get; set; } = new List<SucursalesMp>();

    public virtual ICollection<TerminalesPoint> TerminalesPoint { get; set; } = new List<TerminalesPoint>();

    public virtual Usuarios VinculadoPorUsuario { get; set; } = null!;
}
