using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Modules.Inventory.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Inventory;
using Windows.Graphics;

namespace TakiOneWUI.Presentation.Views.Inventory;

public sealed partial class DepartmentEditWindow : Window
{
    private sealed record PadreOption(int? DepartamentoId, string Nombre);

    private readonly InventoryViewModel _vm;
    private readonly DepartamentoDto _departamento;
    private readonly Func<Task>? _onChangedAsync;
    private string? _imagenRutaActual;

    public DepartmentEditWindow(
        DepartamentoDto departamento,
        IReadOnlyList<DepartamentoDto> todosDepartamentos,
        Func<Task>? onChangedAsync = null)
    {
        InitializeComponent();
        _departamento = departamento;
        _onChangedAsync = onChangedAsync;
        _vm = App.GetRequiredService<InventoryViewModel>();

        Title = departamento.EsSubdepartamento
            ? $"Editar Subdepartamento — {departamento.Nombre}"
            : $"Editar Departamento — {departamento.Nombre}";
        ConfigurarVentanaSegura(660, 740);

        CargarCampos(todosDepartamentos);
    }

    private void ConfigurarVentanaSegura(int desiredWidth, int desiredHeight)
    {
        try
        {
            var width = desiredWidth;
            var height = desiredHeight;
            var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            if (displayArea is not null)
            {
                width = Math.Min(desiredWidth, Math.Max(460, displayArea.WorkArea.Width - 40));
                height = Math.Min(desiredHeight, Math.Max(460, displayArea.WorkArea.Height - 40));
            }

            AppWindow.Resize(new SizeInt32(width, height));

            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            if (File.Exists(iconPath))
                AppWindow.SetIcon(iconPath);
        }
        catch
        {
            // Continuar con tamaño e icono por defecto en entornos restringidos
        }
    }

    private void CargarCampos(IReadOnlyList<DepartamentoDto> todosDepartamentos)
    {
        WindowHeaderText.Text = _departamento.EsSubdepartamento
            ? $"Editar Subdepartamento: {_departamento.Nombre}"
            : $"Editar Departamento: {_departamento.Nombre}";
        WindowSubheaderText.Text = _departamento.NombreJerarquico;

        NombreBox.Text = _departamento.Nombre;
        DescripcionBox.Text = _departamento.Descripcion ?? string.Empty;
        ColorBox.Text = _departamento.ColorTarjetaHex;
        OrdenBox.Text = _departamento.OrdenVisual.ToString();
        _imagenRutaActual = _departamento.ImagenRuta;

        var opcionesPadre = new List<PadreOption>
        {
            new(null, "(Ninguno — Departamento principal)")
        };

        var raicesElegibles = todosDepartamentos
            .Where(d => !d.EsSubdepartamento && d.DepartamentoId != _departamento.DepartamentoId)
            .OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase);

        foreach (var r in raicesElegibles)
            opcionesPadre.Add(new PadreOption(r.DepartamentoId, r.Nombre));

        PadreBox.ItemsSource = opcionesPadre;

        var selectedPadre = _departamento.DepartamentoPadreId.HasValue
            ? opcionesPadre.FirstOrDefault(o => o.DepartamentoId == _departamento.DepartamentoPadreId.Value) ?? opcionesPadre[0]
            : opcionesPadre[0];
        PadreBox.SelectedItem = selectedPadre;

        if (_departamento.TotalSubdepartamentos > 0)
        {
            PadreBox.IsEnabled = false;
            PadreHintText.Text = $"Este departamento tiene {_departamento.TotalSubdepartamentos} subdepartamento(s) activo(s), por lo que debe permanecer como departamento principal.";
        }
        else
        {
            PadreBox.IsEnabled = true;
            PadreHintText.Text = "Profundidad máxima permitida: 1 subnivel (Departamento principal → Subdepartamentos).";
        }

        ActualizarPreviewImagen();
    }

    private async void OnSelectImageClick(object sender, RoutedEventArgs e)
    {
        var picked = await ImagePickerHelper.PickImageFilePathAsync(this);
        if (string.IsNullOrWhiteSpace(picked))
            return;

        var res = await _vm.GuardarImagenDepartamentoAsync(picked, _imagenRutaActual);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo guardar la imagen.", InfoBarSeverity.Error);
            return;
        }

        _imagenRutaActual = res.Value;
        ActualizarPreviewImagen();
    }

    private void OnRemoveImageClick(object sender, RoutedEventArgs e)
    {
        _vm.EliminarImagenLocal(_imagenRutaActual);
        _imagenRutaActual = null;
        ActualizarPreviewImagen();
    }

    private void ActualizarPreviewImagen()
    {
        var abs = _vm.ResolverRutaImagen(_imagenRutaActual);
        var bmp = ImagePickerHelper.TryLoadBitmapImage(abs, decodePixelWidth: 160);
        ImgPreview.Source = bmp;
        ImgPlaceholder.Visibility = bmp is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnGuardarClick(object sender, RoutedEventArgs e)
    {
        int.TryParse(OrdenBox.Text, out var orden);
        var padreId = (PadreBox.SelectedItem as PadreOption)?.DepartamentoId;

        GuardarBtn.IsEnabled = false;
        DesactivarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.GuardarDepartamentoAsync(
                _departamento.DepartamentoId,
                NombreBox.Text,
                DescripcionBox.Text,
                _imagenRutaActual,
                ColorBox.Text,
                orden,
                padreId,
                activo: true);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            if (_onChangedAsync is not null)
                await _onChangedAsync();

            Close();
        }
        finally
        {
            GuardarBtn.IsEnabled = true;
            DesactivarBtn.IsEnabled = true;
        }
    }

    private async void OnDesactivarClick(object sender, RoutedEventArgs e)
    {
        GuardarBtn.IsEnabled = false;
        DesactivarBtn.IsEnabled = false;
        try
        {
            var res = await _vm.DesactivarDepartamentoAsync(_departamento.DepartamentoId);
            if (res.IsFailure)
            {
                ShowStatus(res.ErrorMessage ?? "No se pudo desactivar el departamento.", InfoBarSeverity.Error);
                return;
            }

            if (_onChangedAsync is not null)
                await _onChangedAsync();

            Close();
        }
        finally
        {
            GuardarBtn.IsEnabled = true;
            DesactivarBtn.IsEnabled = true;
        }
    }

    private void OnCancelarClick(object sender, RoutedEventArgs e) => Close();

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
