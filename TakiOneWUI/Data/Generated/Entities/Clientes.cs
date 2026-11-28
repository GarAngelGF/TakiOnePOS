namespace TakiOneWUI.Data.Generated.Entities;

public partial class Clientes
{
    public int ClienteId { get; set; }

    public Guid SyncId { get; set; }

    public int NegocioId { get; set; }

    public string NombreCompleto { get; set; } = null!;

    public string TelefonoContacto { get; set; } = null!;

    public string? Notas { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<PedidosClientes> PedidosClientes { get; set; } = new List<PedidosClientes>();
}
