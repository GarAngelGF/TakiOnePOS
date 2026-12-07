using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Modules.Promotions.Services;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Sales.Sales;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Pos;

public sealed record PosResponsiveLayoutMetrics(
    double RightColumnWidth,
    double RightContentTargetHeight,
    bool IsCompactHeight,
    bool IsCompactWidth,
    bool CollapseSecondaryActionsInCalcMode);

public sealed record CobroPosResultadoDto(
    VentaMostradorDto Venta,
    bool TicketImpreso,
    string? AvisoImpresion,
    IReadOnlyList<(string Nombre, decimal Cantidad, decimal PrecioUnit, decimal Subtotal)> SnapshotItems,
    decimal Pagado,
    bool EsPagoEfectivo,
    string MetodoPagoEtiqueta);

public sealed class PosMainViewModel : ViewModelBase
{
    private readonly ProductoService _productoService;
    private readonly DepartamentoService _departamentoService;
    private readonly AccesoRapidoPosService _accesoRapidoService;
    private readonly EvaluadorPromocionesService _evaluadorPromociones;
    private readonly VentaMostradorService _ventaService;
    private readonly PosTicketPrintService _ticketPrintService;
    private readonly ILocalImageStorageService _imageStorage;
    private readonly ISessionContext _session;
    private readonly PosCartState _cart;

    public PosMainViewModel(
        ProductoService productoService,
        DepartamentoService departamentoService,
        AccesoRapidoPosService accesoRapidoService,
        EvaluadorPromocionesService evaluadorPromociones,
        VentaMostradorService ventaService,
        PosTicketPrintService ticketPrintService,
        ILocalImageStorageService imageStorage,
        ISessionContext session,
        PosCartState cart)
    {
        _productoService = productoService;
        _departamentoService = departamentoService;
        _accesoRapidoService = accesoRapidoService;
        _evaluadorPromociones = evaluadorPromociones;
        _ventaService = ventaService;
        _ticketPrintService = ticketPrintService;
        _imageStorage = imageStorage;
        _session = session;
        _cart = cart;
    }

    public PosCartState Cart => _cart;
    public ISessionContext Session => _session;

    public Func<string, Task<Result<ProductoDto>>>? ObtenerProductoPorCodigoOverride { get; set; }
    public Func<string?, Task<Result<IReadOnlyList<ProductoDto>>>>? BuscarProductosOverride { get; set; }

    public string? ResolverRutaImagen(string? storedPath) =>
        _imageStorage.ResolverRutaAbsolutaExistente(storedPath);

    public Task<Result<IReadOnlyList<ProductoDto>>> BuscarProductosAsync(
        string? termino,
        int? departamentoId = null,
        bool incluirSubdepartamentos = true)
    {
        if (departamentoId is null && BuscarProductosOverride is not null)
            return BuscarProductosOverride(termino);

        return _productoService.BuscarAsync(
            _session.NegocioId ?? 0,
            _session.SucursalId ?? 0,
            termino,
            departamentoId,
            incluirInactivos: false,
            incluirSubdepartamentos: incluirSubdepartamentos);
    }

    public Task<Result<ProductoDto>> ObtenerProductoPorCodigoAsync(string codigo) =>
        ObtenerProductoPorCodigoOverride is not null
            ? ObtenerProductoPorCodigoOverride(codigo)
            : _productoService.ObtenerPorCodigoAsync(_session.SucursalId ?? 0, codigo);

    public static (string CodigoLimpio, decimal Cantidad) ExtraerMultiplicadorYCodigo(
        string? entradaRaw,
        decimal multiplicadorExterno = 1m)
    {
        var baseMult = multiplicadorExterno > 0m ? multiplicadorExterno : 1m;
        var texto = entradaRaw?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(texto))
            return (string.Empty, baseMult);

        var sepIdx = texto.IndexOfAny(new[] { '*', '+' });
        if (sepIdx > 0 && sepIdx < texto.Length - 1)
        {
            var prefijo = texto[..sepIdx].Trim();
            var resto = texto[(sepIdx + 1)..].Trim();
            if (decimal.TryParse(prefijo, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var multPrefijo) &&
                multPrefijo > 0m &&
                !string.IsNullOrWhiteSpace(resto))
            {
                return (resto, Math.Round(multPrefijo * baseMult, 3, MidpointRounding.AwayFromZero));
            }
        }

