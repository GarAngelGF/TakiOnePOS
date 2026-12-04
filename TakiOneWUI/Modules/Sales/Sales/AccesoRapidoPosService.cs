using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Sales.Sales;

/// <summary>
/// Administra los botones de la cuadrícula de accesos rápidos del POS ([pos].[AccesosRapidosPos]):
/// productos frecuentes, departamentos visuales y botón de Venta Rápida / Monto Libre.
/// </summary>
public sealed class AccesoRapidoPosService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;

    public AccesoRapidoPosService(IDbContextFactory<TakiOneDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    /// <summary>
    /// Nivel raíz de Accesos Rápidos del POS: únicamente departamentos principales activos
    /// ordenados alfabéticamente por Nombre (sin productos sueltos).
    /// </summary>
    public static IReadOnlyList<DepartamentoDto> ObtenerDepartamentosRaizOrdenados(
        IEnumerable<DepartamentoDto> departamentos) =>
        departamentos
            .Where(d => d.Activo && !d.EsSubdepartamento)
            .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>
    /// Subdepartamentos activos hijos de un departamento ordenados alfabéticamente por Nombre.
    /// </summary>
    public static IReadOnlyList<DepartamentoDto> ObtenerSubdepartamentosOrdenados(
        IEnumerable<DepartamentoDto> departamentos,
        int departamentoPadreId) =>
        departamentos
            .Where(d => d.Activo && d.DepartamentoPadreId == departamentoPadreId)
            .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>
    /// Productos activos pertenecientes directamente a un departamento/subdepartamento,
    /// ordenados alfabéticamente por Nombre (excluye producto de sistema GENERAL).
    /// </summary>
    public static IReadOnlyList<ProductoDto> ObtenerProductosDirectosOrdenados(
        IEnumerable<ProductoDto> productos,
        int departamentoId) =>
        productos
            .Where(p => p.Activo
                && p.DepartamentoId == departamentoId
                && !string.Equals(p.CodigoProducto, ProductoSistemaConstants.CodigoGeneral, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public async Task<Result<IReadOnlyList<AccesoRapidoPosDto>>> ListarPorSucursalAsync(
        int sucursalId,
        bool incluirInactivos = false,
        CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var query = db.AccesosRapidosPos
            .AsNoTracking()
            .Include(a => a.CodigoProductoNavigation)
            .Include(a => a.Departamento)
            .Where(a => a.SucursalId == sucursalId);

        if (!incluirInactivos)
            query = query.Where(a => a.Activo);

        var rows = await query
            .OrderBy(a => a.PosicionOrden)
            .ThenBy(a => a.AccesoRapidoId)
            .Select(a => new AccesoRapidoPosDto(
                a.AccesoRapidoId,
                a.SucursalId,
                a.TipoAcceso,
                a.CodigoProducto,
                a.DepartamentoId,
                a.EtiquetaCorta,
                a.ColorTarjetaHex,
                a.PosicionOrden,
                a.Activo,
                a.CodigoProductoNavigation != null
                    ? a.CodigoProductoNavigation.ImagenRuta
                    : (a.Departamento != null ? a.Departamento.ImagenRuta : null),
                a.CodigoProductoNavigation != null ? a.CodigoProductoNavigation.PrecioVenta : null,
                a.CodigoProductoNavigation != null && a.CodigoProductoNavigation.PermiteVentaPorMonto))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok<IReadOnlyList<AccesoRapidoPosDto>>(rows);
    }

    public async Task<Result<AccesoRapidoPosDto>> GuardarAsync(
        GuardarAccesoRapidoRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var tipo = request.TipoAcceso?.Trim().ToUpperInvariant() ?? string.Empty;
        if (tipo is not (EstadosConstants.TipoAccesoRapido.Producto
            or EstadosConstants.TipoAccesoRapido.Departamento
            or EstadosConstants.TipoAccesoRapido.VentaRapida))
        {
            return Result.Fail<AccesoRapidoPosDto>(ErrorCodes.ValidationError, "TipoAcceso debe ser PRODUCTO, DEPARTAMENTO o VENTA_RAPIDA.");
        }

        if (string.IsNullOrWhiteSpace(request.EtiquetaCorta))
            return Result.Fail<AccesoRapidoPosDto>(ErrorCodes.ValidationError, "La etiqueta corta es obligatoria.");

        var codigo = tipo == EstadosConstants.TipoAccesoRapido.Producto ? request.CodigoProducto?.Trim() : null;
        int? deptoId = tipo == EstadosConstants.TipoAccesoRapido.Departamento ? request.DepartamentoId : null;

        if (tipo == EstadosConstants.TipoAccesoRapido.Producto && string.IsNullOrWhiteSpace(codigo))
            return Result.Fail<AccesoRapidoPosDto>(ErrorCodes.ValidationError, "Indica el código de producto.");

        if (tipo == EstadosConstants.TipoAccesoRapido.Departamento && (!deptoId.HasValue || deptoId.Value <= 0))
            return Result.Fail<AccesoRapidoPosDto>(ErrorCodes.ValidationError, "Indica el departamento.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        AccesosRapidosPos entity;
        if (!request.AccesoRapidoId.HasValue || request.AccesoRapidoId.Value <= 0)
        {
            entity = new AccesosRapidosPos { SucursalId = request.SucursalId };
            db.AccesosRapidosPos.Add(entity);
        }
        else
        {
            var existing = await db.AccesosRapidosPos
                .FirstOrDefaultAsync(a => a.AccesoRapidoId == request.AccesoRapidoId.Value && a.SucursalId == request.SucursalId, cancellationToken)
                .ConfigureAwait(false);
            if (existing is null)
                return Result.Fail<AccesoRapidoPosDto>(ErrorCodes.NotFound, "Acceso rápido no encontrado.");
            entity = existing;
        }

        entity.TipoAcceso = tipo;
        entity.CodigoProducto = codigo;
        entity.DepartamentoId = deptoId;
        entity.EtiquetaCorta = request.EtiquetaCorta.Trim().Length > 40 ? request.EtiquetaCorta.Trim()[..40] : request.EtiquetaCorta.Trim();
        entity.ColorTarjetaHex = DepartamentoService.NormalizarHex(request.ColorTarjetaHex, "#EFF6FF");
        entity.PosicionOrden = request.PosicionOrden;
        entity.Activo = request.Activo;

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Ok(new AccesoRapidoPosDto(
            entity.AccesoRapidoId,
            entity.SucursalId,
            entity.TipoAcceso,
            entity.CodigoProducto,
            entity.DepartamentoId,
            entity.EtiquetaCorta,
            entity.ColorTarjetaHex,
            entity.PosicionOrden,
            entity.Activo));
    }

    public async Task<Result> EliminarAsync(int sucursalId, int accesoRapidoId, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await db.AccesosRapidosPos
            .FirstOrDefaultAsync(a => a.AccesoRapidoId == accesoRapidoId && a.SucursalId == sucursalId, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
            return Result.Fail(ErrorCodes.NotFound, "Acceso rápido no encontrado.");

        entity.Activo = false;
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Ok();
    }
}
