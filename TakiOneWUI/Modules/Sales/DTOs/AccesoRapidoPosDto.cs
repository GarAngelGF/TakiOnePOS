namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record AccesoRapidoPosDto(
    int AccesoRapidoId,
    int SucursalId,
    string TipoAcceso,
    string? CodigoProducto,
    int? DepartamentoId,
    string EtiquetaCorta,
    string ColorTarjetaHex,
    int PosicionOrden,
    bool Activo,
    string? ImagenRuta = null,
    decimal? PrecioProducto = null,
    bool PermiteVentaPorMonto = false);

public sealed record GuardarAccesoRapidoRequestDto(
    int? AccesoRapidoId,
    int SucursalId,
    string TipoAcceso,
    string? CodigoProducto,
    int? DepartamentoId,
    string EtiquetaCorta,
    string ColorTarjetaHex = "#EFF6FF",
    int PosicionOrden = 0,
    bool Activo = true);
