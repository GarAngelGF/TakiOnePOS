namespace TakiOneWUI.Data.Generated.Views;

// Vista keyless: [pos].[vw_GastosRecurrentesPendientes]
public partial class VwGastosRecurrentesPendientes
{
    public int GastoRecurrenteId { get; set; }

    public int SucursalId { get; set; }

    public string CategoriaNombre { get; set; } = null!;

    public string ConceptoBase { get; set; } = null!;

    public decimal MontoEstimado { get; set; }

    public bool EsMontoVariable { get; set; }

    public string Frecuencia { get; set; } = null!;

    public DateOnly ProximaFechaPago { get; set; }

    public DateTime? UltimaFechaPagoUtc { get; set; }

    public int? DiasRestantes { get; set; }

    public string EstadoAlerta { get; set; } = null!;
}
