using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Context;
using TakiOneWUI.Data.Generated.Entities;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Modules.Auth.Security;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Modules.Auth.Services;

/// <summary>
/// Asistente de configuración inicial (First-Time Setup): registra el negocio, sucursal matriz,
/// caja local, administrador principal (correo/contraseña + PIN), usuario extra opcional y
/// categorías base del flujo de efectivo.
/// </summary>
public sealed class SetupInicialService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ISessionContext _sessionContext;

    public SetupInicialService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        IPasswordHasher passwordHasher,
        ISessionContext sessionContext)
    {
        _dbFactory = dbFactory;
        _passwordHasher = passwordHasher;
        _sessionContext = sessionContext;
    }

    public async Task<Result<SetupEstadoDto>> ObtenerEstadoInicialAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var negocio = await db.Negocios
            .AsNoTracking()
            .Where(n => n.Activo && n.ConfiguracionInicialCompleta)
            .OrderBy(n => n.NegocioId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (negocio is null)
        {
            return Result.Ok(new SetupEstadoDto(
                RequiereConfiguracionInicial: true,
                NegocioId: null,
                NombreComercial: null,
                SucursalDefaultId: null,
                NombreSucursalDefault: null,
                CajaDefaultId: null,
                NombreCajaDefault: null,
                TotalUsuariosActivos: 0));
        }

        var sucursal = await db.Sucursales
            .AsNoTracking()
            .Where(s => s.NegocioId == negocio.NegocioId && s.Activo)
            .OrderBy(s => s.SucursalId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        Cajas? caja = null;
        if (sucursal is not null)
        {
            var machineName = Environment.MachineName;
            caja = await db.Cajas
                .AsNoTracking()
                .Where(c => c.SucursalId == sucursal.SucursalId && c.Activo)
                .OrderByDescending(c => c.NombreEquipoWindows == machineName)
                .ThenBy(c => c.CajaId)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        var totalUsuarios = await db.Usuarios
            .AsNoTracking()
            .CountAsync(u => u.NegocioId == negocio.NegocioId && u.Activo, cancellationToken)
            .ConfigureAwait(false);

        return Result.Ok(new SetupEstadoDto(
            RequiereConfiguracionInicial: false,
            NegocioId: negocio.NegocioId,
            NombreComercial: negocio.NombreComercial,
            SucursalDefaultId: sucursal?.SucursalId,
            NombreSucursalDefault: sucursal?.Nombre,
            CajaDefaultId: caja?.CajaId,
            NombreCajaDefault: caja?.NombreCaja,
            TotalUsuariosActivos: totalUsuarios));
    }

    public async Task<Result<SetupInicialResultadoDto>> EjecutarSetupInicialAsync(
        SetupInicialDto request,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidarSolicitud(request);
        if (validation.IsFailure)
            return Result.Fail<SetupInicialResultadoDto>(validation.ErrorCode!, validation.ErrorMessage!);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var yaConfigurado = await db.Negocios
            .AsNoTracking()
            .AnyAsync(n => n.ConfiguracionInicialCompleta && n.Activo, cancellationToken)
            .ConfigureAwait(false);

        if (yaConfigurado)
        {
            return Result.Fail<SetupInicialResultadoDto>(
                ErrorCodes.SetupAlreadyCompleted,
                "La configuración inicial ya fue completada. Inicia sesión con tu cuenta de administrador o PIN.");
        }

        var adminCorreoNormalizado = request.AdminCorreo.Trim().ToLowerInvariant();
        if (await db.Usuarios.AnyAsync(u => u.Correo == adminCorreoNormalizado, cancellationToken).ConfigureAwait(false))
        {
            return Result.Fail<SetupInicialResultadoDto>(
                ErrorCodes.Conflict,
                "Ya existe un usuario registrado con ese correo electrónico.");
        }

        if (request.UsuarioExtra is not null && !string.IsNullOrWhiteSpace(request.UsuarioExtra.Correo))
        {
            var extraCorreo = request.UsuarioExtra.Correo.Trim().ToLowerInvariant();
            if (string.Equals(extraCorreo, adminCorreoNormalizado, StringComparison.OrdinalIgnoreCase))
            {
                return Result.Fail<SetupInicialResultadoDto>(
                    ErrorCodes.Conflict,
                    "El correo del usuario adicional no puede ser igual al del administrador principal.");
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await AsegurarCatalogosBaseAsync(db, cancellationToken).ConfigureAwait(false);

            var ahora = DateTime.UtcNow;

            var negocio = new Negocios
            {
                SyncId = Guid.NewGuid(),
                NombreComercial = request.NombreComercial.Trim(),
                Giro = request.Giro.Trim(),
                Rfc = string.IsNullOrWhiteSpace(request.Rfc) ? null : request.Rfc.Trim().ToUpperInvariant(),
                MargenGananciaDefault = request.MargenGananciaDefault,
                ConfiguracionInicialCompleta = true,
                Activo = true,
                FechaCreacionUtc = ahora,
                FechaActualizacionUtc = ahora
            };
            db.Negocios.Add(negocio);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            var sucursal = new Sucursales
            {
                SyncId = Guid.NewGuid(),
                NegocioId = negocio.NegocioId,
                CodigoSucursal = string.IsNullOrWhiteSpace(request.CodigoSucursal) ? "MATRIZ" : request.CodigoSucursal.Trim().ToUpperInvariant(),
                Nombre = string.IsNullOrWhiteSpace(request.NombreSucursal) ? "Sucursal Principal" : request.NombreSucursal.Trim(),
                Direccion = string.IsNullOrWhiteSpace(request.DireccionSucursal) ? null : request.DireccionSucursal.Trim(),
                Telefono = string.IsNullOrWhiteSpace(request.TelefonoSucursal) ? null : request.TelefonoSucursal.Trim(),
                MensajeTicketPie = string.IsNullOrWhiteSpace(request.MensajeTicketPie) ? null : request.MensajeTicketPie.Trim(),
                Activo = true,
                FechaCreacionUtc = ahora,
                FechaActualizacionUtc = ahora
            };
            db.Sucursales.Add(sucursal);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            var caja = new Cajas
            {
                SyncId = Guid.NewGuid(),
                SucursalId = sucursal.SucursalId,
                NombreCaja = string.IsNullOrWhiteSpace(request.NombreCaja) ? "Caja Principal" : request.NombreCaja.Trim(),
                NombreEquipoWindows = Environment.MachineName,
                ImpresoraNombre = string.IsNullOrWhiteSpace(request.ImpresoraNombre) ? null : request.ImpresoraNombre.Trim(),
                ImpresoraModo = string.IsNullOrWhiteSpace(request.ImpresoraModo) ? "SPOOLER" : request.ImpresoraModo.Trim().ToUpperInvariant(),
                AnchoPapelMm = request.AnchoPapelMm is 58 or 80 ? request.AnchoPapelMm : (short)80,
                ComandoAbrirCajonHex = "1B700019FA",
                ImprimirTicketAutomatico = true,
                TecladoVirtualModo = EstadosConstants.TecladoVirtual.Completo,
                MostrarPadNumericoPos = true,
                MostrarCuadriculaRapidaPos = true,
                ColumnasCuadriculaPos = 4,
                Activo = true
            };
            db.Cajas.Add(caja);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            var adminPrincipal = new Usuarios
            {
                SyncId = Guid.NewGuid(),
                NegocioId = negocio.NegocioId,
                SucursalId = sucursal.SucursalId,
                RolCodigo = RolesConstants.Admin,
                NombreMostrar = request.AdminNombreMostrar.Trim(),
                Correo = adminCorreoNormalizado,
                PasswordHash = _passwordHasher.HashPassword(request.AdminPassword),
                PinHash = _passwordHasher.HashPin(request.AdminPin),
                PinLongitud = (byte)request.AdminPin.Length,
                EsAdministradorPrincipal = true,
                ColorTarjetaHex = _passwordHasher.IsValidHexColor(request.AdminColorTarjetaHex)
                    ? request.AdminColorTarjetaHex.Trim().ToUpperInvariant()
                    : "#2563EB",
                Activo = true,
                UltimoAccesoUtc = ahora,
                FechaCreacionUtc = ahora,
                FechaActualizacionUtc = ahora
            };
            db.Usuarios.Add(adminPrincipal);

            Usuarios? usuarioExtraEntity = null;
            if (request.UsuarioExtra is not null)
            {
                var rolExtra = request.UsuarioExtra.RolCodigo.Trim().ToUpperInvariant();
                var correoExtra = string.IsNullOrWhiteSpace(request.UsuarioExtra.Correo)
                    ? null
                    : request.UsuarioExtra.Correo.Trim().ToLowerInvariant();

                usuarioExtraEntity = new Usuarios
                {
                    SyncId = Guid.NewGuid(),
                    NegocioId = negocio.NegocioId,
                    SucursalId = sucursal.SucursalId,
                    RolCodigo = rolExtra,
                    NombreMostrar = request.UsuarioExtra.NombreMostrar.Trim(),
                    Correo = correoExtra,
                    PasswordHash = string.IsNullOrWhiteSpace(request.UsuarioExtra.Password)
                        ? null
                        : _passwordHasher.HashPassword(request.UsuarioExtra.Password),
                    PinHash = _passwordHasher.HashPin(request.UsuarioExtra.Pin),
                    PinLongitud = (byte)request.UsuarioExtra.Pin.Length,
                    EsAdministradorPrincipal = false,
                    ColorTarjetaHex = _passwordHasher.IsValidHexColor(request.UsuarioExtra.ColorTarjetaHex)
                        ? request.UsuarioExtra.ColorTarjetaHex.Trim().ToUpperInvariant()
                        : "#10B981",
                    Activo = true,
                    FechaCreacionUtc = ahora,
                    FechaActualizacionUtc = ahora
                };
                db.Usuarios.Add(usuarioExtraEntity);
            }

            // Categorías precargadas del flujo de efectivo (Naturaleza fija + Catálogo personalizable)
            AgregarCategoriasBaseFlujoEfectivo(db, negocio.NegocioId, ahora);

            // Departamento 'General' y producto de sistema 'GENERAL' para cargos rápidos
            await ProductoService.AsegurarProductoGeneralEnContextoAsync(db, negocio.NegocioId, cancellationToken).ConfigureAwait(false);

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);

            _sessionContext.SetTerminalContext(
                negocio.NegocioId,
                negocio.NombreComercial,
                sucursal.SucursalId,
                sucursal.Nombre,
                caja.CajaId,
                caja.NombreCaja);

            _sessionContext.SetTouchLayoutConfig(
                caja.TecladoVirtualModo,
                caja.MostrarPadNumericoPos,
                caja.MostrarCuadriculaRapidaPos,
                caja.ColumnasCuadriculaPos);

            _sessionContext.SetNegocioPoliticas(
                negocio.PermitirAperturaCajonSinVenta,
                negocio.ModoRedondeoPrecio);

            _sessionContext.SetUsuario(
                adminPrincipal.UsuarioId,
                adminPrincipal.NombreMostrar,
                adminPrincipal.RolCodigo,
                adminPrincipal.EsAdministradorPrincipal);

            return Result.Ok(new SetupInicialResultadoDto(
                negocio.NegocioId,
                sucursal.SucursalId,
                caja.CajaId,
                adminPrincipal.UsuarioId,
                usuarioExtraEntity?.UsuarioId));
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Fail<SetupInicialResultadoDto>(
                ErrorCodes.UnexpectedError,
                $"No se pudo completar la configuración inicial: {ex.Message}");
        }
    }

    private Result ValidarSolicitud(SetupInicialDto request)
    {
        if (string.IsNullOrWhiteSpace(request.NombreComercial) || request.NombreComercial.Trim().Length < 2)
            return Result.Fail(ErrorCodes.ValidationError, "El nombre comercial del negocio debe tener al menos 2 caracteres.");

        if (string.IsNullOrWhiteSpace(request.Giro) || request.Giro.Trim().Length < 2)
            return Result.Fail(ErrorCodes.ValidationError, "El giro del negocio es obligatorio.");

        if (!string.IsNullOrWhiteSpace(request.Rfc) && request.Rfc.Trim().Length is not (12 or 13))
            return Result.Fail(ErrorCodes.ValidationError, "El RFC debe tener 12 o 13 caracteres.");

        if (request.MargenGananciaDefault < 0m || request.MargenGananciaDefault > 1000m)
            return Result.Fail(ErrorCodes.ValidationError, "El margen de ganancia predeterminado debe estar entre 0% y 1000%.");

        if (string.IsNullOrWhiteSpace(request.AdminNombreMostrar) || request.AdminNombreMostrar.Trim().Length < 2)
            return Result.Fail(ErrorCodes.ValidationError, "El nombre del administrador principal es obligatorio.");

        if (!_passwordHasher.IsValidEmail(request.AdminCorreo))
            return Result.Fail(ErrorCodes.ValidationError, "Ingresa un correo electrónico válido para el administrador principal.");

        if (!_passwordHasher.IsValidPasswordStrength(request.AdminPassword))
            return Result.Fail(ErrorCodes.ValidationError, "La contraseña del administrador debe tener al menos 8 caracteres, incluyendo letras y números.");

        if (!_passwordHasher.IsValidPinFormat(request.AdminPin))
            return Result.Fail(ErrorCodes.ValidationError, "El PIN del administrador debe contener entre 4 y 8 dígitos numéricos.");

        if (request.AnchoPapelMm is not (58 or 80))
            return Result.Fail(ErrorCodes.ValidationError, "El ancho de papel de la impresora térmica debe ser 58 mm u 80 mm.");

        if (request.UsuarioExtra is not null)
        {
            var extra = request.UsuarioExtra;
            if (string.IsNullOrWhiteSpace(extra.NombreMostrar) || extra.NombreMostrar.Trim().Length < 2)
                return Result.Fail(ErrorCodes.ValidationError, "El nombre del usuario adicional es obligatorio.");

            var rol = extra.RolCodigo?.Trim().ToUpperInvariant();
            if (rol is not (RolesConstants.Admin or RolesConstants.Vendedor))
                return Result.Fail(ErrorCodes.ValidationError, "El rol del usuario adicional debe ser ADMIN o VENDEDOR.");

            if (!_passwordHasher.IsValidPinFormat(extra.Pin))
                return Result.Fail(ErrorCodes.ValidationError, "El PIN del usuario adicional debe contener entre 4 y 8 dígitos numéricos.");

            if (rol == RolesConstants.Admin)
            {
                if (!_passwordHasher.IsValidEmail(extra.Correo))
                    return Result.Fail(ErrorCodes.ValidationError, "Un usuario Administrador adicional requiere correo electrónico válido.");

                if (!_passwordHasher.IsValidPasswordStrength(extra.Password))
                    return Result.Fail(ErrorCodes.ValidationError, "Un usuario Administrador adicional requiere una contraseña segura (mín. 8 caracteres con letras y números).");
            }
            else if (!string.IsNullOrWhiteSpace(extra.Correo) && !_passwordHasher.IsValidEmail(extra.Correo))
            {
                return Result.Fail(ErrorCodes.ValidationError, "El correo electrónico del usuario adicional no tiene un formato válido.");
            }
        }

        return Result.Ok();
    }

    private static async Task AsegurarCatalogosBaseAsync(TakiOneDbContext db, CancellationToken ct)
    {
        if (!await db.Roles.AnyAsync(r => r.RolCodigo == RolesConstants.Admin, ct).ConfigureAwait(false))
        {
            db.Roles.Add(new Roles
            {
                RolCodigo = RolesConstants.Admin,
                Nombre = "Administrador",
                Descripcion = "Control total, configuración, usuarios, reportes y acceso móvil"
            });
        }

        if (!await db.Roles.AnyAsync(r => r.RolCodigo == RolesConstants.Vendedor, ct).ConfigureAwait(false))
        {
            db.Roles.Add(new Roles
            {
                RolCodigo = RolesConstants.Vendedor,
                Nombre = "Vendedor",
                Descripcion = "Operación de caja, cobros, pedidos de clientes y consultas básicas"
            });
        }

        var metodos = new (string Codigo, string Nombre, bool Terminal)[]
        {
            (MetodosPagoConstants.Efectivo, "Efectivo", false),
            (MetodosPagoConstants.TarjetaMercadoPago, "Mercado Pago Point Smart", true),
            (MetodosPagoConstants.Transferencia, "Transferencia SPEI", false)
        };

        foreach (var m in metodos)
        {
            if (!await db.MetodosPago.AnyAsync(x => x.MetodoPagoCodigo == m.Codigo, ct).ConfigureAwait(false))
            {
                db.MetodosPago.Add(new MetodosPago
                {
                    MetodoPagoCodigo = m.Codigo,
                    Nombre = m.Nombre,
                    RequiereTerminal = m.Terminal,
                    Activo = true
                });
            }
        }

        var naturalezas = new (string Codigo, string Nombre, short Signo, bool Auto, bool PermiteCat, bool AfectaUtilidad)[]
        {
            (NaturalezasFlujoConstants.VentaEfectivo, "Venta en mostrador (efectivo)", 1, true, false, true),
            (NaturalezasFlujoConstants.AnticipoPedido, "Anticipo de pedido en efectivo", 1, true, false, true),
            (NaturalezasFlujoConstants.LiquidacionPedido, "Liquidación de pedido en efectivo", 1, true, false, true),
            (NaturalezasFlujoConstants.DevolucionEfectivo, "Devolución a cliente en efectivo", -1, true, false, true),
            (NaturalezasFlujoConstants.CompraProveedor, "Pago de compra a proveedor", -1, true, false, true),
            (NaturalezasFlujoConstants.GastoOperativo, "Gasto operativo", -1, false, true, true),
            (NaturalezasFlujoConstants.RetiroCaja, "Retiro / corte parcial de caja", -1, false, true, false),
            (NaturalezasFlujoConstants.IngresoExtra, "Ingreso extraordinario", 1, false, true, false)
        };

        foreach (var n in naturalezas)
        {
            if (!await db.NaturalezasMovimientoCaja.AnyAsync(x => x.NaturalezaCodigo == n.Codigo, ct).ConfigureAwait(false))
            {
                db.NaturalezasMovimientoCaja.Add(new NaturalezasMovimientoCaja
                {
                    NaturalezaCodigo = n.Codigo,
                    Nombre = n.Nombre,
                    Signo = n.Signo,
                    EsAutomatico = n.Auto,
                    PermiteCategoriasUsuario = n.PermiteCat,
                    AfectaUtilidadOperativa = n.AfectaUtilidad
                });
            }
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private static void AgregarCategoriasBaseFlujoEfectivo(TakiOneDbContext db, int negocioId, DateTime ahora)
    {
        var baseCategories = new (string Naturaleza, string Nombre, string Descripcion, bool SoloAdmin, bool RequiereConcepto)[]
        {
            (NaturalezasFlujoConstants.GastoOperativo, "Servicios", "Pago de luz, agua, internet o renta", false, false),
            (NaturalezasFlujoConstants.GastoOperativo, "Insumos y Limpieza", "Artículos de limpieza, bolsas y consumibles", false, false),
            (NaturalezasFlujoConstants.GastoOperativo, "Fletes y Envíos", "Envíos, mensajería y traslados", false, true),
            (NaturalezasFlujoConstants.GastoOperativo, "Compras Menores", "Gastos menores operativos del día", false, true),
            (NaturalezasFlujoConstants.RetiroCaja, "Retiro a Caja Fuerte", "Sangría de efectivo hacia resguardo", true, false),
            (NaturalezasFlujoConstants.RetiroCaja, "Depósito Bancario", "Efectivo retirado para depósito", true, false),
            (NaturalezasFlujoConstants.RetiroCaja, "Retiro de Utilidades", "Retiro del propietario / administrador", true, false),
            (NaturalezasFlujoConstants.IngresoExtra, "Fondo para Cambio", "Reposición de sencillo en caja", false, false),
            (NaturalezasFlujoConstants.IngresoExtra, "Ingreso Extraordinario", "Otros ingresos de efectivo en caja", true, true)
        };

        foreach (var cat in baseCategories)
        {
            db.CategoriasMovimientoCaja.Add(new CategoriasMovimientoCaja
            {
                SyncId = Guid.NewGuid(),
                NegocioId = negocioId,
                NaturalezaCodigo = cat.Naturaleza,
                Nombre = cat.Nombre,
                Descripcion = cat.Descripcion,
                RequiereAutorizacionAdmin = cat.SoloAdmin,
                RequiereConcepto = cat.RequiereConcepto,
                Activo = true,
                FechaCreacionUtc = ahora
            });
        }
    }
}