        return (texto, baseMult);
    }

    public void AgregarLineaProductoAlCarrito(
        ProductoDto prod,
        decimal cantidad = 1m,
        string? descripcionPersonalizada = null)
    {
        var precio = prod.PrecioVentaSucursal ?? prod.PrecioVenta;
        var cantRedondeada = Math.Round(cantidad > 0m ? cantidad : 1m, 3, MidpointRounding.AwayFromZero);
        var esGeneral = string.Equals(prod.CodigoProducto, ProductoSistemaConstants.CodigoGeneral, StringComparison.OrdinalIgnoreCase);

        CartLineModel? existente = null;
        if (!esGeneral && string.IsNullOrWhiteSpace(descripcionPersonalizada))
        {
            existente = _cart.Items.FirstOrDefault(i =>
                !i.EsCargoGeneral &&
                string.IsNullOrWhiteSpace(i.DescripcionPersonalizada) &&
                string.Equals(i.CodigoProducto, prod.CodigoProducto, StringComparison.OrdinalIgnoreCase) &&
                i.DescuentoRapidoItem == 0m &&
                i.PrecioUnitario == precio);
        }

        if (existente is not null)
        {
            existente.Cantidad = Math.Round(existente.Cantidad + cantRedondeada, 3, MidpointRounding.AwayFromZero);
        }
        else
        {
            _cart.Items.Add(new CartLineModel
            {
                CodigoProducto = prod.CodigoProducto,
                NombreProducto = prod.Nombre,
                DescripcionPersonalizada = descripcionPersonalizada,
                Cantidad = cantRedondeada,
                PrecioUnitario = precio,
                DescuentoRapidoItem = 0m
            });
        }
    }

    public async Task<Result<(ProductoDto Producto, decimal Cantidad)>> EscanearYAgregarPorCodigoAsync(
        string? entradaCodigo,
        decimal multiplicador = 1m,
        bool agregarAlCarritoSiMontoLibre = false)
    {
        var (codigo, cantidad) = ExtraerMultiplicadorYCodigo(entradaCodigo, multiplicador);
        if (string.IsNullOrWhiteSpace(codigo))
            return Result.Fail<(ProductoDto, decimal)>(ErrorCodes.ValidationError, "Escanea o escribe un código válido.");

        var prodRes = await ObtenerProductoPorCodigoAsync(codigo).ConfigureAwait(false);
        if (prodRes.IsFailure ||
            prodRes.Value is null ||
            !prodRes.Value.Activo ||
            string.Equals(prodRes.Value.CodigoProducto, ProductoSistemaConstants.CodigoGeneral, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Fail<(ProductoDto, decimal)>(ErrorCodes.NotFound, $"El código '{codigo}' no está registrado en el catálogo.");
        }

        var prod = prodRes.Value;
        if (agregarAlCarritoSiMontoLibre || !prod.PermiteVentaPorMonto || cantidad != 1m)
            AgregarLineaProductoAlCarrito(prod, cantidad);

        return Result.Ok((prod, cantidad));
    }

    public async Task<Result<IReadOnlyList<ProductoDto>>> BuscarProductosPorNombreAsync(string? termino)
    {
        var t = termino?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(t))
            return Result.Ok<IReadOnlyList<ProductoDto>>(Array.Empty<ProductoDto>());

        var res = await BuscarProductosAsync(t, null).ConfigureAwait(false);
        if (res.IsFailure)
            return res;

        var filtrados = res.Value!
            .Where(p =>
                p.Activo &&
                !string.Equals(p.CodigoProducto, ProductoSistemaConstants.CodigoGeneral, StringComparison.OrdinalIgnoreCase) &&
                (p.Nombre.Contains(t, StringComparison.OrdinalIgnoreCase) ||
                 (!string.IsNullOrWhiteSpace(p.Descripcion) && p.Descripcion.Contains(t, StringComparison.OrdinalIgnoreCase))))
            .OrderByDescending(p => p.Nombre.StartsWith(t, StringComparison.OrdinalIgnoreCase))
            .ThenBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .Take(30)
            .ToList();

        return Result.Ok<IReadOnlyList<ProductoDto>>(filtrados);
    }

    public Task<Result<IReadOnlyList<DepartamentoDto>>> ListarDepartamentosAsync() =>
        _departamentoService.ListarAsync(_session.NegocioId ?? 0, incluirInactivos: false);

    public Task<Result<IReadOnlyList<AccesoRapidoPosDto>>> ListarAccesosRapidosAsync() =>
        _accesoRapidoService.ListarPorSucursalAsync(_session.SucursalId ?? 0, incluirInactivos: false);

    public static PosResponsiveLayoutMetrics CalcularLayoutResponsivoPos(
        double pageWidth,
        double pageHeight,
        bool mostrarNumPad,
        bool isCalculatorMode)
    {
        var w = pageWidth > 0 ? pageWidth : 1280;
        var h = pageHeight > 0 ? pageHeight : 800;

        var isCompactHeight = h < 740;
        var isCompactWidth = w < 1080;
        var rightColW = !mostrarNumPad ? 0 : Math.Clamp(Math.Round(w * 0.32), 244, 356);

        var chromeVertical = isCompactHeight ? 36.0 : 56.0;
        var innerHeight = Math.Max(0.0, h - chromeVertical);
        var collapseSecondary = mostrarNumPad && isCalculatorMode && innerHeight < 520.0;
        var minRequiredHeight = isCalculatorMode
            ? (collapseSecondary ? 410.0 : 520.0)
            : (isCompactHeight ? 350.0 : 420.0);
        var targetHeight = Math.Max(innerHeight, minRequiredHeight);

        return new PosResponsiveLayoutMetrics(
            rightColW,
            targetHeight,
            isCompactHeight,
            isCompactWidth,
            collapseSecondary);
    }

    public static IReadOnlyList<DepartamentoDto> ObtenerDepartamentosRaizOrdenados(
        IEnumerable<DepartamentoDto> departamentos) =>
        AccesoRapidoPosService.ObtenerDepartamentosRaizOrdenados(departamentos);

    public static IReadOnlyList<DepartamentoDto> ObtenerSubdepartamentosOrdenados(
        IEnumerable<DepartamentoDto> departamentos,
        int departamentoPadreId) =>
        AccesoRapidoPosService.ObtenerSubdepartamentosOrdenados(departamentos, departamentoPadreId);

    public static IReadOnlyList<ProductoDto> ObtenerProductosDirectosOrdenados(
        IEnumerable<ProductoDto> productos,
        int departamentoId) =>
        AccesoRapidoPosService.ObtenerProductosDirectosOrdenados(productos, departamentoId);

    public Task<Result<AccesoRapidoPosDto>> GuardarAccesoRapidoAsync(
        string tipoAcceso,
        string? codigoProducto,
        int? departamentoId,
        string etiquetaCorta,
        string colorHex = "#EFF6FF",
        int posicionOrden = 0) =>
        _accesoRapidoService.GuardarAsync(new GuardarAccesoRapidoRequestDto(
            null,
            _session.SucursalId ?? 0,
            tipoAcceso,
            codigoProducto,
            departamentoId,
            etiquetaCorta,
            colorHex,
            posicionOrden,
            Activo: true));

    public Result<decimal> CalcularCantidadPorMonto(decimal precioUnitario, decimal montoEnPesos)
    {
        var qty = VentaMostradorService.CalcularCantidadPorMonto(montoEnPesos, precioUnitario);
        return qty > 0m
            ? Result.Ok(qty)
            : Result.Fail<decimal>(ErrorCodes.ValidationError, "Precio unitario y monto deben ser mayores a cero.");
    }

    public static Result<CartLineModel> CrearLineaCargoGeneral(decimal monto, string? descripcionOpcional = null)
    {
        var montoRedondeado = Math.Round(monto, 2, MidpointRounding.AwayFromZero);
        if (montoRedondeado <= 0m)
            return Result.Fail<CartLineModel>(ErrorCodes.ValidationError, "El monto del cargo general debe ser mayor a cero.");

        var desc = string.IsNullOrWhiteSpace(descripcionOpcional)
            ? ProductoSistemaConstants.EtiquetaCargoGeneralDefault
            : (descripcionOpcional.Trim().Length > 150 ? descripcionOpcional.Trim()[..150] : descripcionOpcional.Trim());

        return Result.Ok(new CartLineModel
        {
            CodigoProducto = ProductoSistemaConstants.CodigoGeneral,
            NombreProducto = desc,
            DescripcionPersonalizada = desc,
            Cantidad = 1m,
            PrecioUnitario = montoRedondeado,
            DescuentoRapidoItem = 0m
        });
    }

    public Task<ResultadoPromocionDto> EvaluarPromocionesAsync()
    {
        var items = _cart.Items
            .Select(i => new ItemCarritoEvaluacionDto(i.CodigoProducto, i.Cantidad, i.PrecioUnitario))
            .ToList();
        return _evaluadorPromociones.EvaluarCarritoAsync(_session.NegocioId ?? 0, items);
    }

    public async Task<Result<CobroPosResultadoDto>> CobrarAsync(
        string metodoPago,
        decimal descuentoGlobal,
        decimal? efectivoRecibido,
        string? referenciaExterna)
    {
        if (!_session.CajaId.HasValue || _session.CajaId.Value <= 0)
            return Result.Fail<CobroPosResultadoDto>(ErrorCodes.ValidationError, "No hay una estación de caja configurada.");

        var promos = await EvaluarPromocionesAsync();
        var subtotal = _cart.Items.Sum(i => i.Subtotal);
        var descPromo = Math.Min(promos.TotalDescuentoPromociones, Math.Max(0m, subtotal - descuentoGlobal));
        var total = Math.Max(0m, Math.Round(subtotal - descuentoGlobal - descPromo, 2, MidpointRounding.AwayFromZero));

        var esEfectivo = string.Equals(metodoPago, MetodosPagoConstants.Efectivo, StringComparison.OrdinalIgnoreCase);
        if (esEfectivo && (!efectivoRecibido.HasValue || efectivoRecibido.Value < total))
        {
            return Result.Fail<CobroPosResultadoDto>(
                ErrorCodes.ValidationError,
                $"El efectivo recibido ({(efectivoRecibido ?? 0m):C2}) es menor al total ({total:C2}).");
        }

        // Capturar snapshot de líneas para el ticket antes de limpiar el carrito
        var snapshotItems = _cart.Items
            .Select(i => (Nombre: i.NombreMostrar, i.Cantidad, i.PrecioUnitario, i.Subtotal))
            .ToList();

        var itemsReq = _cart.Items
            .Select(i => new ItemVentaRequestDto(
                i.CodigoProducto,
                i.Cantidad,
                i.PrecioUnitario,
                i.DescuentoRapidoItem,
                i.DescripcionPersonalizada))
            .ToList();

        var pagosReq = new List<PagoVentaRequestDto>
        {
            new(metodoPago, total, esEfectivo ? efectivoRecibido : null, referenciaExterna)
        };

        var req = new RegistrarVentaMostradorRequestDto(
            _session.NegocioId ?? 0,
            _session.SucursalId ?? 0,
            _session.CajaId.Value,
            _session.UsuarioId ?? 0,
            itemsReq,
            pagosReq,
            descuentoGlobal,
            EvaluarPromocionesAutomaticas: true);

        var res = await _ventaService.RegistrarVentaAsync(req);
        if (res.IsFailure)
            return Result.Fail<CobroPosResultadoDto>(res.ErrorCode!, res.ErrorMessage!);

        _cart.Clear();

        var venta = res.Value!;
        var pagado = esEfectivo ? (efectivoRecibido ?? venta.TotalPagado) : venta.TotalPagado;
        var etiquetaMetodo = TraducirMetodoPago(metodoPago);

        var printOutcome = await _ticketPrintService.ImprimirTicketVentaAsync(
            venta,
            snapshotItems,
            pagado,
            venta.CambioTotal,
            esEfectivo,
            etiquetaMetodo,
            esImpresionAutomatica: true,
            abrirCajonSiEfectivo: true);

        return Result.Ok(new CobroPosResultadoDto(
            venta,
            printOutcome.TicketImpreso,
            printOutcome.AvisoImpresion,
            snapshotItems,
            pagado,
            esEfectivo,
            etiquetaMetodo));
    }

    public async Task<Result> ReimprimirTicketAsync(CobroPosResultadoDto cobro)
    {
        var outcome = await _ticketPrintService.ImprimirTicketVentaAsync(
            cobro.Venta,
            cobro.SnapshotItems,
            cobro.Pagado,
            cobro.Venta.CambioTotal,
            cobro.EsPagoEfectivo,
            cobro.MetodoPagoEtiqueta,
            esImpresionAutomatica: false,
            abrirCajonSiEfectivo: false);

        return outcome.TicketImpreso
            ? Result.Ok()
            : Result.Fail(ErrorCodes.PrinterUnavailable, outcome.AvisoImpresion ?? "No se pudo reimprimir el ticket.");
    }

    public static string TraducirMetodoPago(string? metodo) =>
        metodo?.Trim().ToUpperInvariant() switch
        {
            MetodosPagoConstants.Efectivo => "Efectivo",
            MetodosPagoConstants.TarjetaMercadoPago => "Mercado Pago Point",
            MetodosPagoConstants.Transferencia => "Transferencia",
            _ => metodo ?? "Pago"
        };
}
