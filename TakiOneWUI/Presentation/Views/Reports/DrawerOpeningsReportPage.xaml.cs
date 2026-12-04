using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Reports.DTOs;
using TakiOneWUI.Presentation.ViewModels.Reports;

namespace TakiOneWUI.Presentation.Views.Reports;

public sealed partial class DrawerOpeningsReportPage : Page
{
    private readonly DrawerOpeningsReportViewModel _vm;
    private PeriodoAuditoriaCajon _periodo = PeriodoAuditoriaCajon.Hoy;
    private bool _soloManualesSinVenta;

    public DrawerOpeningsReportPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<DrawerOpeningsReportViewModel>();
        DesdePicker.Date = DateTimeOffset.Now.AddDays(-7);
        HastaPicker.Date = DateTimeOffset.Now;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (!_vm.Session.EsAdministrador)
        {
            StatusBar.Severity = InfoBarSeverity.Error;
            StatusBar.Message = "Esta auditoría está restringida a usuarios con rol Administrador.";
            StatusBar.IsOpen = true;
            return;
        }

        await CargarAsync();
    }

    private async void OnPeriodQuickClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tag)
            return;

        _periodo = tag switch
        {
            "Hoy" => PeriodoAuditoriaCajon.Hoy,
            "Ayer" => PeriodoAuditoriaCajon.Ayer,
            "Semana" => PeriodoAuditoriaCajon.Semana,
            "Mes" => PeriodoAuditoriaCajon.Mes,
            "TresMeses" => PeriodoAuditoriaCajon.TresMeses,
            _ => PeriodoAuditoriaCajon.Personalizado
        };

        ActualizarEstilosPeriodo();
        CustomDatePanel.Visibility = _periodo == PeriodoAuditoriaCajon.Personalizado
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (_periodo != PeriodoAuditoriaCajon.Personalizado)
            await CargarAsync();
    }

    private async void OnApplyCustomRangeClick(object sender, RoutedEventArgs e) =>
        await CargarAsync();

    private async void OnFilterAllClick(object sender, RoutedEventArgs e)
    {
        _soloManualesSinVenta = false;
        ActualizarEstilosFiltroMotivo();
        await CargarAsync();
    }

    private async void OnFilterManualOnlyClick(object sender, RoutedEventArgs e)
    {
        _soloManualesSinVenta = true;
        ActualizarEstilosFiltroMotivo();
        await CargarAsync();
    }

    private void ActualizarEstilosPeriodo()
    {
        var primary = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];

        PeriodHoyBtn.Style = _periodo == PeriodoAuditoriaCajon.Hoy ? primary : normal;
        PeriodAyerBtn.Style = _periodo == PeriodoAuditoriaCajon.Ayer ? primary : normal;
        PeriodSemanaBtn.Style = _periodo == PeriodoAuditoriaCajon.Semana ? primary : normal;
        PeriodMesBtn.Style = _periodo == PeriodoAuditoriaCajon.Mes ? primary : normal;
        PeriodTresMesesBtn.Style = _periodo == PeriodoAuditoriaCajon.TresMeses ? primary : normal;
        PeriodCustomBtn.Style = _periodo == PeriodoAuditoriaCajon.Personalizado ? primary : normal;
    }

    private void ActualizarEstilosFiltroMotivo()
    {
        var primary = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];

        FilterAllBtn.Style = !_soloManualesSinVenta ? primary : normal;
        FilterManualOnlyBtn.Style = _soloManualesSinVenta ? primary : normal;
    }

    private async Task CargarAsync()
    {
        StatusBar.IsOpen = false;
        var desde = DesdePicker.Date?.DateTime;
        var hasta = HastaPicker.Date?.DateTime;

        var res = await _vm.CargarAsync(_periodo, _soloManualesSinVenta, desde, hasta);
        if (res.IsFailure)
        {
            StatusBar.Severity = InfoBarSeverity.Error;
            StatusBar.Message = res.ErrorMessage;
            StatusBar.IsOpen = true;
            return;
        }

        var rep = res.Value!;
        TotalOpeningsText.Text = rep.TotalAperturas.ToString();
        ManualOpeningsText.Text = rep.AperturasManualesSinVenta.ToString();

        var warnBrush = (Brush)Application.Current.Resources["WarningBrush"];
        var normalBrush = (Brush)Application.Current.Resources["TextPrimaryBrush"];

        OpeningsList.ItemsSource = rep.Lineas
            .Select(l => new DrawerOpeningRowItem(l, warnBrush, normalBrush))
            .ToList();
    }

    private sealed class DrawerOpeningRowItem
    {
        public DrawerOpeningRowItem(LineaAperturaCajonDto dto, Brush warningBrush, Brush normalBrush)
        {
            var local = dto.FechaHoraUtc.Kind == DateTimeKind.Local
                ? dto.FechaHoraUtc
                : DateTime.SpecifyKind(dto.FechaHoraUtc, DateTimeKind.Utc).ToLocalTime();

            FechaLocalTexto = local.ToString("dd/MM/yyyy HH:mm:ss");
            NombreCaja = dto.NombreCaja;
            UsuarioNombre = dto.UsuarioNombre;
            CorteTexto = dto.CorteCajaId.HasValue ? $"Corte #{dto.CorteCajaId.Value}" : "Pendiente de corte";
            MotivoLegible = dto.MotivoLegible;
            MotivoColor = string.Equals(dto.MotivoApertura, "MANUAL_SIN_VENTA", StringComparison.OrdinalIgnoreCase)
                ? warningBrush
                : normalBrush;
            DetalleTexto = string.IsNullOrWhiteSpace(dto.Observacion) ? "Sin observación adicional" : dto.Observacion;
            ReferenciaTexto = !string.IsNullOrWhiteSpace(dto.ReferenciaTipo)
                ? (dto.ReferenciaId.HasValue ? $"{dto.ReferenciaTipo} #{dto.ReferenciaId.Value}" : dto.ReferenciaTipo)
                : "Sin referencia";
        }

        public string FechaLocalTexto { get; }
        public string NombreCaja { get; }
        public string UsuarioNombre { get; }
        public string CorteTexto { get; }
        public string MotivoLegible { get; }
        public Brush MotivoColor { get; }
        public string DetalleTexto { get; }
        public string ReferenciaTexto { get; }
    }
}
