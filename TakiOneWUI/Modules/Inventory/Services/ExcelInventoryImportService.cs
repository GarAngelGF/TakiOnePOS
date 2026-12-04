using System.Globalization;
using System.Text;
using ClosedXML.Excel;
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
/// Importación masiva de inventario desde archivos Excel (.xlsx) mediante ClosedXML:
/// - Cantidad de inventario (Stock) y Unidad de medida son OPCIONALES (default 0 y "PZA").
/// - Autogenera código de barras si viene vacío mediante IBarcodeGeneratorService.
/// - Aplica automáticamente la regla de redondeo de precios configurada en el negocio.
/// - Crea o asocia departamentos y subdepartamentos (respetando máximo 1 subnivel).
/// </summary>
public sealed class ExcelInventoryImportService
{
    private readonly IDbContextFactory<TakiOneDbContext> _dbFactory;
    private readonly IBarcodeGeneratorService _barcodeGenerator;

    public ExcelInventoryImportService(
        IDbContextFactory<TakiOneDbContext> dbFactory,
        IBarcodeGeneratorService barcodeGenerator)
    {
        _dbFactory = dbFactory;
        _barcodeGenerator = barcodeGenerator;
    }

    public Result<VistaPreviaImportacionExcelDto> AnalizarArchivoExcel(
        string filePath,
        string? modoRedondeoPrecio = null,
        decimal margenDefaultPorcentaje = 30.00m)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return Result.Fail<VistaPreviaImportacionExcelDto>(ErrorCodes.NotFound, "El archivo Excel seleccionado no existe.");

        if (!string.Equals(Path.GetExtension(filePath), ".xlsx", StringComparison.OrdinalIgnoreCase))
            return Result.Fail<VistaPreviaImportacionExcelDto>(ErrorCodes.ValidationError, "Selecciona un archivo con extensión .xlsx.");

