namespace TakiOneWUI.Data.Generated.Entities;

public partial class IntencionesPago
{
    public Guid IntencionPagoId { get; set; }

    public string DeviceId { get; set; } = null!;

    public int UsuarioId { get; set; }

    public string OrigenTipo { get; set; } = null!;

    public long? PagoVentaId { get; set; }

    public long? AbonoPedidoId { get; set; }

    public string? MpPaymentIntentId { get; set; }

    public string? MpOrderId { get; set; }

    public long? MpPaymentId { get; set; }

    public string? MpOrderPaymentId { get; set; }

    public string ApiVersion { get; set; } = null!;

    public decimal Monto { get; set; }

    public string Estado { get; set; } = null!;

    public string? TipoTarjeta { get; set; }

    public string? Ultimos4Digitos { get; set; }

    public string? CodigoError { get; set; }

    public string? MensajeError { get; set; }

    public DateTime FechaCreacionUtc { get; set; }

    public DateTime FechaActualizacionUtc { get; set; }

    public virtual AbonosPedidoCliente? AbonoPedido { get; set; }

    public virtual TerminalesPoint Device { get; set; } = null!;

    public virtual PagosVenta? PagoVenta { get; set; }

    public virtual Usuarios Usuario { get; set; } = null!;
}
