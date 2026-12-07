using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Inventory.Calculators;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Shared.Abstractions;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Inventory.Services;

/// <summary>
/// Mantenimiento de catálogo de productos tangibles (controlan stock) e intangibles/servicios
/// (no requieren stock inicial ni validación de existencias), con autogeneración de código de barras.
/// </summary>
public sealed class ProductoService
{
    private static readonly HashSet<string> TiposCodigoValidos = new(StringComparer.OrdinalIgnoreCase)
    {
        "EAN13", "CODE128", "UPC", "INTERNO"
    };

    private static readonly HashSet<string> UnidadesValidas = new(StringComparer.OrdinalIgnoreCase)
    {
        "PZA", "KG", "LT", "MT", "CAJA", "SRV"
    };

    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly IBarcodeGeneratorService _barcodeGenerator;

    public ProductoService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        IBarcodeGeneratorService barcodeGenerator)
    {
        _dbFactory = dbFactory;
        _barcodeGenerator = barcodeGenerator;
    }

    public static string NormalizarUnidadMedida(string? unidadRaw, bool esServicio = false)
    {
        if (string.IsNullOrWhiteSpace(unidadRaw))
            return esServicio ? "SRV" : "PZA";

        var norm = unidadRaw.Trim().ToUpperInvariant();
        return norm switch
        {
            "PZA" or "PZ" or "PIEZA" or "PIEZAS" or "UNI" or "UNIDAD" or "UNIDADES" or "EA" or "PCS" => "PZA",
            "KG" or "KGS" or "KILO" or "KILOS" or "KILOGRAMO" or "KILOGRAMOS" => "KG",
            "LT" or "L" or "LTS" or "LITRO" or "LITROS" => "LT",
            "MT" or "M" or "MTS" or "METRO" or "METROS" => "MT",
            "CAJA" or "CAJAS" or "CJ" or "BOX" => "CAJA",
            "SRV" or "SERVICIO" or "SERVICIOS" => "SRV",
            _ => norm
        };
    }

    public async Task<Result<IReadOnlyList<ProductoDto>>> BuscarAsync(
        int negocioId,
        int sucursalId,
        string? termino = null,
        int? departamentoId = null,
        bool incluirInactivos = false,
        bool incluirSubdepartamentos = true,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.Productos
            .AsNoTracking()
            .Include(p => p.Departamento)
            .Where(p => p.NegocioId == negocioId);

        if (!incluirInactivos)
            query = query.Where(p => p.Activo);

        if (departamentoId.HasValue)
        {
            if (incluirSubdepartamentos)
            {
                var subIds = await db.Departamentos
                    .AsNoTracking()
                    .Where(d => d.NegocioId == negocioId && d.DepartamentoPadreId == departamentoId.Value)
                    .Select(d => d.DepartamentoId)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

                if (subIds.Count > 0)
                {
                    subIds.Add(departamentoId.Value);
                    query = query.Where(p => subIds.Contains(p.DepartamentoId));
                }
                else
                {
                    query = query.Where(p => p.DepartamentoId == departamentoId.Value);
                }
            }
            else
            {
                query = query.Where(p => p.DepartamentoId == departamentoId.Value);
            }
        }

        if (!string.IsNullOrWhiteSpace(termino))
        {
            var term = termino.Trim();
            query = query.Where(p => p.CodigoProducto.Contains(term) || p.Nombre.Contains(term));
        }

        var productos = await query
            .OrderBy(p => p.Nombre)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var codigos = productos.Select(p => p.CodigoProducto).ToList();
        var inventarios = await db.InventarioSucursal
            .AsNoTracking()
            .Where(i => i.SucursalId == sucursalId && codigos.Contains(i.CodigoProducto))
            .ToDictionaryAsync(i => i.CodigoProducto, cancellationToken)
            .ConfigureAwait(false);

        var resultado = productos.Select(p =>
        {
            inventarios.TryGetValue(p.CodigoProducto, out var inv);
            var actual = inv?.StockActual ?? 0m;
            var reservado = inv?.StockReservado ?? 0m;
            var disponible = inv?.StockDisponible ?? (actual - reservado);

            return new ProductoDto(
                p.CodigoProducto,
                p.NegocioId,
                p.DepartamentoId,
                p.Departamento.Nombre,
                p.Nombre,
                p.Descripcion,
                p.TipoCodigoBarras,
                p.CodigoAutogenerado,
                p.EsServicio,
                p.ControlaStock,
                p.UnidadMedida,
                p.CostoCompra,
                p.PrecioVenta,
                inv?.PrecioVentaSucursal,
                actual,
                reservado,
                disponible,
                inv?.StockMinimo ?? 0m,
                p.Activo,
                p.ImagenRuta,
                p.ColorTarjetaHex,
                p.PermiteVentaPorMonto);
        }).ToList();

        return Result.Ok<IReadOnlyList<ProductoDto>>(resultado);
    }

    public async Task<Result<ProductoDto>> ObtenerPorCodigoAsync(
        int sucursalId,
        string codigoProducto,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(codigoProducto))
            return Result.Fail<ProductoDto>(ErrorCodes.ValidationError, "Código de producto requerido.");

        var codigo = codigoProducto.Trim();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var p = await db.Productos
            .AsNoTracking()
            .Include(x => x.Departamento)
            .FirstOrDefaultAsync(x => x.CodigoProducto == codigo, cancellationToken)
            .ConfigureAwait(false);

        if (p is null)
            return Result.Fail<ProductoDto>(ErrorCodes.NotFound, $"No existe el producto con código '{codigo}'.");

        var inv = await db.InventarioSucursal
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.SucursalId == sucursalId && i.CodigoProducto == codigo, cancellationToken)
            .ConfigureAwait(false);

        var actual = inv?.StockActual ?? 0m;
        var reservado = inv?.StockReservado ?? 0m;
        return Result.Ok(new ProductoDto(
            p.CodigoProducto,
            p.NegocioId,
            p.DepartamentoId,
            p.Departamento.Nombre,
            p.Nombre,
            p.Descripcion,
            p.TipoCodigoBarras,
            p.CodigoAutogenerado,
            p.EsServicio,
            p.ControlaStock,
            p.UnidadMedida,
            p.CostoCompra,
            p.PrecioVenta,
            inv?.PrecioVentaSucursal,
            actual,
            reservado,
            inv?.StockDisponible ?? (actual - reservado),
            inv?.StockMinimo ?? 0m,
            p.Activo,
            p.ImagenRuta,
            p.ColorTarjetaHex,
            p.PermiteVentaPorMonto));
    }

    public async Task<Result<ProductoDto>> GuardarAsync(
        GuardarProductoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Nombre) || request.Nombre.Trim().Length < 2)
            return Result.Fail<ProductoDto>(ErrorCodes.ValidationError, "El nombre del producto es obligatorio.");

        if (request.CostoCompra < 0m || request.PrecioVenta < 0m)
            return Result.Fail<ProductoDto>(ErrorCodes.ValidationError, "Costo y precio de venta no pueden ser negativos.");

        if (request.PrecioVentaSucursal.HasValue && request.PrecioVentaSucursal.Value < 0m)
            return Result.Fail<ProductoDto>(ErrorCodes.ValidationError, "El precio por sucursal no puede ser negativo.");

        var tipoCodigo = string.IsNullOrWhiteSpace(request.TipoCodigoBarras)
            ? "EAN13"
            : request.TipoCodigoBarras.Trim().ToUpperInvariant();

        if (!TiposCodigoValidos.Contains(tipoCodigo))
            return Result.Fail<ProductoDto>(ErrorCodes.ValidationError, "Tipo de código de barras inválido.");

        var unidad = NormalizarUnidadMedida(request.UnidadMedida, request.EsServicio);

        if (!UnidadesValidas.Contains(unidad))
            return Result.Fail<ProductoDto>(ErrorCodes.ValidationError, "Unidad de medida inválida.");

        // Regla SQL CK_Productos_ServicioSinStock: los servicios nunca controlan stock
        var controlaStock = !request.EsServicio && request.ControlaStock;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var modoRedondeo = await db.Negocios
            .AsNoTracking()
            .Where(n => n.NegocioId == request.NegocioId)
            .Select(n => n.ModoRedondeoPrecio)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false) ?? EstadosConstants.ModoRedondeoPrecio.SinRedondeo;

        var precioVentaFinal = CalculadoraMargenService.AplicarRedondeoPrecio(request.PrecioVenta, modoRedondeo);
        var precioSucursalFinal = request.PrecioVentaSucursal.HasValue
            ? CalculadoraMargenService.AplicarRedondeoPrecio(request.PrecioVentaSucursal.Value, modoRedondeo)
            : (decimal?)null;

        var depto = await db.Departamentos
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DepartamentoId == request.DepartamentoId && d.NegocioId == request.NegocioId, cancellationToken)
            .ConfigureAwait(false);

        if (depto is null)
            return Result.Fail<ProductoDto>(ErrorCodes.NotFound, "Departamento no encontrado.");

        var autogenerado = string.IsNullOrWhiteSpace(request.CodigoProducto);
        var codigo = autogenerado
            ? (tipoCodigo == "CODE128" ? _barcodeGenerator.GenerarCodigoCode128() : _barcodeGenerator.GenerarCodigoEan13())
            : request.CodigoProducto!.Trim();

        if (codigo.Contains(' '))
            return Result.Fail<ProductoDto>(ErrorCodes.ValidationError, "El código de producto no puede contener espacios.");

        var ahora = DateTime.UtcNow;
        var existing = await db.Productos
            .FirstOrDefaultAsync(p => p.CodigoProducto == codigo, cancellationToken)
            .ConfigureAwait(false);

        var esNuevo = existing is null;
        var entity = existing ?? new Productos
        {
            CodigoProducto = codigo,
            SyncId = Guid.NewGuid(),
            NegocioId = request.NegocioId,
            CodigoAutogenerado = autogenerado,
            FechaCreacionUtc = ahora
        };

        entity.DepartamentoId = request.DepartamentoId;
        entity.Nombre = request.Nombre.Trim();
        entity.Descripcion = string.IsNullOrWhiteSpace(request.Descripcion) ? null : request.Descripcion.Trim();
        entity.TipoCodigoBarras = tipoCodigo;
        entity.EsServicio = request.EsServicio;
        entity.ControlaStock = controlaStock;
        entity.UnidadMedida = unidad;
        entity.CostoCompra = Math.Round(request.CostoCompra, 2, MidpointRounding.AwayFromZero);
        entity.PrecioVenta = precioVentaFinal;
        entity.ImagenRuta = string.IsNullOrWhiteSpace(request.ImagenRuta) ? null : request.ImagenRuta.Trim();
        entity.ColorTarjetaHex = DepartamentoService.NormalizarHex(request.ColorTarjetaHex, "#F8FAFC");
        entity.PermiteVentaPorMonto = request.PermiteVentaPorMonto;
        entity.Activo = request.Activo;
        entity.FechaActualizacionUtc = ahora;

        if (esNuevo)
            db.Productos.Add(entity);

        // Si es producto tangible, inicializar/actualizar registro en InventarioSucursal
        InventarioSucursal? inv = null;
        if (controlaStock)
        {
            if (request.StockInicial < 0m || request.StockMinimo < 0m)
                return Result.Fail<ProductoDto>(ErrorCodes.ValidationError, "El stock inicial y mínimo no pueden ser negativos.");

            inv = await db.InventarioSucursal
                .FirstOrDefaultAsync(i => i.SucursalId == request.SucursalId && i.CodigoProducto == codigo, cancellationToken)
                .ConfigureAwait(false);

            if (inv is null)
            {
                inv = new InventarioSucursal
                {
                    SucursalId = request.SucursalId,
                    CodigoProducto = codigo,
                    StockActual = request.StockInicial,
                    StockReservado = 0m,
                    StockMinimo = request.StockMinimo,
                    PrecioVentaSucursal = precioSucursalFinal,
                    FechaActualizacionUtc = ahora
                };
                db.InventarioSucursal.Add(inv);

                if (request.StockInicial > 0m && request.UsuarioId.HasValue)
                {
                    db.KardexInventario.Add(new KardexInventario
                    {
                        SucursalId = request.SucursalId,
                        CodigoProducto = codigo,
                        UsuarioId = request.UsuarioId.Value,
                        TipoMovimiento = "STOCK_INICIAL",
                        Cantidad = request.StockInicial,
                        StockActualPrevio = 0m,
                        StockActualPosterior = request.StockInicial,
                        StockReservadoPrevio = 0m,
                        StockReservadoPosterior = 0m,
                        ReferenciaTipo = "AJUSTE_MANUAL",
                        Motivo = "Carga inicial de catálogo",
                        FechaHoraUtc = ahora
                    });
                }
            }
            else
            {
                inv.StockMinimo = request.StockMinimo;
                inv.PrecioVentaSucursal = precioSucursalFinal;
                inv.FechaActualizacionUtc = ahora;
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var stockActual = inv?.StockActual ?? 0m;
        var stockReservado = inv?.StockReservado ?? 0m;

        return Result.Ok(new ProductoDto(
            entity.CodigoProducto,
            entity.NegocioId,
            entity.DepartamentoId,
            depto.Nombre,
            entity.Nombre,
            entity.Descripcion,
            entity.TipoCodigoBarras,
            entity.CodigoAutogenerado,
            entity.EsServicio,
            entity.ControlaStock,
            entity.UnidadMedida,
            entity.CostoCompra,
            entity.PrecioVenta,
            inv?.PrecioVentaSucursal,
            stockActual,
            stockReservado,
            stockActual - stockReservado,
            inv?.StockMinimo ?? 0m,
            entity.Activo,
            entity.ImagenRuta,
            entity.ColorTarjetaHex,
            entity.PermiteVentaPorMonto));
    }

    public async Task<Result> DesactivarAsync(
        int negocioId,
        string codigoProducto,
        CancellationToken cancellationToken = default)
    {
        if (negocioId <= 0 || string.IsNullOrWhiteSpace(codigoProducto))
            return Result.Fail(ErrorCodes.ValidationError, "Negocio o código de producto inválido.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var entity = await db.Productos
            .FirstOrDefaultAsync(p => p.NegocioId == negocioId && p.CodigoProducto == codigoProducto, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
            return Result.Fail(ErrorCodes.NotFound, "Producto no encontrado.");

        entity.Activo = false;
        entity.FechaActualizacionUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }

    public async Task<Result<Productos>> AsegurarProductoGeneralAsync(
        int negocioId,
        CancellationToken cancellationToken = default)
    {
        if (negocioId <= 0)
            return Result.Fail<Productos>(ErrorCodes.ValidationError, "Negocio inválido.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var prod = await AsegurarProductoGeneralEnContextoAsync(db, negocioId, cancellationToken).ConfigureAwait(false);
        return Result.Ok(prod);
    }

    public static async Task<Productos> AsegurarProductoGeneralEnContextoAsync(
        TakiOneDbContext db,
        int negocioId,
        CancellationToken cancellationToken = default)
    {
        var existente = await db.Productos
            .FirstOrDefaultAsync(p => p.CodigoProducto == ProductoSistemaConstants.CodigoGeneral, cancellationToken)
            .ConfigureAwait(false);

        if (existente is not null)
        {
            if (!existente.Activo)
            {
                existente.Activo = true;
                existente.FechaActualizacionUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            return existente;
        }

        var deptoGeneral = await DepartamentoService
            .AsegurarDepartamentoGeneralEnContextoAsync(db, negocioId, cancellationToken)
            .ConfigureAwait(false);

        var ahora = DateTime.UtcNow;
        var general = new Productos
        {
            CodigoProducto = ProductoSistemaConstants.CodigoGeneral,
            SyncId = Guid.NewGuid(),
            NegocioId = negocioId,
            DepartamentoId = deptoGeneral.DepartamentoId,
            Nombre = ProductoSistemaConstants.NombreProductoGeneral,
            Descripcion = "Cargo rápido o artículo no registrado desde calculadora / POS",
            TipoCodigoBarras = "INTERNO",
            CodigoAutogenerado = false,
            EsServicio = true,
            ControlaStock = false,
            UnidadMedida = "SRV",
            CostoCompra = 0m,
            PrecioVenta = 0m,
            ColorTarjetaHex = "#F1F5F9",
            PermiteVentaPorMonto = true,
            Activo = true,
            FechaCreacionUtc = ahora,
            FechaActualizacionUtc = ahora
        };

        db.Productos.Add(general);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return general;
    }
}
