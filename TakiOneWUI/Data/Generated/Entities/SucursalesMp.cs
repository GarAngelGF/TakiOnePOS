namespace TakiOneWUI.Data.Generated.Entities;

public partial class SucursalesMp
{
    public string StoreIdMp { get; set; } = null!;

    public long MpUserId { get; set; }

    public int SucursalId { get; set; }

    public string ExternalStoreId { get; set; } = null!;

    public string NombreStoreMp { get; set; } = null!;

    public bool Activo { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaActualizacionUtc { get; set; }

    public virtual ICollection<CajasPosMp> CajasPosMp { get; set; } = new List<CajasPosMp>();

    public virtual CuentasVinculadas MpUser { get; set; } = null!;

    public virtual Sucursales Sucursal { get; set; } = null!;
}
