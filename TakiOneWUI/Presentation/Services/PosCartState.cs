namespace TakiOneWUI.Presentation.Services;

public sealed class CartLineModel
{
    public string CodigoProducto { get; set; } = string.Empty;
    public string NombreProducto { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal DescuentoRapidoItem { get; set; }

    public decimal Subtotal => Math.Max(0m, Math.Round((Cantidad * PrecioUnitario) - DescuentoRapidoItem, 2, MidpointRounding.AwayFromZero));

    public string ResumenLinea => $"{CodigoProducto} - {NombreProducto} | Cant: {Cantidad:0.###} x {PrecioUnitario:C2} - Desc: {DescuentoRapidoItem:C2} = {Subtotal:C2}";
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
