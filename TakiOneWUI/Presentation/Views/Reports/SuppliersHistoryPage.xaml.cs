using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Presentation.ViewModels.Reports;

namespace TakiOneWUI.Presentation.Views.Reports;

public sealed partial class SuppliersHistoryPage : Page
{
    private readonly SuppliersHistoryViewModel _vm;
    private IReadOnlyList<ProveedorDto> _todos = Array.Empty<ProveedorDto>();
    private IReadOnlyList<ProveedorDto> _filtrados = Array.Empty<ProveedorDto>();
    private ProveedorDto? _seleccionado;
    private string _estadoFiltro = "TODOS";

    public SuppliersHistoryPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<SuppliersHistoryViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        var res = await _vm.ListarAsync(SearchBox.Text, incluirInactivos: true);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error al consultar proveedores.", InfoBarSeverity.Error);
            return;
        }

        _todos = res.Value!;
        KpiTotalText.Text = _todos.Count.ToString();
        KpiActivosText.Text = _todos.Count(p => p.Activo).ToString();
        KpiInactivosText.Text = _todos.Count(p => !p.Activo).ToString();

        AplicarFiltroLocal();
    }

    private void AplicarFiltroLocal()
    {
        IEnumerable<ProveedorDto> query = _todos;
        query = _estadoFiltro switch
        {
            "ACTIVOS" => query.Where(p => p.Activo),
            "INACTIVOS" => query.Where(p => !p.Activo),
            _ => query
        };

        _filtrados = query.ToList();
        var rows = _filtrados.Select(p => new SupplierRowItem(p)).ToList();
        SuppliersList.ItemsSource = rows;

        if (_seleccionado is not null)
        {
            var idx = rows.FindIndex(r => r.Dto.ProveedorId == _seleccionado.ProveedorId);
            if (idx >= 0)
            {
                SuppliersList.SelectedIndex = idx;
                return;
            }
        }

        if (rows.Count > 0)
            SuppliersList.SelectedIndex = 0;
        else
            LimpiarEditor();
    }

    private async void OnSearchChanged(object sender, TextChangedEventArgs e) =>
        await CargarAsync();

    private void OnEstadoFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string estado)
            return;

        _estadoFiltro = estado;
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        EstadoTodosBtn.Style = _estadoFiltro == "TODOS" ? active : normal;
        EstadoActivosBtn.Style = _estadoFiltro == "ACTIVOS" ? active : normal;
        EstadoInactivosBtn.Style = _estadoFiltro == "INACTIVOS" ? active : normal;

        AplicarFiltroLocal();
    }

    private void OnSupplierSelected(object sender, SelectionChangedEventArgs e)
    {
        if (SuppliersList.SelectedItem is not SupplierRowItem row)
        {
            LimpiarEditor();
            return;
        }

        _seleccionado = row.Dto;
        EditorTitleText.Text = $"Editar: {_seleccionado.NombreComercial}";
        EditNombreBox.Text = _seleccionado.NombreComercial;
        EditContactoBox.Text = _seleccionado.NombreContacto ?? string.Empty;
        EditTelefonoBox.Text = _seleccionado.Telefono;
        EditCorreoBox.Text = _seleccionado.Correo ?? string.Empty;
        EditRfcBox.Text = _seleccionado.Rfc ?? string.Empty;
        EditNotasBox.Text = _seleccionado.Notas ?? string.Empty;

        SaveChangesBtn.IsEnabled = true;
        ToggleActiveBtn.IsEnabled = true;
        ToggleActiveBtn.Content = _seleccionado.Activo ? "Desactivar" : "Reactivar";
        ToggleActiveBtn.Style = (Style)Application.Current.Resources[_seleccionado.Activo ? "TouchDangerButtonStyle" : "TouchButtonStyle"];
    }

    private void LimpiarEditor()
    {
        _seleccionado = null;
        EditorTitleText.Text = "Selecciona un proveedor";
        EditNombreBox.Text = string.Empty;
        EditContactoBox.Text = string.Empty;
        EditTelefonoBox.Text = string.Empty;
        EditCorreoBox.Text = string.Empty;
        EditRfcBox.Text = string.Empty;
        EditNotasBox.Text = string.Empty;
        SaveChangesBtn.IsEnabled = false;
        ToggleActiveBtn.IsEnabled = false;
    }

    private async void OnSaveChangesClick(object sender, RoutedEventArgs e)
    {
        if (_seleccionado is null)
            return;

        StatusBar.IsOpen = false;
        SaveChangesBtn.IsEnabled = false;
        try
        {
            var res = await _vm.ActualizarAsync(
                _seleccionado.ProveedorId,
                EditNombreBox.Text,
                EditContactoBox.Text,
                EditTelefonoBox.Text,
                EditCorreoBox.Text,
                EditRfcBox.Text,
                EditNotasBox.Text,
                _seleccionado.Activo);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            _seleccionado = res.Value;
            ShowStatus($"Proveedor '{res.Value!.NombreComercial}' actualizado.", InfoBarSeverity.Success);
            await CargarAsync();
        }
        finally
        {
            SaveChangesBtn.IsEnabled = _seleccionado is not null;
        }
    }

    private async void OnToggleActiveClick(object sender, RoutedEventArgs e)
    {
        if (_seleccionado is null)
            return;

        var nuevoEstado = !_seleccionado.Activo;
        var res = await _vm.CambiarEstadoAsync(_seleccionado.ProveedorId, nuevoEstado);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo cambiar el estado del proveedor.", InfoBarSeverity.Error);
            return;
        }

        ShowStatus(
            $"Proveedor '{_seleccionado.NombreComercial}' {(nuevoEstado ? "reactivado" : "desactivado")}.",
            InfoBarSeverity.Success);
        await CargarAsync();
    }

    private async void OnCsvClick(object sender, RoutedEventArgs e)
    {
        var path = await _vm.ExportarCsvAsync(_filtrados);
        ShowStatus($"CSV exportado en: {path}", InfoBarSeverity.Success);
    }

    private async void OnPdfClick(object sender, RoutedEventArgs e)
    {
        var path = await _vm.ExportarPdfAsync(_filtrados);
        ShowStatus($"PDF exportado en: {path}", InfoBarSeverity.Success);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }

    private sealed class SupplierRowItem
    {
        public SupplierRowItem(ProveedorDto dto)
        {
            Dto = dto;
            NombreComercial = dto.NombreComercial;
            ContactoTexto = string.IsNullOrWhiteSpace(dto.NombreContacto) ? "Sin contacto" : dto.NombreContacto;
            Telefono = dto.Telefono;
            CorreoTexto = string.IsNullOrWhiteSpace(dto.Correo) ? "" : dto.Correo;
            EstadoTexto = dto.Activo ? "ACTIVO" : "INACTIVO";
            EstadoBrush = (Brush)Application.Current.Resources[dto.Activo ? "SuccessBrush" : "DangerBrush"];
        }

        public ProveedorDto Dto { get; }
        public string NombreComercial { get; }
        public string ContactoTexto { get; }
        public string Telefono { get; }
        public string CorreoTexto { get; }
        public string EstadoTexto { get; }
        public Brush EstadoBrush { get; }
    }
}
