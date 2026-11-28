namespace TakiOneWUI.Data.Generated.Entities;

public partial class KardexInventario
{
    public long KardexId { get; set; }

    public int SucursalId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public int UsuarioId { get; set; }

    public string TipoMovimiento { get; set; } = null!;

    public decimal Cantidad { get; set; }

    public decimal StockActualPrevio { get; set; }

    public decimal StockActualPosterior { get; set; }

    public decimal StockReservadoPrevio { get; set; }

    public decimal StockReservadoPosterior { get; set; }

    public string ReferenciaTipo { get; set; } = null!;

    public long? ReferenciaId { get; set; }

    public string? Motivo { get; set; }

    public DateTime FechaHoraUtc { get; set; }

    public virtual Productos CodigoProductoNavigation { get; set; } = null!;

    public virtual Sucursales Sucursal { get; set; } = null!;

    public virtual Usuarios Usuario { get; set; } = null!;
}
