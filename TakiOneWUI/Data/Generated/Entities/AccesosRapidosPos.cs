namespace TakiOneWUI.Data.Generated.Entities;

public partial class AccesosRapidosPos
{
    public int AccesoRapidoId { get; set; }

    public int SucursalId { get; set; }

    public string TipoAcceso { get; set; } = null!;

    public string? CodigoProducto { get; set; }

    public int? DepartamentoId { get; set; }

    public string EtiquetaCorta { get; set; } = null!;

    public string ColorTarjetaHex { get; set; } = null!;

    public int PosicionOrden { get; set; }

    public bool Activo { get; set; }

    public virtual Productos? CodigoProductoNavigation { get; set; }

    public virtual Departamentos? Departamento { get; set; }

    public virtual Sucursales Sucursal { get; set; } = null!;
}
