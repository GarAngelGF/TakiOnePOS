namespace TakiOneWUI.Data.Generated.Entities;

public partial class Proveedores
{
    public int ProveedorId { get; set; }

    public Guid SyncId { get; set; }

    public int NegocioId { get; set; }

    public string NombreComercial { get; set; } = null!;

    public string? NombreContacto { get; set; }

    public string Telefono { get; set; } = null!;

    public string? Correo { get; set; }

    public string? Rfc { get; set; }

    public string? Notas { get; set; }

    public bool Activo { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public virtual ICollection<Compras> Compras { get; set; } = new List<Compras>();

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<OrdenesCompra> OrdenesCompra { get; set; } = new List<OrdenesCompra>();
}
