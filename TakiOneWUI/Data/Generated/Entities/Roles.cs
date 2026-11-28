namespace TakiOneWUI.Data.Generated.Entities;

public partial class Roles
{
    public string RolCodigo { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public virtual ICollection<Usuarios> Usuarios { get; set; } = new List<Usuarios>();
}
