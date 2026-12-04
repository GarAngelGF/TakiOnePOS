using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Modules.Inventory.Calculators;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Settings;

namespace TakiOneWUI.Presentation.Views.Settings;

public sealed partial class ExcelInventoryImportPage : Page
{
    private readonly ExcelInventoryImportViewModel _vm;
    private readonly INavigationService _navigation;
    private VistaPreviaImportacionExcelDto? _vistaPrevia;

    public ExcelInventoryImportPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<ExcelInventoryImportViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    private async void OnSelectExcelClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        var path = await ImagePickerHelper.PickExcelFilePathAsync();
        if (string.IsNullOrWhiteSpace(path))
            return;

        var res = await _vm.AnalizarArchivoAsync(path);
        if (res.IsFailure)
        {
            _vistaPrevia = null;
            PreviewList.ItemsSource = null;
            SummaryGrid.Visibility = Visibility.Collapsed;
            ConfirmImportBtn.IsEnabled = false;
            ShowStatus(res.ErrorMessage ?? "Error al analizar el archivo Excel.", InfoBarSeverity.Error);
            return;
        }

        _vistaPrevia = res.Value!;
        PreviewList.ItemsSource = _vistaPrevia.Filas;
        SummaryGrid.Visibility = Visibility.Visible;

        TotalRowsText.Text = _vistaPrevia.TotalFilasLeidas.ToString();
        ValidRowsText.Text = _vistaPrevia.FilasValidas.ToString();
        ErrorRowsText.Text = _vistaPrevia.FilasConError.ToString();
        FileNameText.Text = _vistaPrevia.NombreArchivo;
        RoundingInfoText.Text = $"Redondeo aplicado: {CalculadoraMargenService.ObtenerDescripcionModoRedondeo(_vistaPrevia.ModoRedondeoAplicado)}";

        var stockNota = _vistaPrevia.TieneColumnaStock ? "Stock: detectado (vacíos → 0)" : "Stock: sin columna (asignará 0)";
        var unidadNota = _vistaPrevia.TieneColumnaUnidad ? "Unidad: detectada (vacías → PZA)" : "Unidad: sin columna (asignará PZA)";
        OptionalColsInfoText.Text = $"{stockNota} · {unidadNota}";

        ConfirmImportBtn.IsEnabled = _vistaPrevia.FilasValidas > 0;

        ShowStatus(
            $"Archivo analizado: {_vistaPrevia.FilasValidas} fila(s) válidas listas para importar.",
            _vistaPrevia.FilasConError > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Informational);
    }

    private async void OnConfirmImportClick(object sender, RoutedEventArgs e)
    {
        if (_vistaPrevia is null || _vistaPrevia.FilasValidas == 0)
            return;

        ConfirmImportBtn.IsEnabled = false;
        try
        {
            var res = await _vm.ConfirmarImportacionAsync(_vistaPrevia.Filas);
            if (res.IsFailure)
            {
                ShowStatus(res.ErrorMessage ?? "Error al importar el inventario.", InfoBarSeverity.Error);
                return;
            }

            var r = res.Value!;
            var detalle = $"Importación finalizada — Creados: {r.Creados} | Actualizados: {r.Actualizados} | Omitidos: {r.Omitidos} | Deptos creados: {r.DepartamentosCreados}";
            if (r.Errores.Count > 0)
                detalle += $" | Detalles: {string.Join("; ", r.Errores.Take(3))}";

            ShowStatus(detalle, r.Omitidos > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
            _vistaPrevia = null;
        }
        finally
        {
            ConfirmImportBtn.IsEnabled = _vistaPrevia is not null && _vistaPrevia.FilasValidas > 0;
        }
    }

    private async void OnGenerateTemplateClick(object sender, RoutedEventArgs e)
    {
        var output = await ImagePickerHelper.PickSaveExcelFilePathAsync();
        if (string.IsNullOrWhiteSpace(output))
            return;

        var res = _vm.GenerarPlantillaEjemplo(output);
        ShowStatus(
            res.IsSuccess ? $"Plantilla guardada en: {output}" : res.ErrorMessage ?? "Error generando plantilla.",
            res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private void OnBackSettingsClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<HardwareSettingsPage>();

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
