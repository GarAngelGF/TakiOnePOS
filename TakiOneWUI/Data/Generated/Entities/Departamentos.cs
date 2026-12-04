namespace TakiOneWUI.Data.Generated.Entities;

public partial class Departamentos
{
    public int DepartamentoId { get; set; }

    public Guid SyncId { get; set; }

    public int NegocioId { get; set; }

    public int? DepartamentoPadreId { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public string? ImagenRuta { get; set; }

    public string ColorTarjetaHex { get; set; } = "#EFF6FF";

    public int OrdenVisual { get; set; }

    public bool Activo { get; set; }

    public virtual ICollection<AccesosRapidosPos> AccesosRapidosPos { get; set; } = new List<AccesosRapidosPos>();

    public virtual Departamentos? DepartamentoPadre { get; set; }

    public virtual ICollection<Departamentos> InverseDepartamentoPadre { get; set; } = new List<Departamentos>();

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<Productos> Productos { get; set; } = new List<Productos>();
}
