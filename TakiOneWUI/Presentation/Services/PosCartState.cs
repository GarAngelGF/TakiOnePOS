using TakiOneWUI.Shared.Constants;

namespace TakiOneWUI.Presentation.Services;

public sealed class CartLineModel
{
    public string CodigoProducto { get; set; } = string.Empty;
    public string NombreProducto { get; set; } = string.Empty;
    public string? DescripcionPersonalizada { get; set; }
    public decimal Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal DescuentoRapidoItem { get; set; }

    public bool EsCargoGeneral =>
        string.Equals(CodigoProducto, ProductoSistemaConstants.CodigoGeneral, StringComparison.OrdinalIgnoreCase);

    public string NombreMostrar => !string.IsNullOrWhiteSpace(DescripcionPersonalizada)
        ? DescripcionPersonalizada!
        : NombreProducto;

    public decimal Subtotal => Math.Max(0m, Math.Round((Cantidad * PrecioUnitario) - DescuentoRapidoItem, 2, MidpointRounding.AwayFromZero));

    public string ResumenLinea => EsCargoGeneral
        ? $"GENERAL · Cant: {Cantidad:0.###} x {PrecioUnitario:C2} = {Subtotal:C2}"
        : $"{CodigoProducto} | Cant: {Cantidad:0.###} x {PrecioUnitario:C2} - Desc: {DescuentoRapidoItem:C2} = {Subtotal:C2}";
}

/// <summary>
/// Estado compartido del carrito del POS para reutilizarlo directamente al cambiar a "Pago con Anticipo / Contra Entrega".
/// </summary>
public sealed class PosCartState
{
    public List<CartLineModel> Items { get; } = new();
    public decimal DescuentoRapidoGlobal { get; set; }

    public void Clear()
    {
        Items.Clear();
        DescuentoRapidoGlobal = 0m;
    }
}
