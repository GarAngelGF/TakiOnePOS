namespace TakiOneWUI.Modules.Promotions.DTOs;

public sealed record PromocionDto(
    int PromocionId,
    int NegocioId,
    string Nombre,
    string? Descripcion,
    string TipoPromocion,
    string Alcance,
    decimal? ValorDescuento,
    int? CantidadCompraNxM,
    int? CantidadPagaNxM,
    decimal? MontoMinimoCompra,
    decimal? CantidadMinimaCompra,
    DateTime FechaInicio,
    DateTime? FechaFin,
    bool Activa,
    int VecesReactivada,
    DateTime? FechaUltimaReactivacionUtc,
    IReadOnlyList<CondicionPromocionDto> Condiciones,
    IReadOnlyList<BeneficioPromocionDto> Beneficios);

public sealed record GuardarPromocionRequestDto(
    int? PromocionId,
    int NegocioId,
    int UsuarioId,
    string Nombre,
    string? Descripcion,
    string TipoPromocion,
    string Alcance,
    decimal? ValorDescuento,
    int? CantidadCompraNxM,
    int? CantidadPagaNxM,
    decimal? MontoMinimoCompra,
    decimal? CantidadMinimaCompra,
    DateTime FechaInicio,
    DateTime? FechaFin,
    bool Activa,
    IReadOnlyList<CondicionPromocionDto> Condiciones,
    IReadOnlyList<BeneficioPromocionDto> Beneficios);

public sealed record ReactivarPromocionRequestDto(
    int PromocionId,
    int NegocioId,
    int UsuarioId,
    DateTime FechaInicioNueva,
    DateTime? FechaFinNueva,
    string? Motivo = null);

public sealed record HistorialReactivacionDto(
    long HistorialReactivacionId,
    int PromocionId,
    int UsuarioId,
    string UsuarioNombre,
    DateTime FechaInicioAnterior,
    DateTime? FechaFinAnterior,
    DateTime FechaInicioNueva,
    DateTime? FechaFinNueva,
    string? Motivo,
    DateTime FechaRegistroUtc);

public sealed record HistorialAplicacionDto(
    long HistorialPromoId,
    int PromocionId,
    long? VentaId,
    long? PedidoClienteId,
    string NombrePromocionSnapshot,
    string TipoPromocionSnapshot,
    decimal MontoDescontado,
    DateTime FechaAplicacionUtc);
