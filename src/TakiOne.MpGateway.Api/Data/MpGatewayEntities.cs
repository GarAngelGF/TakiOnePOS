namespace TakiOne.MpGateway.Api.Data;

public sealed class CoreNegocio
{
    public int NegocioId { get; set; }
    public string NombreComercial { get; set; } = string.Empty;
    public bool Activo { get; set; }
}

public sealed class CoreSucursal
{
    public int SucursalId { get; set; }
    public int NegocioId { get; set; }
    public string CodigoSucursal { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string? Direccion { get; set; }
    public bool Activo { get; set; }
}

public sealed class CoreCaja
{
    public int CajaId { get; set; }
    public int SucursalId { get; set; }
    public string NombreCaja { get; set; } = string.Empty;
    public bool Activo { get; set; }
}

public sealed class CoreUsuario
{
    public int UsuarioId { get; set; }
    public int NegocioId { get; set; }
    public int? SucursalId { get; set; }
    public string RolCodigo { get; set; } = string.Empty;
    public string NombreMostrar { get; set; } = string.Empty;
    public bool Activo { get; set; }
}

public sealed class MpOAuthSesion
{
    public string StateToken { get; set; } = string.Empty;
    public Guid SessionId { get; set; }
    public int NegocioId { get; set; }
    public int SucursalId { get; set; }
    public int UsuarioId { get; set; }
    public string RedirectUri { get; set; } = string.Empty;
    public byte[] CodeVerifierCifrado { get; set; } = Array.Empty<byte>();
    public string AlgoritmoCifrado { get; set; } = "AES256-GCM";
    public string KeyVersion { get; set; } = "v1";
    public string? EquipoOrigen { get; set; }
    public long? MpUserIdResultado { get; set; }
    public string? CodigoError { get; set; }
    public string? MensajeError { get; set; }
    public string Estado { get; set; } = "PENDIENTE";
    public DateTime FechaCreacionUtc { get; set; }
    public DateTime FechaExpiracionUtc { get; set; }
    public DateTime? FechaCompletadoUtc { get; set; }
}

public sealed class MpCuentaVinculada
{
    public long MpUserId { get; set; }
    public int NegocioId { get; set; }
    public int VinculadoPorUsuarioId { get; set; }
    public string? CorreoCuentaMp { get; set; }
    public string? NombreTitularMp { get; set; }
    public string? SiteId { get; set; }
    public string? PublicKey { get; set; }
    public bool LiveMode { get; set; }
    public byte[] AccessTokenCifrado { get; set; } = Array.Empty<byte>();
    public byte[] RefreshTokenCifrado { get; set; } = Array.Empty<byte>();
    public string AlgoritmoCifrado { get; set; } = "AES256-GCM";
    public string KeyVersion { get; set; } = "v1";
    public DateTime TokenExpiraEnUtc { get; set; }
    public DateTime? RefreshTokenExpiraEnUtc { get; set; }
    public string? ScopeAutorizado { get; set; }
    public string EstadoVinculacion { get; set; } = "ACTIVA";
    public DateTime FechaAutorizacionUtc { get; set; }
    public DateTime? UltimoRefreshUtc { get; set; }
    public DateTime? FechaRevocacionUtc { get; set; }
    public byte IntentosRefreshFallidos { get; set; }
    public string? UltimoErrorRefresh { get; set; }
    public DateTime FechaVinculacionUtc { get; set; }
}

public sealed class MpSucursal
{
    public string StoreIdMp { get; set; } = string.Empty;
    public long MpUserId { get; set; }
    public int SucursalId { get; set; }
    public string ExternalStoreId { get; set; } = string.Empty;
    public string NombreStoreMp { get; set; } = string.Empty;
    public bool Activo { get; set; } = true;
    public DateTime FechaCreacionUtc { get; set; }
    public DateTime FechaActualizacionUtc { get; set; }
}

public sealed class MpCajaPos
{
    public string PosIdMp { get; set; } = string.Empty;
    public string StoreIdMp { get; set; } = string.Empty;
    public int CajaId { get; set; }
    public string ExternalPosId { get; set; } = string.Empty;
    public string NombrePosMp { get; set; } = string.Empty;
    public bool FixedAmount { get; set; }
    public string? QrData { get; set; }
    public string? QrImageUrl { get; set; }
    public bool Activo { get; set; } = true;
    public DateTime FechaCreacionUtc { get; set; }
    public DateTime FechaActualizacionUtc { get; set; }
}

public sealed class MpTerminalPoint
{
    public string DeviceId { get; set; } = string.Empty;
    public long MpUserId { get; set; }
    public int SucursalId { get; set; }
    public int? CajaId { get; set; }
    public string AliasTerminal { get; set; } = string.Empty;
    public string ModoOperacion { get; set; } = "PDV";
    public string? StoreIdMp { get; set; }
    public string? PosIdMp { get; set; }
    public string? ExternalId { get; set; }
    public string? NumeroSerie { get; set; }
    public string? ModeloDispositivo { get; set; }
    public string EstadoOnboarding { get; set; } = "PENDIENTE_APP_MP";
    public bool Activo { get; set; } = true;
    public DateTime FechaVinculacionUtc { get; set; }
    public DateTime UltimaVerificacionUtc { get; set; }
}

public sealed class MpIntencionPago
{
    public Guid IntencionPagoId { get; set; }
    public string DeviceId { get; set; } = string.Empty;
    public int UsuarioId { get; set; }
    public string OrigenTipo { get; set; } = string.Empty;
    public long? PagoVentaId { get; set; }
    public long? AbonoPedidoId { get; set; }
    public string? MpPaymentIntentId { get; set; }
    public string? MpOrderId { get; set; }
    public long? MpPaymentId { get; set; }
    public string? MpOrderPaymentId { get; set; }
    public string ApiVersion { get; set; } = "ORDERS_V1";
    public decimal Monto { get; set; }
    public string Estado { get; set; } = "CREADA";
    public string? TipoTarjeta { get; set; }
    public string? Ultimos4Digitos { get; set; }
    public string? CodigoError { get; set; }
    public string? MensajeError { get; set; }
    public DateTime FechaCreacionUtc { get; set; }
    public DateTime FechaActualizacionUtc { get; set; }
}

public sealed class MpAuditoriaEvento
{
    public long AuditoriaEventoId { get; set; }
    public Guid CorrelationId { get; set; }
    public int NegocioId { get; set; }
    public int? SucursalId { get; set; }
    public int? UsuarioId { get; set; }
    public long? MpUserId { get; set; }
    public string? DeviceId { get; set; }
    public string TipoEvento { get; set; } = string.Empty;
    public string Resultado { get; set; } = "OK";
    public string? CodigoError { get; set; }
    public string? DetalleJson { get; set; }
    public string? EquipoOIp { get; set; }
    public DateTime FechaEventoUtc { get; set; }
}
