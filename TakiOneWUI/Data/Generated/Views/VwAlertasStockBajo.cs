namespace TakiOneWUI.Data.Generated.Views;

// Vista keyless: [inv].[vw_AlertasStockBajo]
public partial class VwAlertasStockBajo
{
    public int SucursalId { get; set; }

    public string CodigoProducto { get; set; } = null!;

    public string ProductoNombre { get; set; } = null!;

    public string DepartamentoNombre { get; set; } = null!;

    public decimal StockActual { get; set; }

    public decimal StockReservado { get; set; }

    public decimal? StockDisponible { get; set; }

    public decimal StockMinimo { get; set; }

    public string NivelAlerta { get; set; } = null!;
}
