namespace TakiOneWUI.Data.Generated.Entities;

public partial class Compras
{
    public long CompraId { get; set; }

    public Guid SyncId { get; set; }

    public int SucursalId { get; set; }

    public int ProveedorId { get; set; }

    public long? OrdenCompraId { get; set; }

    public int? CajaId { get; set; }

    public long? CorteCajaId { get; set; }

    public int UsuarioId { get; set; }

    public string? FolioDocumento { get; set; }

    public decimal TotalCompra { get; set; }

    public bool PagadaDesdeCaja { get; set; }

    public string Estado { get; set; } = null!;

    public DateTime FechaCompraUtc { get; set; }

    public string? Notas { get; set; }

    public virtual Cajas? Caja { get; set; }

    public virtual CortesCaja? CorteCaja { get; set; }

    public virtual ICollection<DetalleCompras> DetalleCompras { get; set; } = new List<DetalleCompras>();

    public virtual ICollection<Devoluciones> Devoluciones { get; set; } = new List<Devoluciones>();

    public virtual OrdenesCompra? OrdenCompra { get; set; }

    public virtual Proveedores Proveedor { get; set; } = null!;

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
