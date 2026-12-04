using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Presentation.ViewModels.Reports;

namespace TakiOneWUI.Presentation.Views.Reports;

public sealed partial class PurchaseOrdersHistoryPage : Page
{
    private sealed record ProveedorFilterOption(int? ProveedorId, string Nombre);

    private readonly PurchaseOrdersHistoryViewModel _vm;
    private IReadOnlyList<OrdenCompraDto> _ordenesActuales = Array.Empty<OrdenCompraDto>();
    private OrdenCompraDto? _seleccionada;
    private DateOnly _desdeActual = DateOnly.FromDateTime(DateTime.Now).AddDays(-29);
    private DateOnly _hastaActual = DateOnly.FromDateTime(DateTime.Now);
    private string _estadoFiltro = string.Empty;
    private bool _cargandoFiltros;

    public PurchaseOrdersHistoryPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PurchaseOrdersHistoryViewModel>();
        DesdePicker.Date = DateTimeOffset.Now.AddDays(-29);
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
        ActualizarEstiloBotonesPeriodo(preset);
        CustomDatePanel.Visibility = preset == "CUSTOM" ? Visibility.Visible : Visibility.Collapsed;

        var hoy = DateOnly.FromDateTime(DateTime.Now);
        (_desdeActual, _hastaActual) = preset switch
        {
            "HOY" => (hoy, hoy),
            "SEMANA" => (hoy.AddDays(-6), hoy),
            "MES" => (hoy.AddDays(-29), hoy),
            "3MESES" => (hoy.AddMonths(-3).AddDays(1), hoy),
            _ => (_desdeActual, _hastaActual)
        };

