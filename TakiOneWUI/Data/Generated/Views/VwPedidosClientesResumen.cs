namespace TakiOneWUI.Data.Generated.Views;

// Vista keyless: [pos].[vw_PedidosClientesResumen]
public partial class VwPedidosClientesResumen
{
    public long PedidoClienteId { get; set; }

    public int SucursalId { get; set; }

    public string FolioPedido { get; set; } = null!;

    public string ClienteNombre { get; set; } = null!;

    public string ClienteTelefono { get; set; } = null!;

    public decimal? TotalPedido { get; set; }

    public decimal TotalAbonado { get; set; }

    public decimal? SaldoPendiente { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateOnly? FechaEstimadaEntrega { get; set; }

    public DateTime? FechaEntregaRealUtc { get; set; }

    public bool DescontarInventario { get; set; }

    public string Estado { get; set; } = null!;
}
