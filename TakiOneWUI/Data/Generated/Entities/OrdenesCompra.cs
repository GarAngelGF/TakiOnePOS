namespace TakiOneWUI.Data.Generated.Entities;

public partial class OrdenesCompra
{
    public long OrdenCompraId { get; set; }

    public Guid SyncId { get; set; }

    public int SucursalId { get; set; }

    public int ProveedorId { get; set; }

    public int UsuarioId { get; set; }

    public string FolioOrden { get; set; } = null!;

    public DateTime FechaEmisionUtc { get; set; }

    public DateOnly? FechaEstimadaEntrega { get; set; }

    public string Estado { get; set; } = null!;

    public string? Observaciones { get; set; }

    public virtual ICollection<Compras> Compras { get; set; } = new List<Compras>();

    public virtual ICollection<DetalleOrdenesCompra> DetalleOrdenesCompra { get; set; } = new List<DetalleOrdenesCompra>();

    public virtual Proveedores Proveedor { get; set; } = null!;

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
