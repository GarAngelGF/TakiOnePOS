namespace TakiOneWUI.Data.Generated.Entities;

public partial class TerminalesPoint
{
    public string DeviceId { get; set; } = null!;

    public long MpUserId { get; set; }

    public int SucursalId { get; set; }

    public int? CajaId { get; set; }

    public string AliasTerminal { get; set; } = null!;

    public string ModoOperacion { get; set; } = null!;

    public string? StoreIdMp { get; set; }

    public string? PosIdMp { get; set; }

    public string? ExternalId { get; set; }

    public string? NumeroSerie { get; set; }

    public string? ModeloDispositivo { get; set; }

    public string EstadoOnboarding { get; set; } = null!;

    public bool Activo { get; set; }

    public DateTime FechaVinculacionUtc { get; set; }

    public DateTime UltimaVerificacionUtc { get; set; }

    public virtual Cajas? Caja { get; set; }

    public virtual ICollection<IntencionesPago> IntencionesPago { get; set; } = new List<IntencionesPago>();

    public virtual CuentasVinculadas MpUser { get; set; } = null!;

    public virtual CajasPosMp? PosIdMpNavigation { get; set; }

    public virtual Sucursales Sucursal { get; set; } = null!;
}
