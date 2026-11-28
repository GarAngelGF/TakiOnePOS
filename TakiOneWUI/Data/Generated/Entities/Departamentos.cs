namespace TakiOneWUI.Data.Generated.Entities;

public partial class Departamentos
{
    public int DepartamentoId { get; set; }

    public Guid SyncId { get; set; }

    public int NegocioId { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public bool Activo { get; set; }

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<Productos> Productos { get; set; } = new List<Productos>();
}
