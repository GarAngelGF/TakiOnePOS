namespace TakiOneWUI.Shared.Abstractions;

public sealed record GeneratedBarcodeResult(
    string Codigo,
    string Formato,
    string SvgMarkup);

public interface IBarcodeGeneratorService
{
    string GenerarCodigoEan13(string prefijo = "200");

    string GenerarCodigoCode128(string prefijo = "TK");

    bool ValidarEan13(string codigo);

    GeneratedBarcodeResult GenerarConSvg(string? codigoExistente, string formato = "EAN13");
}
