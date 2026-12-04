using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Auth.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Settings;
using TakiOneWUI.Shared.Constants;

namespace TakiOneWUI.Presentation.Views.Settings;

public sealed partial class HardwareSettingsPage : Page
{
    private readonly HardwareSettingsViewModel _vm;
    private readonly INavigationService _navigation;
    private CajaConfigDto? _cajaActual;
    private string? _logoRutaActual;

    public HardwareSettingsPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<HardwareSettingsViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        StartupCheck.IsChecked = _vm.InicioAutomaticoHabilitado;
        HuellaText.Text = $"Huella hardware: {_vm.HuellaHardware}";

        var cajaRes = await _vm.ObtenerCajaLocalAsync();
        if (cajaRes.IsSuccess)
        {
            _cajaActual = cajaRes.Value!;
            AutoPrintCheck.IsChecked = _cajaActual.ImprimirTicketAutomatico;
            AnchoPapelBox.SelectedIndex = _cajaActual.AnchoPapelMm == 58 ? 0 : 1;

            TecladoModoBox.SelectedIndex = _cajaActual.TecladoVirtualModo switch
            {
                EstadosConstants.TecladoVirtual.SoloNumerico => 1,
                EstadosConstants.TecladoVirtual.Desactivado => 2,
                _ => 0
            };
            MostrarPadNumericoCheck.IsChecked = _cajaActual.MostrarPadNumericoPos;
            MostrarCuadriculaCheck.IsChecked = _cajaActual.MostrarCuadriculaRapidaPos;
            ColumnasCuadriculaBox.SelectedIndex = Math.Clamp(_cajaActual.ColumnasCuadriculaPos - 3, 0, 7);

            CargarImpresorasDetectadas(_cajaActual.ImpresoraNombre);
        }
        else
        {
            CargarImpresorasDetectadas(null);
        }

        // Cargar configuración del negocio (regla de redondeo visible para todos los ADMIN + políticas exclusivas para Principal)
        PrincipalAdminSection.Visibility = _vm.EsAdministradorPrincipal
            ? Visibility.Visible
            : Visibility.Collapsed;

        var negRes = await _vm.ObtenerNegocioAsync();
        if (negRes.IsSuccess && negRes.Value is not null)
        {
            var neg = negRes.Value;
            AplicarSeleccionRedondeoUi(neg.ModoRedondeoPrecio);

            if (_vm.EsAdministradorPrincipal)
            {
                PermitirAperturaManualCheck.IsChecked = neg.PermitirAperturaCajonSinVenta;
                TicketEncabezadoBox.Text = neg.TicketEncabezadoTexto ?? string.Empty;
                TicketPieBox.Text = neg.TicketPieTexto ?? string.Empty;
                _logoRutaActual = neg.LogoImagenRuta;
                IncluirLogoEnTicketCheck.IsChecked = neg.IncluirLogoEnTicket;
                ActualizarVistaPreviaLogo();
            }
        }

