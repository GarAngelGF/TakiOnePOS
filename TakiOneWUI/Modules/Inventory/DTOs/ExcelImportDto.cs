namespace TakiOneWUI.Modules.Inventory.DTOs;

public sealed record FilaImportacionExcelDto(
    int NumeroFila,
    string? CodigoProducto,
    string Nombre,
    string DepartamentoNombre,
    string? SubdepartamentoNombre,
    string UnidadMedida,
    decimal CostoCompra,
    decimal PrecioVentaOriginal,
    decimal PrecioVentaFinal,
    decimal StockInicial,
    decimal StockMinimo,
    bool EsValida,
    string? MensajeError)
{
    public string CodigoMostrar => string.IsNullOrWhiteSpace(CodigoProducto) ? "(Autogenerar)" : CodigoProducto;
    public string DepartamentoMostrar => string.IsNullOrWhiteSpace(SubdepartamentoNombre)
        ? DepartamentoNombre
        : $"{DepartamentoNombre} > {SubdepartamentoNombre}";
    public string EstadoMostrar => EsValida ? "Válida" : (MensajeError ?? "Error");
}

public sealed record VistaPreviaImportacionExcelDto(
    string NombreArchivo,
    string ModoRedondeoAplicado,
    int TotalFilasLeidas,
    int FilasValidas,
    int FilasConError,
    bool TieneColumnaStock,
    bool TieneColumnaUnidad,
    IReadOnlyList<FilaImportacionExcelDto> Filas);

public sealed record ResultadoImportacionExcelDto(
    int Creados,
    int Actualizados,
    int Omitidos,
    int DepartamentosCreados,
    IReadOnlyList<string> Errores);
