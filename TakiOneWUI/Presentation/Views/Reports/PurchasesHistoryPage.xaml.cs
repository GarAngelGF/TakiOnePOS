using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.ViewModels.Reports;

namespace TakiOneWUI.Presentation.Views.Reports;

public sealed partial class PurchasesHistoryPage : Page
{
    private sealed record ProveedorFilterOption(int? ProveedorId, string Nombre);

    private readonly PurchasesHistoryViewModel _vm;
    private IReadOnlyList<CompraDto> _comprasActuales = Array.Empty<CompraDto>();
    private DateOnly _desdeActual = DateOnly.FromDateTime(DateTime.Now).AddDays(-30);
    private DateOnly _hastaActual = DateOnly.FromDateTime(DateTime.Now);
    private string _presetActual = "MES";
    private bool _cargandoFiltros;

    public PurchasesHistoryPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PurchasesHistoryViewModel>();
        DesdePicker.Date = DateTimeOffset.Now.AddDays(-30);
        HastaPicker.Date = DateTimeOffset.Now;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarProveedoresFiltroAsync();
        await AplicarPresetAsync("MES");
    }

    private async Task CargarProveedoresFiltroAsync()
    {
        _cargandoFiltros = true;
        try
        {
            var opciones = new List<ProveedorFilterOption>
            {
                new(null, "Todos los proveedores")
            };

            var res = await _vm.ListarProveedoresAsync();
            if (res.IsSuccess)
            {
                foreach (var p in res.Value!)
                    opciones.Add(new ProveedorFilterOption(p.ProveedorId, p.NombreComercial));
            }

            ProveedorFiltroBox.ItemsSource = opciones;
            ProveedorFiltroBox.SelectedIndex = 0;
        }
        finally
        {
            _cargandoFiltros = false;
        }
    }

    private async void OnPeriodPresetClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string preset)
            await AplicarPresetAsync(preset);
    }

    private async Task AplicarPresetAsync(string preset)
    {
        _presetActual = preset;
        ActualizarEstiloBotonesPeriodo(preset);
        CustomDatePanel.Visibility = preset == "CUSTOM" ? Visibility.Visible : Visibility.Collapsed;

        var hoy = DateOnly.FromDateTime(DateTime.Now);
        (_desdeActual, _hastaActual) = preset switch
        {
            "HOY" => (hoy, hoy),
            "AYER" => (hoy.AddDays(-1), hoy.AddDays(-1)),
            "SEMANA" => (hoy.AddDays(-6), hoy),
            "MES" => (hoy.AddDays(-29), hoy),
            "3MESES" => (hoy.AddMonths(-3).AddDays(1), hoy),
            _ => (_desdeActual, _hastaActual)
        };

        if (preset != "CUSTOM")
            await CargarComprasAsync();
    }

    private async void OnConsultarCustomClick(object sender, RoutedEventArgs e)
    {
        _desdeActual = DateOnly.FromDateTime(DesdePicker.Date.DateTime);
        _hastaActual = DateOnly.FromDateTime(HastaPicker.Date.DateTime);
        await CargarComprasAsync();
    }

    private async void OnProveedorFiltroChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_cargandoFiltros)
            return;

        await CargarComprasAsync();
    }

    private async Task CargarComprasAsync()
    {
        StatusBar.IsOpen = false;
        PeriodoResumenText.Text = $"Periodo consultado: {_desdeActual:dd/MM/yyyy} — {_hastaActual:dd/MM/yyyy}";

        var proveedorId = (ProveedorFiltroBox.SelectedItem as ProveedorFilterOption)?.ProveedorId;
        var res = await _vm.ListarComprasAsync(_desdeActual, _hastaActual, proveedorId);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error al consultar compras.", InfoBarSeverity.Error);
            return;
        }

        _comprasActuales = res.Value!;
        KpiTotalComprado.Text = _comprasActuales.Sum(c => c.TotalCompra).ToString("C2");
        KpiCantidadCompras.Text = _comprasActuales.Count.ToString();
        KpiPagadoCaja.Text = _comprasActuales.Where(c => c.PagadaDesdeCaja).Sum(c => c.TotalCompra).ToString("C2");

        var rows = _comprasActuales.Select(c => new CompraMasterRow(c)).ToList();
        ComprasList.ItemsSource = rows;

        if (rows.Count > 0)
        {
            ComprasList.SelectedIndex = 0;
        }
        else
        {
            DetalleTituloText.Text = "Detalle de Compra";
            DetalleSubtituloText.Text = "No hay compras registradas para los filtros seleccionados.";
            DetalleItemsList.ItemsSource = null;
            DetalleTotalText.Text = "$0.00";
        }
    }

    private void OnCompraSelected(object sender, SelectionChangedEventArgs e)
    {
        if (ComprasList.SelectedItem is not CompraMasterRow row)
            return;

        var c = row.Dto;
        var local = DateTime.SpecifyKind(c.FechaCompraUtc, DateTimeKind.Utc).ToLocalTime();
        DetalleTituloText.Text = $"Compra #{c.CompraId} — {c.ProveedorNombre}";
        DetalleSubtituloText.Text =
            $"Fecha: {local:dd/MM/yyyy HH:mm} · Pago: {(c.PagadaDesdeCaja ? "Efectivo de caja" : "Pago externo")}" +
            (string.IsNullOrWhiteSpace(c.FolioDocumento) ? string.Empty : $" · Factura: {c.FolioDocumento}") +
            (string.IsNullOrWhiteSpace(c.Notas) ? string.Empty : $"\nNotas: {c.Notas}");

        var detalles = c.Detalles?.Select(d => new CompraDetalleRow(d)).ToList() ?? new List<CompraDetalleRow>();
        DetalleItemsList.ItemsSource = detalles;
        DetalleTotalText.Text = c.TotalCompra.ToString("C2");
    }

    private async void OnCsvClick(object sender, RoutedEventArgs e)
    {
        var path = await _vm.ExportarCsvAsync(_desdeActual, _hastaActual, _comprasActuales);
        ShowStatus($"CSV exportado en: {path}", InfoBarSeverity.Success);
    }

    private async void OnPdfClick(object sender, RoutedEventArgs e)
    {
        var path = await _vm.ExportarPdfAsync(_desdeActual, _hastaActual, _comprasActuales);
        ShowStatus($"PDF exportado en: {path}", InfoBarSeverity.Success);
    }

    private void ActualizarEstiloBotonesPeriodo(string activeTag)
    {
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchPeriodButtonStyle"];

        PeriodHoyBtn.Style = activeTag == "HOY" ? active : normal;
        PeriodAyerBtn.Style = activeTag == "AYER" ? active : normal;
        PeriodSemanaBtn.Style = activeTag == "SEMANA" ? active : normal;
        PeriodMesBtn.Style = activeTag == "MES" ? active : normal;
        Period3MesesBtn.Style = activeTag == "3MESES" ? active : normal;
        PeriodCustomBtn.Style = activeTag == "CUSTOM" ? active : normal;
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }

    private sealed class CompraMasterRow
    {
        public CompraMasterRow(CompraDto dto)
        {
            Dto = dto;
            var local = DateTime.SpecifyKind(dto.FechaCompraUtc, DateTimeKind.Utc).ToLocalTime();
            FolioTexto = $"Compra #{dto.CompraId}";
            ProveedorNombre = dto.ProveedorNombre;
            var partidasCount = dto.Detalles?.Count ?? 0;
            SubtituloTexto = $"{local:dd/MM/yyyy HH:mm} · {partidasCount} partida(s)" +
                (string.IsNullOrWhiteSpace(dto.FolioDocumento) ? string.Empty : $" · {dto.FolioDocumento}");
            TotalTexto = dto.TotalCompra.ToString("C2");
            PagoTexto = dto.PagadaDesdeCaja ? "Desde caja" : "Externo";
        }

        public CompraDto Dto { get; }
        public string FolioTexto { get; }
        public string ProveedorNombre { get; }
        public string SubtituloTexto { get; }
        public string TotalTexto { get; }
        public string PagoTexto { get; }
    }

    private sealed class CompraDetalleRow
    {
        public CompraDetalleRow(DetalleCompraDto dto)
        {
            CodigoProducto = dto.CodigoProducto;
            ProductoNombre = dto.ProductoNombre;
            CantidadCostoTexto = $"{dto.Cantidad:0.###} × {dto.CostoUnitario:C2}";
            SubtotalTexto = dto.Subtotal.ToString("C2");
        }

        public string CodigoProducto { get; }
        public string ProductoNombre { get; }
        public string CantidadCostoTexto { get; }
        public string SubtotalTexto { get; }
    }
}