        var lic = await _vm.ValidarLicenciaAsync();
        if (lic.IsSuccess)
            LicenciaText.Text = $"Licencia: {lic.Value!.PlanTipo} ({lic.Value.Estado}) — {lic.Value.Mensaje}";
    }

    private void OnRefreshPrintersClick(object sender, RoutedEventArgs e)
    {
        var seleccionPrevia = ImpresoraComboBox.SelectedItem as string ?? _cajaActual?.ImpresoraNombre;
        CargarImpresorasDetectadas(seleccionPrevia);
        ShowStatus("Lista de impresoras detectadas actualizada.", InfoBarSeverity.Informational);
    }

    private void CargarImpresorasDetectadas(string? nombreActual)
    {
        var impresoras = _vm.ListarImpresorasInstaladas();
        ImpresoraComboBox.ItemsSource = impresoras;

        if (!string.IsNullOrWhiteSpace(nombreActual))
        {
            var match = impresoras.FirstOrDefault(p => string.Equals(p, nombreActual, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                ImpresoraComboBox.SelectedItem = match;
                return;
            }
        }

        ImpresoraComboBox.SelectedIndex = impresoras.Count > 0 ? 0 : -1;
    }

    private async void OnGuardarCajaClick(object sender, RoutedEventArgs e)
    {
        if (_cajaActual is null) return;

        var impresoraSeleccionada = ImpresoraComboBox.SelectedItem as string;
        short ancho = AnchoPapelBox.SelectedIndex == 0 ? (short)58 : (short)80;
        var tecladoModo = (TecladoModoBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? EstadosConstants.TecladoVirtual.Completo;
        var cols = (byte)Math.Clamp(ColumnasCuadriculaBox.SelectedIndex + 3, 3, 10);

        var res = await _vm.GuardarCajaSimplificadaAsync(
            _cajaActual,
            _cajaActual.NombreCaja,
            impresoraSeleccionada,
            ancho,
            AutoPrintCheck.IsChecked == true,
            tecladoModo,
            MostrarPadNumericoCheck.IsChecked == true,
            MostrarCuadriculaCheck.IsChecked == true,
            cols);

        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        _cajaActual = res.Value;
        ShowStatus("Configuración de impresora, teclado virtual y cuadrícula guardada y aplicada.", InfoBarSeverity.Success);
    }

    private void AplicarSeleccionRedondeoUi(string? modo)
    {
        RoundEntero30Radio.IsChecked = string.Equals(modo, EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30, StringComparison.OrdinalIgnoreCase);
        RoundMedio50Radio.IsChecked = string.Equals(modo, EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50, StringComparison.OrdinalIgnoreCase);
        RoundNoneRadio.IsChecked = RoundEntero30Radio.IsChecked != true && RoundMedio50Radio.IsChecked != true;
    }

    private async void OnGuardarRedondeoClick(object sender, RoutedEventArgs e)
    {
        var modo = RoundEntero30Radio.IsChecked == true
            ? EstadosConstants.ModoRedondeoPrecio.RedondeoEntero30
            : RoundMedio50Radio.IsChecked == true
                ? EstadosConstants.ModoRedondeoPrecio.RedondeoMedio50
                : EstadosConstants.ModoRedondeoPrecio.SinRedondeo;

        GuardarRedondeoBtn.IsEnabled = false;
        try
        {
            var res = await _vm.GuardarModoRedondeoPrecioAsync(modo);
            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            ShowStatus("Regla de redondeo de precios guardada y aplicada al catálogo e importaciones.", InfoBarSeverity.Success);
        }
        finally
        {
            GuardarRedondeoBtn.IsEnabled = true;
        }
    }

    private void OnAbrirImportarExcelClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<ExcelInventoryImportPage>();

    private async void OnSelectLogoClick(object sender, RoutedEventArgs e)
    {
        if (!_vm.EsAdministradorPrincipal)
            return;

        var picked = await ImagePickerHelper.PickImageFilePathAsync();
        if (string.IsNullOrWhiteSpace(picked))
            return;

        var saved = await _vm.GuardarLogoLocalAsync(picked, _logoRutaActual);
        if (saved.IsFailure)
        {
            ShowStatus(saved.ErrorMessage ?? "No se pudo guardar el logo.", InfoBarSeverity.Error);
            return;
        }

        _logoRutaActual = saved.Value;
        ActualizarVistaPreviaLogo();
        ShowStatus("Logo cargado en disco local. Pulsa 'Guardar Políticas, Logo y Textos de Ticket' para aplicar.", InfoBarSeverity.Informational);
    }

    private void OnRemoveLogoClick(object sender, RoutedEventArgs e)
    {
        if (!_vm.EsAdministradorPrincipal)
            return;

        if (!string.IsNullOrWhiteSpace(_logoRutaActual))
            _vm.EliminarLogoLocalSiExiste(_logoRutaActual);

        _logoRutaActual = null;
        IncluirLogoEnTicketCheck.IsChecked = false;
        ActualizarVistaPreviaLogo();
        ShowStatus("Logo removido. Guarda los cambios para confirmar.", InfoBarSeverity.Informational);
    }

    private async void OnGuardarAdminPrincipalClick(object sender, RoutedEventArgs e)
    {
        if (!_vm.EsAdministradorPrincipal)
            return;

        GuardarAdminPrincipalBtn.IsEnabled = false;
        try
        {
            var res = await _vm.GuardarConfiguracionAdminPrincipalAsync(
                PermitirAperturaManualCheck.IsChecked == true,
                TicketEncabezadoBox.Text,
                TicketPieBox.Text,
                _logoRutaActual,
                IncluirLogoEnTicketCheck.IsChecked == true);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            var updated = res.Value!;
            _logoRutaActual = updated.LogoImagenRuta;
            IncluirLogoEnTicketCheck.IsChecked = updated.IncluirLogoEnTicket;
            ActualizarVistaPreviaLogo();

            ShowStatus("Políticas del cajón, logo y textos predeterminados del ticket guardados.", InfoBarSeverity.Success);
        }
        finally
        {
            GuardarAdminPrincipalBtn.IsEnabled = true;
        }
    }

    private void ActualizarVistaPreviaLogo()
    {
        var absPath = _vm.ResolverRutaLogo(_logoRutaActual);
        var bmp = ImagePickerHelper.TryLoadBitmapImage(absPath, decodePixelWidth: 200);
        LogoPreviewImage.Source = bmp;
        LogoPlaceholderText.Visibility = bmp is null ? Visibility.Visible : Visibility.Collapsed;
        RemoveLogoBtn.IsEnabled = !string.IsNullOrWhiteSpace(_logoRutaActual);
    }

    private void OnStartupToggleClick(object sender, RoutedEventArgs e)
    {
        var res = _vm.ConfigurarInicioAutomatico(StartupCheck.IsChecked == true);
        ShowStatus(res.IsSuccess ? "Configuración de inicio con Windows actualizada." : res.ErrorMessage ?? "Error.",
            res.IsSuccess ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        var res = await _vm.VerificarActualizacionesAsync();
        ShowStatus(res.IsSuccess ? $"Versión actual {res.Value!.VersionActual}: {res.Value.Notas}" : res.ErrorMessage ?? "Error",
            res.IsSuccess ? InfoBarSeverity.Informational : InfoBarSeverity.Warning);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
