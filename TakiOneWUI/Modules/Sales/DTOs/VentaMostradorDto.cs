namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record ItemVentaRequestDto(
    string CodigoProducto,
    decimal Cantidad,
    decimal? PrecioUnitarioOverride = null,
    decimal DescuentoRapidoItem = 0m,
    string? DescripcionPersonalizada = null);

public sealed record PagoVentaRequestDto(
    string MetodoPagoCodigo,
    decimal MontoAplicado,
    decimal? MontoRecibido = null,
    string? ReferenciaExterna = null);

public sealed record RegistrarVentaMostradorRequestDto(
    int NegocioId,
    int SucursalId,
    int CajaId,
    int UsuarioId,
    IReadOnlyList<ItemVentaRequestDto> Items,
    IReadOnlyList<PagoVentaRequestDto> Pagos,
    decimal DescuentoRapidoGlobal = 0m,
    bool EvaluarPromocionesAutomaticas = true,
    bool ImprimirTicket = false);

public sealed record VentaMostradorDto(
    long VentaId,
    string FolioVenta,
    int SucursalId,
    int CajaId,
    decimal SubtotalBruto,
    decimal DescuentoRapidoGlobal,
    decimal DescuentoPromociones,
    decimal TotalVenta,
    decimal TotalPagado,
    decimal CambioTotal,
    string Estado,
    DateTime FechaHoraUtc,
    IReadOnlyList<string> PromocionesAplicadas);
