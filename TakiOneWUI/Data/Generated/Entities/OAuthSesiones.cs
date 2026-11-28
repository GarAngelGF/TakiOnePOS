namespace TakiOneWUI.Data.Generated.Entities;

public partial class OAuthSesiones
{
    public string StateToken { get; set; } = null!;

    public int NegocioId { get; set; }

    public int SucursalId { get; set; }

    public int UsuarioId { get; set; }

    public byte[] CodeVerifierCifrado { get; set; } = null!;

    public string Estado { get; set; } = null!;

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaExpiracionUtc { get; set; }

    public DateTime? FechaCompletadoUtc { get; set; }

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
