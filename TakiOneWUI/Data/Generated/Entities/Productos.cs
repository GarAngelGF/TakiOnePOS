namespace TakiOneWUI.Data.Generated.Entities;

public partial class Productos
{
    public string CodigoProducto { get; set; } = null!;

    public Guid SyncId { get; set; }

    public int NegocioId { get; set; }

    public int DepartamentoId { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public string TipoCodigoBarras { get; set; } = null!;

    public bool CodigoAutogenerado { get; set; }

    public bool EsServicio { get; set; }

    public bool ControlaStock { get; set; }

    public string UnidadMedida { get; set; } = null!;

    public decimal CostoCompra { get; set; }

    public decimal PrecioVenta { get; set; }

    public string? ImagenRuta { get; set; }

    public string ColorTarjetaHex { get; set; } = "#F8FAFC";

    public bool PermiteVentaPorMonto { get; set; }

    public bool Activo { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaActualizacionUtc { get; set; }

    public virtual ICollection<AccesosRapidosPos> AccesosRapidosPos { get; set; } = new List<AccesosRapidosPos>();

    public virtual Departamentos Departamento { get; set; } = null!;

    public virtual ICollection<DetalleCompras> DetalleCompras { get; set; } = new List<DetalleCompras>();

    public virtual ICollection<DetalleDevoluciones> DetalleDevoluciones { get; set; } = new List<DetalleDevoluciones>();

    public virtual ICollection<DetalleOrdenesCompra> DetalleOrdenesCompra { get; set; } = new List<DetalleOrdenesCompra>();

    public virtual ICollection<DetallePedidosClientes> DetallePedidosClientes { get; set; } = new List<DetallePedidosClientes>();

    public virtual ICollection<DetalleVentas> DetalleVentas { get; set; } = new List<DetalleVentas>();

    public virtual ICollection<InventarioSucursal> InventarioSucursal { get; set; } = new List<InventarioSucursal>();

    public virtual ICollection<KardexInventario> KardexInventario { get; set; } = new List<KardexInventario>();

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<PromocionProductosBeneficio> PromocionProductosBeneficio { get; set; } = new List<PromocionProductosBeneficio>();

    public virtual ICollection<PromocionProductosCondicion> PromocionProductosCondicion { get; set; } = new List<PromocionProductosCondicion>();
}