        try
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return AnalizarStreamExcel(stream, Path.GetFileName(filePath), modoRedondeoPrecio, margenDefaultPorcentaje);
        }
        catch (Exception ex)
        {
            return Result.Fail<VistaPreviaImportacionExcelDto>(ErrorCodes.UnexpectedError, $"No se pudo leer el archivo Excel: {ex.Message}");
        }
    }

    public Result<VistaPreviaImportacionExcelDto> AnalizarStreamExcel(
        Stream excelStream,
        string nombreArchivo,
        string? modoRedondeoPrecio = null,
        decimal margenDefaultPorcentaje = 30.00m)
    {
        try
        {
            using var workbook = new XLWorkbook(excelStream);
            var ws = workbook.Worksheets.FirstOrDefault();
            if (ws is null)
                return Result.Fail<VistaPreviaImportacionExcelDto>(ErrorCodes.ValidationError, "El archivo Excel no contiene hojas.");

            var usedRange = ws.RangeUsed();
            if (usedRange is null)
                return Result.Fail<VistaPreviaImportacionExcelDto>(ErrorCodes.ValidationError, "La hoja de Excel está vacía.");

            var firstRow = usedRange.FirstRowUsed().RowNumber();
            var lastRow = usedRange.LastRowUsed().RowNumber();
            var firstCol = usedRange.FirstColumnUsed().ColumnNumber();
            var lastCol = usedRange.LastColumnUsed().ColumnNumber();

            // Mapear encabezados de la primera fila usada
            int? colNombre = null;
            int? colCodigo = null;
            int? colCosto = null;
            int? colPrecio = null;
            int? colStock = null;
            int? colStockMin = null;
            int? colUnidad = null;
            int? colDepto = null;
            int? colSubdepto = null;

            for (var c = firstCol; c <= lastCol; c++)
            {
                var header = NormalizarEncabezado(ws.Cell(firstRow, c).GetString());
                if (string.IsNullOrEmpty(header))
                    continue;

                if (colNombre is null && header is "nombre" or "producto" or "articulo" or "nombreproducto" or "descripcion" or "name")
                    colNombre = c;
                else if (colCodigo is null && header is "codigo" or "codigoproducto" or "codigobarras" or "codigodebarras" or "barcode" or "sku" or "clave")
                    colCodigo = c;
                else if (colCosto is null && header is "costo" or "costocompra" or "preciocosto" or "preciocompra" or "cost")
                    colCosto = c;
                else if (colPrecio is null && header is "precio" or "precioventa" or "preciopublico" or "pvp" or "price")
                    colPrecio = c;
                else if (colStock is null && header is "stock" or "cantidad" or "existencia" or "existencias" or "inventario" or "stockinicial" or "stockactual" or "qty")
                    colStock = c;
                else if (colStockMin is null && header is "stockminimo" or "minimo" or "minstock")
                    colStockMin = c;
                else if (colUnidad is null && header is "unidad" or "unidadmedida" or "unidaddemedida" or "um" or "unit")
                    colUnidad = c;
                else if (colDepto is null && header is "departamento" or "categoria" or "depto" or "department")
                    colDepto = c;
                else if (colSubdepto is null && header is "subdepartamento" or "subcategoria" or "subdepto" or "subdepartment")
                    colSubdepto = c;
            }

            if (colNombre is null)
            {
                return Result.Fail<VistaPreviaImportacionExcelDto>(
                    ErrorCodes.ValidationError,
                    "No se encontró la columna obligatoria 'Nombre' (o 'Producto') en la primera fila del Excel.");
            }

            var modoAplicado = string.IsNullOrWhiteSpace(modoRedondeoPrecio)
                ? EstadosConstants.ModoRedondeoPrecio.SinRedondeo
                : modoRedondeoPrecio.Trim();

            var filas = new List<FilaImportacionExcelDto>();

            for (var r = firstRow + 1; r <= lastRow; r++)
            {
                // Omitir filas totalmente vacías
                var rowHasData = false;
                for (var c = firstCol; c <= lastCol; c++)
                {
                    if (!ws.Cell(r, c).IsEmpty() && !string.IsNullOrWhiteSpace(ws.Cell(r, c).GetFormattedString()))
                    {
                        rowHasData = true;
                        break;
                    }
                }
                if (!rowHasData)
                    continue;

                var nombre = ws.Cell(r, colNombre.Value).GetFormattedString().Trim();
                var codigo = colCodigo.HasValue ? ws.Cell(r, colCodigo.Value).GetFormattedString().Trim() : string.Empty;
                var depto = colDepto.HasValue ? ws.Cell(r, colDepto.Value).GetFormattedString().Trim() : string.Empty;
                var subdepto = colSubdepto.HasValue ? ws.Cell(r, colSubdepto.Value).GetFormattedString().Trim() : string.Empty;
                var unidadRaw = colUnidad.HasValue ? ws.Cell(r, colUnidad.Value).GetFormattedString().Trim() : string.Empty;

                // Campos OPCIONALES: Unidad default "PZA", Stock default 0
                var unidadNormalizada = ProductoService.NormalizarUnidadMedida(unidadRaw, esServicio: false);
                if (unidadNormalizada is not ("PZA" or "KG" or "LT" or "MT" or "CAJA" or "SRV"))
                    unidadNormalizada = "PZA";

                if (string.IsNullOrWhiteSpace(depto))
                    depto = ProductoSistemaConstants.NombreDepartamentoGeneral;

                var erroresFila = new List<string>();
                if (nombre.Length < 2)
                    erroresFila.Add("El nombre debe tener al menos 2 caracteres.");

                if (!string.IsNullOrEmpty(codigo) && codigo.Contains(' '))
                    erroresFila.Add("El código no puede contener espacios.");

                decimal costo = 0m;
                if (colCosto.HasValue && !TryReadOptionalDecimal(ws.Cell(r, colCosto.Value), out costo, out var costoPresente))
                {
                    erroresFila.Add("Costo inválido.");
                }
                else if (costo < 0m)
                {
                    erroresFila.Add("El costo no puede ser negativo.");
                }

                decimal precioOriginal = 0m;
                var precioPresente = false;
                if (colPrecio.HasValue)
                {
                    if (!TryReadOptionalDecimal(ws.Cell(r, colPrecio.Value), out precioOriginal, out precioPresente))
                        erroresFila.Add("Precio de venta inválido.");
                    else if (precioOriginal < 0m)
                        erroresFila.Add("El precio de venta no puede ser negativo.");
                }

                // Si no se especificó precio de venta pero sí costo, sugerir usando margen default
                if (!precioPresente && costo > 0m)
                {
                    precioOriginal = Math.Round(costo * (1m + (margenDefaultPorcentaje / 100m)), 2, MidpointRounding.AwayFromZero);
                }

                var precioFinal = CalculadoraMargenService.AplicarRedondeoPrecio(precioOriginal, modoAplicado);

                // Stock es estrictamente OPCIONAL: vacío o columna inexistente => 0 sin error
                decimal stockInicial = 0m;
                if (colStock.HasValue)
                {
                    if (!TryReadOptionalDecimal(ws.Cell(r, colStock.Value), out stockInicial, out _))
                        erroresFila.Add("Cantidad de inventario inválida.");
                    else if (stockInicial < 0m)
                        erroresFila.Add("La cantidad de inventario no puede ser negativa.");
                }

                decimal stockMinimo = 0m;
                if (colStockMin.HasValue)
                {
                    if (!TryReadOptionalDecimal(ws.Cell(r, colStockMin.Value), out stockMinimo, out _))
                        stockMinimo = 0m;
                    else if (stockMinimo < 0m)
                        stockMinimo = 0m;
                }

                var esValida = erroresFila.Count == 0;
                filas.Add(new FilaImportacionExcelDto(
                    r,
                    string.IsNullOrWhiteSpace(codigo) ? null : codigo,
                    nombre,
                    depto,
                    string.IsNullOrWhiteSpace(subdepto) ? null : subdepto,
                    unidadNormalizada,
                    Math.Round(costo, 2, MidpointRounding.AwayFromZero),
                    Math.Round(precioOriginal, 2, MidpointRounding.AwayFromZero),
                    precioFinal,
                    Math.Round(stockInicial, 3, MidpointRounding.AwayFromZero),
                    Math.Round(stockMinimo, 3, MidpointRounding.AwayFromZero),
                    esValida,
                    esValida ? null : string.Join(" ", erroresFila)));
            }

            return Result.Ok(new VistaPreviaImportacionExcelDto(
                nombreArchivo,
                modoAplicado,
                filas.Count,
                filas.Count(f => f.EsValida),
                filas.Count(f => !f.EsValida),
                colStock.HasValue,
                colUnidad.HasValue,
                filas));
        }
        catch (Exception ex)
        {
            return Result.Fail<VistaPreviaImportacionExcelDto>(ErrorCodes.UnexpectedError, $"Error al procesar el libro de Excel: {ex.Message}");
        }
    }

    public async Task<Result<ResultadoImportacionExcelDto>> ConfirmarImportacionAsync(
        int negocioId,
        int sucursalId,
        int usuarioId,
        IReadOnlyList<FilaImportacionExcelDto> filas,
        CancellationToken cancellationToken = default)
    {
        if (negocioId <= 0 || sucursalId <= 0)
            return Result.Fail<ResultadoImportacionExcelDto>(ErrorCodes.ValidationError, "Negocio y sucursal son obligatorios para importar.");

        if (filas.Count == 0)
            return Result.Fail<ResultadoImportacionExcelDto>(ErrorCodes.ValidationError, "No hay filas para importar.");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

        var negocio = await db.Negocios
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.NegocioId == negocioId, cancellationToken)
            .ConfigureAwait(false);

        if (negocio is null)
            return Result.Fail<ResultadoImportacionExcelDto>(ErrorCodes.NotFound, "Negocio no encontrado.");

        var modoRedondeo = negocio.ModoRedondeoPrecio;

        // Cargar departamentos existentes del negocio para evitar duplicados
        var deptosExistentes = await db.Departamentos
            .Where(d => d.NegocioId == negocioId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var rootByName = new Dictionary<string, Departamentos>(StringComparer.OrdinalIgnoreCase);
        var subByKey = new Dictionary<(int PadreId, string Nombre), Departamentos>();

        foreach (var d in deptosExistentes)
        {
            if (d.DepartamentoPadreId is null)
                rootByName[d.Nombre] = d;
            else
                subByKey[(d.DepartamentoPadreId.Value, d.Nombre)] = d;
        }

        var creados = 0;
        var actualizados = 0;
        var omitidos = 0;
        var deptosCreados = 0;
        var errores = new List<string>();
        var ahora = DateTime.UtcNow;

        foreach (var fila in filas)
        {
            if (!fila.EsValida)
            {
                omitidos++;
                if (!string.IsNullOrWhiteSpace(fila.MensajeError))
                    errores.Add($"Fila {fila.NumeroFila}: {fila.MensajeError}");
                continue;
            }

            try
            {
                // 1. Resolver o crear departamento raíz
                var nombreRaiz = string.IsNullOrWhiteSpace(fila.DepartamentoNombre)
                    ? ProductoSistemaConstants.NombreDepartamentoGeneral
                    : fila.DepartamentoNombre.Trim();
                if (nombreRaiz.Length < 2)
                    nombreRaiz = ProductoSistemaConstants.NombreDepartamentoGeneral;

                if (!rootByName.TryGetValue(nombreRaiz, out var rootDepto))
                {
                    rootDepto = new Departamentos
                    {
                        SyncId = Guid.NewGuid(),
                        NegocioId = negocioId,
                        DepartamentoPadreId = null,
                        Nombre = nombreRaiz.Length > 80 ? nombreRaiz[..80] : nombreRaiz,
                        ColorTarjetaHex = "#EFF6FF",
                        OrdenVisual = 0,
                        Activo = true
                    };
                    db.Departamentos.Add(rootDepto);
                    await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    rootByName[rootDepto.Nombre] = rootDepto;
                    deptosCreados++;
                }
                else if (!rootDepto.Activo)
                {
                    rootDepto.Activo = true;
                }

                var deptoDestino = rootDepto;

                // 2. Resolver o crear subdepartamento opcional (1 subnivel)
                if (!string.IsNullOrWhiteSpace(fila.SubdepartamentoNombre) && fila.SubdepartamentoNombre.Trim().Length >= 2)
                {
                    var nombreSub = fila.SubdepartamentoNombre.Trim();
                    if (nombreSub.Length > 80)
                        nombreSub = nombreSub[..80];

                    var existingSub = subByKey
                        .FirstOrDefault(kv => kv.Key.PadreId == rootDepto.DepartamentoId &&
                                              string.Equals(kv.Key.Nombre, nombreSub, StringComparison.OrdinalIgnoreCase))
                        .Value;

                    if (existingSub is null)
                    {
                        existingSub = new Departamentos
                        {
                            SyncId = Guid.NewGuid(),
                            NegocioId = negocioId,
                            DepartamentoPadreId = rootDepto.DepartamentoId,
                            Nombre = nombreSub,
                            ColorTarjetaHex = rootDepto.ColorTarjetaHex,
                            OrdenVisual = 0,
                            Activo = true
                        };
                        db.Departamentos.Add(existingSub);
                        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                        subByKey[(rootDepto.DepartamentoId, existingSub.Nombre)] = existingSub;
                        deptosCreados++;
                    }
                    else if (!existingSub.Activo)
                    {
                        existingSub.Activo = true;
                    }

                    deptoDestino = existingSub;
                }

                // 3. Código de barras (autogenerar si viene vacío)
                var autogenerado = string.IsNullOrWhiteSpace(fila.CodigoProducto);
                var codigo = autogenerado
                    ? _barcodeGenerator.GenerarCodigoEan13()
                    : fila.CodigoProducto!.Trim();

                if (codigo.Length > 50)
                    codigo = codigo[..50];

                var precioAplicado = CalculadoraMargenService.AplicarRedondeoPrecio(fila.PrecioVentaOriginal, modoRedondeo);
                var unidad = ProductoService.NormalizarUnidadMedida(fila.UnidadMedida, esServicio: false);
                var esServicio = string.Equals(unidad, "SRV", StringComparison.OrdinalIgnoreCase);

                var existente = await db.Productos
                    .FirstOrDefaultAsync(p => p.CodigoProducto == codigo, cancellationToken)
                    .ConfigureAwait(false);

                if (existente is null)
                {
                    var nuevo = new Productos
                    {
                        CodigoProducto = codigo,
                        SyncId = Guid.NewGuid(),
                        NegocioId = negocioId,
                        DepartamentoId = deptoDestino.DepartamentoId,
                        Nombre = fila.Nombre.Trim().Length > 150 ? fila.Nombre.Trim()[..150] : fila.Nombre.Trim(),
                        TipoCodigoBarras = autogenerado ? "EAN13" : "INTERNO",
                        CodigoAutogenerado = autogenerado,
                        EsServicio = esServicio,
                        ControlaStock = !esServicio,
                        UnidadMedida = unidad,
                        CostoCompra = fila.CostoCompra,
                        PrecioVenta = precioAplicado,
                        ColorTarjetaHex = "#F8FAFC",
                        PermiteVentaPorMonto = false,
                        Activo = true,
                        FechaCreacionUtc = ahora,
                        FechaActualizacionUtc = ahora
                    };
                    db.Productos.Add(nuevo);

                    if (!esServicio)
                    {
                        db.InventarioSucursal.Add(new InventarioSucursal
                        {
                            SucursalId = sucursalId,
                            CodigoProducto = codigo,
                            StockActual = fila.StockInicial,
                            StockReservado = 0m,
                            StockMinimo = fila.StockMinimo,
                            FechaActualizacionUtc = ahora
                        });

                        if (fila.StockInicial > 0m && usuarioId > 0)
                        {
                            db.KardexInventario.Add(new KardexInventario
                            {
                                SucursalId = sucursalId,
                                CodigoProducto = codigo,
                                UsuarioId = usuarioId,
                                TipoMovimiento = "STOCK_INICIAL",
                                Cantidad = fila.StockInicial,
                                StockActualPrevio = 0m,
                                StockActualPosterior = fila.StockInicial,
                                StockReservadoPrevio = 0m,
                                StockReservadoPosterior = 0m,
                                ReferenciaTipo = "AJUSTE_MANUAL",
                                Motivo = "Importación masiva desde Excel",
                                FechaHoraUtc = ahora
                            });
                        }
                    }

                    await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    creados++;
                }
                else
                {
                    if (existente.NegocioId != negocioId)
                    {
                        omitidos++;
                        errores.Add($"Fila {fila.NumeroFila}: el código '{codigo}' pertenece a otro negocio.");
                        continue;
                    }

                    existente.DepartamentoId = deptoDestino.DepartamentoId;
                    existente.Nombre = fila.Nombre.Trim().Length > 150 ? fila.Nombre.Trim()[..150] : fila.Nombre.Trim();
                    existente.UnidadMedida = unidad;
                    existente.EsServicio = esServicio;
                    existente.ControlaStock = !esServicio;
                    existente.CostoCompra = fila.CostoCompra;
                    existente.PrecioVenta = precioAplicado;
                    existente.Activo = true;
                    existente.FechaActualizacionUtc = ahora;

                    if (!esServicio)
                    {
                        var inv = await db.InventarioSucursal
                            .FirstOrDefaultAsync(i => i.SucursalId == sucursalId && i.CodigoProducto == codigo, cancellationToken)
                            .ConfigureAwait(false);

                        if (inv is null)
                        {
                            db.InventarioSucursal.Add(new InventarioSucursal
                            {
                                SucursalId = sucursalId,
                                CodigoProducto = codigo,
                                StockActual = fila.StockInicial,
                                StockReservado = 0m,
                                StockMinimo = fila.StockMinimo,
                                FechaActualizacionUtc = ahora
                            });
                        }
                        else
                        {
                            inv.StockMinimo = fila.StockMinimo;
                            if (fila.StockInicial > 0m && inv.StockActual != fila.StockInicial)
                            {
                                var previo = inv.StockActual;
                                var delta = fila.StockInicial - previo;
                                inv.StockActual = fila.StockInicial;
                                if (usuarioId > 0)
                                {
                                    db.KardexInventario.Add(new KardexInventario
                                    {
                                        SucursalId = sucursalId,
                                        CodigoProducto = codigo,
                                        UsuarioId = usuarioId,
                                        TipoMovimiento = delta >= 0m ? "AJUSTE_ENTRADA" : "AJUSTE_SALIDA",
                                        Cantidad = Math.Abs(delta),
                                        StockActualPrevio = previo,
                                        StockActualPosterior = fila.StockInicial,
                                        StockReservadoPrevio = inv.StockReservado,
                                        StockReservadoPosterior = inv.StockReservado,
                                        ReferenciaTipo = "AJUSTE_MANUAL",
                                        Motivo = "Actualización por importación Excel",
                                        FechaHoraUtc = ahora
                                    });
                                }
                            }
                            inv.FechaActualizacionUtc = ahora;
                        }
                    }

                    await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                    actualizados++;
                }
            }
            catch (Exception ex)
            {
                omitidos++;
                errores.Add($"Fila {fila.NumeroFila} ('{fila.Nombre}'): {ex.GetBaseException().Message}");
            }
        }

        return Result.Ok(new ResultadoImportacionExcelDto(
            creados,
            actualizados,
            omitidos,
            deptosCreados,
            errores));
    }

    public static void GenerarPlantillaEjemplo(string outputPath)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Inventario");

        ws.Cell(1, 1).Value = "Codigo";
        ws.Cell(1, 2).Value = "Nombre";
        ws.Cell(1, 3).Value = "Costo";
        ws.Cell(1, 4).Value = "PrecioVenta";
        ws.Cell(1, 5).Value = "Departamento";
        ws.Cell(1, 6).Value = "Subdepartamento";
        ws.Cell(1, 7).Value = "Stock";
        ws.Cell(1, 8).Value = "Unidad";
        ws.Cell(1, 9).Value = "StockMinimo";

        ws.Cell(2, 1).Value = "750100000001";
        ws.Cell(2, 2).Value = "Refresco Cola 600ml";
        ws.Cell(2, 3).Value = 12.50;
        ws.Cell(2, 4).Value = 18.40;
        ws.Cell(2, 5).Value = "Bebidas";
        ws.Cell(2, 6).Value = "Refrescos";
        ws.Cell(2, 7).Value = 24;
        ws.Cell(2, 8).Value = "PZA";
        ws.Cell(2, 9).Value = 6;

        ws.Cell(3, 1).Value = "";
        ws.Cell(3, 2).Value = "Agua Mineral 1L";
        ws.Cell(3, 3).Value = 10.00;
        ws.Cell(3, 4).Value = 15.20;
        ws.Cell(3, 5).Value = "Bebidas";
        ws.Cell(3, 6).Value = "";
        ws.Cell(3, 7).Value = ""; // Opcional -> 0
        ws.Cell(3, 8).Value = ""; // Opcional -> PZA
        ws.Cell(3, 9).Value = 5;

        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();
        wb.SaveAs(outputPath);
    }

    private static bool TryReadOptionalDecimal(IXLCell cell, out decimal value, out bool hasValue)
    {
        if (cell.IsEmpty())
        {
            value = 0m;
            hasValue = false;
            return true;
        }

        if (cell.DataType == XLDataType.Number)
        {
            value = Convert.ToDecimal(cell.GetDouble());
            hasValue = true;
            return true;
        }

        var raw = cell.GetFormattedString().Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = 0m;
            hasValue = false;
            return true;
        }

        var cleaned = raw.Replace("$", string.Empty, StringComparison.Ordinal)
                         .Replace(",", string.Empty, StringComparison.Ordinal)
                         .Trim();

        if (decimal.TryParse(cleaned, NumberStyles.Any, CultureInfo.InvariantCulture, out value) ||
            decimal.TryParse(raw, NumberStyles.Any, CultureInfo.CurrentCulture, out value))
        {
            hasValue = true;
            return true;
        }

        value = 0m;
        hasValue = true;
        return false;
    }

    private static string NormalizarEncabezado(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        var formD = raw.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(ch))
                sb.Append(ch);
        }
        return sb.ToString();
    }
}
