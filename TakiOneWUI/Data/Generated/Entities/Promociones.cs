namespace TakiOneWUI.Data.Generated.Entities;

public partial class Promociones
{
    public int PromocionId { get; set; }

    public Guid SyncId { get; set; }

    public int NegocioId { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public string TipoPromocion { get; set; } = null!;

    public string Alcance { get; set; } = null!;

    public decimal? ValorDescuento { get; set; }

    public int? CantidadCompraNxM { get; set; }

    public int? CantidadPagaNxM { get; set; }

    public decimal? MontoMinimoCompra { get; set; }

    public decimal? CantidadMinimaCompra { get; set; }

    public DateTime FechaInicio { get; set; }

    public DateTime? FechaFin { get; set; }

    public bool Activa { get; set; }

    public int VecesReactivada { get; set; }

    public DateTime? FechaUltimaReactivacionUtc { get; set; }

    public int CreadoPorUsuarioId { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaActualizacionUtc { get; set; }

    public virtual Usuarios CreadoPorUsuario { get; set; } = null!;

    public virtual ICollection<HistorialAplicaciones> HistorialAplicaciones { get; set; } = new List<HistorialAplicaciones>();

    public virtual ICollection<HistorialReactivaciones> HistorialReactivaciones { get; set; } = new List<HistorialReactivaciones>();

    public virtual Negocios Negocio { get; set; } = null!;

    public virtual ICollection<PromocionProductosBeneficio> PromocionProductosBeneficio { get; set; } = new List<PromocionProductosBeneficio>();

    public virtual ICollection<PromocionProductosCondicion> PromocionProductosCondicion { get; set; } = new List<PromocionProductosCondicion>();
}
