namespace TakiOneWUI.Data.Generated.Views;

// Vista keyless: [pos].[vw_SesionesCajaResumen]
public partial class VwSesionesCajaResumen
{
    public long SesionCajaId { get; set; }

    public int CajaId { get; set; }

    public int SucursalId { get; set; }

    public string NombreCaja { get; set; } = null!;

    public int UsuarioAperturaId { get; set; }

    public int? UsuarioCierreId { get; set; }

    public DateTime FechaAperturaUtc { get; set; }

    public DateTime? FechaCierreUtc { get; set; }

    public decimal FondoInicial { get; set; }

    public decimal? EfectivoEsperadoCierre { get; set; }

    public decimal? EfectivoContadoCierre { get; set; }

    public decimal? DiferenciaCierre { get; set; }

    public string Estado { get; set; } = null!;

    public int TotalAperturasCajon { get; set; }

    public int AperturasManualesSinVenta { get; set; }
}
