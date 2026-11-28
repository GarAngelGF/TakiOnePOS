namespace TakiOneWUI.Data.Generated.Entities;

public partial class CajasPosMp
{
    public string PosIdMp { get; set; } = null!;

    public string StoreIdMp { get; set; } = null!;

    public int CajaId { get; set; }

    public string ExternalPosId { get; set; } = null!;

    public string NombrePosMp { get; set; } = null!;

    public bool FixedAmount { get; set; }

    public string? QrData { get; set; }

    public string? QrImageUrl { get; set; }

    public bool Activo { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaActualizacionUtc { get; set; }

    public virtual Cajas Caja { get; set; } = null!;

    public virtual SucursalesMp StoreIdMpNavigation { get; set; } = null!;

    public virtual ICollection<TerminalesPoint> TerminalesPoint { get; set; } = new List<TerminalesPoint>();
}
