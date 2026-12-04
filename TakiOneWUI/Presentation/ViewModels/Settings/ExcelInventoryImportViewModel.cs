using TakiOneWUI.Modules.Auth.Services;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Modules.Inventory.Services;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.ViewModels.Settings;

public sealed class ExcelInventoryImportViewModel : ViewModelBase
{
    private readonly ExcelInventoryImportService _importService;
    private readonly CajaConfigService _cajaConfigService;
    private readonly IToastNotificationService _toastService;
    private readonly ISessionContext _session;

    public ExcelInventoryImportViewModel(
        ExcelInventoryImportService importService,
        CajaConfigService cajaConfigService,
        IToastNotificationService toastService,
        ISessionContext session)
    {
        _importService = importService;
        _cajaConfigService = cajaConfigService;
        _toastService = toastService;
        _session = session;
    }

    public ISessionContext Session => _session;

    public async Task<Result<VistaPreviaImportacionExcelDto>> AnalizarArchivoAsync(string filePath)
    {
        var modo = _session.ModoRedondeoPrecio;
        var margen = 30.00m;

        if (_session.NegocioId.HasValue)
        {
            var negRes = await _cajaConfigService.ObtenerNegocioAsync(_session.NegocioId.Value);
            if (negRes.IsSuccess && negRes.Value is not null)
            {
                modo = negRes.Value.ModoRedondeoPrecio;
                margen = negRes.Value.MargenGananciaDefault;
                _session.SetModoRedondeoPrecio(modo);
            }
        }

        return _importService.AnalizarArchivoExcel(filePath, modo, margen);
    }

    public async Task<Result<ResultadoImportacionExcelDto>> ConfirmarImportacionAsync(
        IReadOnlyList<FilaImportacionExcelDto> filas)
    {
        var res = await _importService.ConfirmarImportacionAsync(
            _session.NegocioId ?? 0,
            _session.SucursalId ?? 0,
            _session.UsuarioId ?? 0,
            filas);

        if (res.IsSuccess && res.Value is not null)
        {
            var r = res.Value;
            _toastService.Show(
                "Importación Excel completada",
                $"Creados: {r.Creados} · Actualizados: {r.Actualizados} · Omitidos: {r.Omitidos}",
                r.Omitidos > 0 ? ToastSeverity.Warning : ToastSeverity.Success);
        }
        else
        {
            _toastService.Show(
                "Error en importación Excel",
                res.ErrorMessage ?? "No se pudo completar la importación.",
                ToastSeverity.Error);
        }

        return res;
    }

    public Result GenerarPlantillaEjemplo(string outputPath)
    {
        try
        {
            ExcelInventoryImportService.GenerarPlantillaEjemplo(outputPath);
            _toastService.Show("Plantilla Excel generada", Path.GetFileName(outputPath), ToastSeverity.Success);
            return Result.Ok();
        }
        catch (Exception ex)
        {
            return Result.Fail(ErrorCodes.UnexpectedError, $"No se pudo generar la plantilla: {ex.Message}");
        }
    }
}
