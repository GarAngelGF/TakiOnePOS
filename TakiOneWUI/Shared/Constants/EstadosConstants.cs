namespace TakiOneWUI.Shared.Constants;

public static class EstadosConstants
{
    public static class TecladoVirtual
    {
        public const string Completo = "COMPLETO";
        public const string SoloNumerico = "SOLO_NUMERICO";
        public const string Desactivado = "DESACTIVADO";
    }

    public static class TipoAccesoRapido
    {
        public const string Producto = "PRODUCTO";
        public const string Departamento = "DEPARTAMENTO";
        public const string VentaRapida = "VENTA_RAPIDA";
    }

    public static class Venta
    {
        public const string Completada = "COMPLETADA";
        public const string DevueltaParcial = "DEVUELTA_PARCIAL";
        public const string DevueltaTotal = "DEVUELTA_TOTAL";
        public const string Cancelada = "CANCELADA";
    }

    public static class PedidoCliente
    {
        public const string Pendiente = "PENDIENTE";
        public const string LiquidadoPorEntregar = "LIQUIDADO_POR_ENTREGAR";
        public const string Entregado = "ENTREGADO";
        public const string Cancelado = "CANCELADO";
    }

    public static class OrdenCompra
    {
        public const string Pendiente = "PENDIENTE";
        public const string Enviada = "ENVIADA";
        public const string Parcial = "PARCIAL";
        public const string Recibida = "RECIBIDA";
        public const string Cancelada = "CANCELADA";
    }

    public static class Compra
    {
        public const string Registrada = "REGISTRADA";
        public const string Cancelada = "CANCELADA";
    }

    public static class Licencia
    {
        public const string Pendiente = "PENDIENTE";
        public const string Activa = "ACTIVA";
        public const string Vencida = "VENCIDA";
        public const string Suspendida = "SUSPENDIDA";
        public const string Revocada = "REVOCADA";
    }

    public static class IntencionPagoMp
    {
        public const string Creada = "CREADA";
        public const string Open = "OPEN";
        public const string OnTerminal = "ON_TERMINAL";
        public const string AtTerminal = "AT_TERMINAL";
        public const string ActionRequired = "ACTION_REQUIRED";
        public const string Processing = "PROCESSING";
        public const string Processed = "PROCESSED";
        public const string Finished = "FINISHED";
        public const string Canceled = "CANCELED";
        public const string Abandoned = "ABANDONED";
        public const string Expired = "EXPIRED";
        public const string Failed = "FAILED";
        public const string Refunded = "REFUNDED";
        public const string Error = "ERROR";
        public const string Timeout = "TIMEOUT";
    }

    public static class ModoOperacionPoint
    {
        public const string Pdv = "PDV";
        public const string SelfService = "SELF_SERVICE";
        public const string Standalone = "STANDALONE";
    }

    public static class ModoRedondeoPrecio
    {
        public const string SinRedondeo = "SinRedondeo";
        public const string RedondeoEntero30 = "RedondeoEntero30";
        public const string RedondeoMedio50 = "RedondeoMedio50";
    }
}
