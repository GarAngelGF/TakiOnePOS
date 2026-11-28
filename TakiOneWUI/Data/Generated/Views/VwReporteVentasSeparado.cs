namespace TakiOneWUI.Data.Generated.Views;

// Vista keyless: [pos].[vw_ReporteVentasSeparado]
public partial class VwReporteVentasSeparado
{
    public string ModalidadVenta { get; set; } = null!;

    public int SucursalId { get; set; }

    public DateOnly? FechaUtc { get; set; }

    public long DocumentoId { get; set; }

    public string Folio { get; set; } = null!;

    public string Estado { get; set; } = null!;

    public decimal? IngresoVenta { get; set; }

    public decimal CostoTotal { get; set; }

    public decimal? GananciaBruta { get; set; }
}
