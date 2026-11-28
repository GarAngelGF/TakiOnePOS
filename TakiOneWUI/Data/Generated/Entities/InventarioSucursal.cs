namespace TakiOneWUI.Data.Generated.Entities;

public partial class InventarioSucursal
{
    public int SucursalId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public decimal StockActual { get; set; }

    public decimal StockReservado { get; set; }

    public decimal? StockDisponible { get; set; }

    public decimal StockMinimo { get; set; }

    public decimal? PrecioVentaSucursal { get; set; }

    public DateTime FechaActualizacionUtc { get; set; }

    public virtual Productos CodigoProductoNavigation { get; set; } = null!;

    public virtual Sucursales Sucursal { get; set; } = null!;
}
