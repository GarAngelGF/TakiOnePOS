namespace TakiOneWUI.Modules.Sales.DTOs;

public sealed record PendienteCorteCajaDto(
    int CajaId,
    int SucursalId,
    string NombreCaja,
    DateTime FechaInicioPeriodoUtc,
    decimal TotalVentasEfectivo,
    decimal TotalVentasTarjetaMp,
    decimal TotalVentasTransf,
    decimal TotalIngresosExtra,
    decimal TotalGastosOperativos,
    decimal TotalRetirosCaja,
    decimal TotalDevolucionesEf,
    decimal TotalComprasCaja,
    decimal EfectivoEsperado,
    int TotalAperturasCajon,
    int AperturasManualesSinVenta,
    int OperacionesPendientes);

public sealed record CorteCajaDto(
    long CorteCajaId,
    int CajaId,
    int SucursalId,
    string NombreCaja,
    int UsuarioCierreId,
    string UsuarioCierreNombre,
    DateTime FechaInicioPeriodoUtc,
    DateTime FechaCierreUtc,
    decimal TotalVentasEfectivo,
    decimal TotalVentasTarjetaMp,
    decimal TotalVentasTransf,
    decimal TotalIngresosExtra,
    decimal TotalGastosOperativos,
    decimal TotalRetirosCaja,
    decimal TotalDevolucionesEf,
    decimal EfectivoEsperado,
    decimal EfectivoContado,
    decimal DiferenciaCierre,
    string? ObservacionesCierre,
    int TotalAperturasCajon,
    int AperturasManualesSinVenta,
    bool EsCorteAutomatico = false,
    bool ConteoPendiente = false,
    int? UsuarioConteoId = null,
    string? UsuarioConteoNombre = null,
    DateTime? FechaConteoRealUtc = null);

public sealed record EjecutarCorteCajaRequestDto(
    int CajaId,
    int UsuarioCierreId,
    decimal EfectivoContado,
    string? ObservacionesCierre = null);

public sealed record RegistrarAperturaCajonRequestDto(
    int CajaId,
    int UsuarioId,
    string MotivoApertura,
    string? ReferenciaTipo = null,
    long? ReferenciaId = null,
    string? Observacion = null,
    bool EnviarPulsoFisico = true);

public sealed record TotalesConsolidadosCorteDto(
    decimal IngresosEfectivo,
    decimal VentasEfectivo,
    decimal EntradasEfectivoCaja,
    decimal TarjetaYTransferencia,
    decimal VentasTarjetaMp,
    decimal VentasTransferencia,
    decimal TotalRetirosYSalidasEfectivo,
    decimal RetirosCaja,
    decimal GastosOperativos,
    decimal DevolucionesYComprasEfectivo,
    decimal DineroRestanteEsperado,
    decimal TotalIngresosGeneral);
