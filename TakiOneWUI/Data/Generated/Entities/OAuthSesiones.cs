namespace TakiOneWUI.Data.Generated.Entities;

public partial class OAuthSesiones
{
    public string StateToken { get; set; } = null!;

    public Guid SessionId { get; set; }

    public int NegocioId { get; set; }

    public int SucursalId { get; set; }

    public int UsuarioId { get; set; }

    public string RedirectUri { get; set; } = null!;

    public byte[] CodeVerifierCifrado { get; set; } = null!;

    public string AlgoritmoCifrado { get; set; } = null!;

    public string KeyVersion { get; set; } = null!;

    public string? EquipoOrigen { get; set; }

    public long? MpUserIdResultado { get; set; }

    public string? CodigoError { get; set; }

    public string? MensajeError { get; set; }

    public string Estado { get; set; } = null!;

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaExpiracionUtc { get; set; }

    public DateTime? FechaCompletadoUtc { get; set; }

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
