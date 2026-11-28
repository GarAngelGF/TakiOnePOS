namespace TakiOneWUI.Data.Generated.Entities;

public partial class MetodosPago
{
    public string MetodoPagoCodigo { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public bool RequiereTerminal { get; set; }

    public bool Activo { get; set; }

    public virtual ICollection<AbonosPedidoCliente> AbonosPedidoCliente { get; set; } = new List<AbonosPedidoCliente>();

    public virtual ICollection<PagosVenta> PagosVenta { get; set; } = new List<PagosVenta>();
}