        if (preset != "CUSTOM")
            await CargarOrdenesAsync();
    }

    private async void OnConsultarCustomClick(object sender, RoutedEventArgs e)
    {
        _desdeActual = DateOnly.FromDateTime(DesdePicker.Date.DateTime);
        _hastaActual = DateOnly.FromDateTime(HastaPicker.Date.DateTime);
        await CargarOrdenesAsync();
    }

    private async void OnFiltroChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_cargandoFiltros)
            return;

        await CargarOrdenesAsync();
    }

    private async void OnEstadoFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string estado)
            return;

        _estadoFiltro = estado;
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];
        EstTodasBtn.Style = _estadoFiltro == "" ? active : normal;
        EstPendienteBtn.Style = _estadoFiltro == "PENDIENTE" ? active : normal;
        EstEnviadaBtn.Style = _estadoFiltro == "ENVIADA" ? active : normal;
        EstRecibidaBtn.Style = _estadoFiltro == "RECIBIDA" ? active : normal;
        EstCanceladaBtn.Style = _estadoFiltro == "CANCELADA" ? active : normal;

        await CargarOrdenesAsync();
    }

    private async Task CargarOrdenesAsync()
    {
        StatusBar.IsOpen = false;
        PeriodoResumenText.Text = $"Periodo consultado: {_desdeActual:dd/MM/yyyy} — {_hastaActual:dd/MM/yyyy}";

        var proveedorId = (ProveedorFiltroBox.SelectedItem as ProveedorFilterOption)?.ProveedorId;
        var estado = string.IsNullOrWhiteSpace(_estadoFiltro) ? null : _estadoFiltro;

        var res = await _vm.ListarOrdenesAsync(_desdeActual, _hastaActual, proveedorId, estado);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "Error al consultar órdenes.", InfoBarSeverity.Error);
            return;
        }

        _ordenesActuales = res.Value!;
        KpiTotalOrdenes.Text = _ordenesActuales.Count.ToString();
        KpiMontoEstimado.Text = _ordenesActuales.Sum(o => o.TotalEstimado).ToString("C2");
        KpiAbiertas.Text = _ordenesActuales.Count(o => o.Estado is "PENDIENTE" or "ENVIADA" or "PARCIAL").ToString();

        var rows = _ordenesActuales.Select(o => new OrdenRowItem(o)).ToList();
        OrdersList.ItemsSource = rows;

        if (rows.Count > 0)
        {
            OrdersList.SelectedIndex = 0;
        }
        else
        {
            _seleccionada = null;
            DetalleTituloText.Text = "Detalle de Orden de Compra";
            DetalleSubtituloText.Text = "No hay órdenes para los filtros seleccionados.";
            DetallePartidasList.ItemsSource = null;
            ActualizarEstadoBotones(false);
        }
    }

    private void OnOrderSelected(object sender, SelectionChangedEventArgs e)
    {
        if (OrdersList.SelectedItem is not OrdenRowItem row)
        {
            _seleccionada = null;
            ActualizarEstadoBotones(false);
            return;
        }

        _seleccionada = row.Dto;
        var local = DateTime.SpecifyKind(_seleccionada.FechaEmisionUtc, DateTimeKind.Utc).ToLocalTime();
        var entrega = _seleccionada.FechaEstimadaEntrega.HasValue
            ? _seleccionada.FechaEstimadaEntrega.Value.ToString("dd/MM/yyyy")
            : "Sin fecha";

        DetalleTituloText.Text = $"{_seleccionada.FolioOrden} — {_seleccionada.ProveedorNombre}";
        DetalleSubtituloText.Text =
            $"Emitida: {local:dd/MM/yyyy HH:mm} · Entrega est.: {entrega} · Estado: {_seleccionada.Estado} · Total: {_seleccionada.TotalEstimado:C2}" +
            (string.IsNullOrWhiteSpace(_seleccionada.Observaciones) ? string.Empty : $"\nObs.: {_seleccionada.Observaciones}");

        DetallePartidasList.ItemsSource = _seleccionada.Detalles.Select(d => new DetalleOrdenRow(d)).ToList();
        ActualizarEstadoBotones(true);
    }

    private void ActualizarEstadoBotones(bool enabled)
    {
        MarcarEnviadaBtn.IsEnabled = enabled;
        MarcarRecibidaBtn.IsEnabled = enabled;
        CancelarOrdenBtn.IsEnabled = enabled;
    }

    private async void OnEnviadaClick(object sender, RoutedEventArgs e) => await CambiarEstadoAsync("ENVIADA");
    private async void OnRecibidaClick(object sender, RoutedEventArgs e) => await CambiarEstadoAsync("RECIBIDA");
    private async void OnCancelarClick(object sender, RoutedEventArgs e) => await CambiarEstadoAsync("CANCELADA");

    private async Task CambiarEstadoAsync(string estado)
    {
        if (_seleccionada is null)
            return;

        var res = await _vm.CambiarEstadoAsync(_seleccionada.OrdenCompraId, estado);
        if (res.IsFailure)
        {
            ShowStatus(res.ErrorMessage ?? "No se pudo actualizar el estado.", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Orden {_seleccionada.FolioOrden} actualizada a {estado}.", InfoBarSeverity.Success);
        await CargarOrdenesAsync();
    }

    private async void OnCsvClick(object sender, RoutedEventArgs e)
    {
        var path = await _vm.ExportarCsvAsync(_desdeActual, _hastaActual, _ordenesActuales);
        ShowStatus($"CSV exportado en: {path}", InfoBarSeverity.Success);
    }

    private async void OnPdfClick(object sender, RoutedEventArgs e)
    {
        var path = await _vm.ExportarPdfAsync(_desdeActual, _hastaActual, _ordenesActuales);
        ShowStatus($"PDF exportado en: {path}", InfoBarSeverity.Success);
    }

    private void ActualizarEstiloBotonesPeriodo(string activeTag)
    {
        var active = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchPeriodButtonStyle"];

        PeriodHoyBtn.Style = activeTag == "HOY" ? active : normal;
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

    private sealed class OrdenRowItem
    {
        public OrdenRowItem(OrdenCompraDto dto)
        {
            Dto = dto;
            FolioOrden = dto.FolioOrden;
            ProveedorNombre = dto.ProveedorNombre;
            var local = DateTime.SpecifyKind(dto.FechaEmisionUtc, DateTimeKind.Utc).ToLocalTime();
            SubtituloTexto = $"{local:dd/MM/yyyy HH:mm} · {dto.Detalles.Count} partida(s)";
            TotalTexto = dto.TotalEstimado.ToString("C2");
            Estado = dto.Estado;
            EstadoBrush = (Brush)Application.Current.Resources[dto.Estado switch
            {
                "RECIBIDA" => "SuccessBrush",
                "CANCELADA" => "DangerBrush",
                "ENVIADA" => "AccentPrimaryBrush",
                _ => "WarningBrush"
            }];
        }

        public OrdenCompraDto Dto { get; }
        public string FolioOrden { get; }
        public string ProveedorNombre { get; }
        public string SubtituloTexto { get; }
        public string TotalTexto { get; }
        public string Estado { get; }
        public Brush EstadoBrush { get; }
    }

    private sealed class DetalleOrdenRow
    {
        public DetalleOrdenRow(DetalleOrdenCompraDto dto)
        {
            CodigoProducto = dto.CodigoProducto;
            ProductoNombre = dto.ProductoNombre;
            CantidadCostoTexto = $"{dto.CantidadSolicitada:0.###} × {dto.CostoUnitarioEstimado:C2}";
            SubtotalTexto = dto.SubtotalEstimado.ToString("C2");
        }

        public string CodigoProducto { get; }
        public string ProductoNombre { get; }
        public string CantidadCostoTexto { get; }
        public string SubtotalTexto { get; }
    }
}
