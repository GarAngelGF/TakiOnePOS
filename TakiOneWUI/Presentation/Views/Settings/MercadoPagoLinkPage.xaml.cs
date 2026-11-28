using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Infrastructure.MercadoPago.Gateway;
using TakiOneWUI.Presentation.ViewModels.Settings;
using Windows.System;

namespace TakiOneWUI.Presentation.Views.Settings;

public sealed partial class MercadoPagoLinkPage : Page
{
    private readonly MercadoPagoLinkViewModel _vm;
    private CancellationTokenSource? _oauthCts;
    private string? _activeStoreIdMp;
    private string? _activePosIdMp;

    public MercadoPagoLinkPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<MercadoPagoLinkViewModel>();
        StoreNameBox.Text = _vm.NombreSucursalActual;
        PosNameBox.Text = _vm.NombreCajaActual;
    }

    private async void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        if (!_vm.EsAdministrador)
        {
            ConnectButton.IsEnabled = false;
            ShowStatus("Solo usuarios con rol ADMIN pueden administrar Mercado Pago Point.", InfoBarSeverity.Warning);
            return;
        }

        await RefrescarEstadoCuentaAsync();
    }

    private async void OnConectarClick(object sender, RoutedEventArgs e)
    {
        _oauthCts?.Cancel();
        _oauthCts = new CancellationTokenSource();

        SetOAuthBusy(true);
        ShowStatus("Iniciando vinculación OAuth 2.0 + PKCE en el servidor seguro...", InfoBarSeverity.Informational);

        var res = await _vm.ConectarConMercadoPagoAsync(
            async uri => await Launcher.LaunchUriAsync(uri),
            _oauthCts.Token);

        SetOAuthBusy(false);

        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Cuenta Mercado Pago #{res.Value!.MpUserId} vinculada. Continúa con el Paso 2 (Sucursal, Caja y Terminal Point).", InfoBarSeverity.Success);
        await RefrescarEstadoCuentaAsync();
    }

    private void OnCancelarOAuthClick(object sender, RoutedEventArgs e)
    {
        _oauthCts?.Cancel();
        SetOAuthBusy(false);
        ShowStatus("Espera de vinculación cancelada.", InfoBarSeverity.Warning);
    }

    private async void OnActualizarEstadoClick(object sender, RoutedEventArgs e) =>
        await RefrescarEstadoCuentaAsync();

    private async void OnRenovarTokenClick(object sender, RoutedEventArgs e)
    {
        var res = await _vm.RenovarTokenAhoraAsync();
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        AplicarEstadoCuenta(res.Value!);
        ShowStatus("Token OAuth renovado correctamente mediante refresh_token.", InfoBarSeverity.Success);
    }

    private async void OnDesvincularClick(object sender, RoutedEventArgs e)
    {
        var res = await _vm.DesvincularCuentaAsync();
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus("Cuenta Mercado Pago desvinculada y terminales desactivadas.", InfoBarSeverity.Warning);
        await RefrescarEstadoCuentaAsync();
    }

    private async void OnCargarStoresPosClick(object sender, RoutedEventArgs e)
    {
        var storesRes = await _vm.ListarSucursalesMpAsync();
        if (storesRes.IsFailure)
        {
            ShowStatus($"{storesRes.ErrorCode}: {storesRes.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ExistingStoreCombo.ItemsSource = storesRes.Value;
        var linkedStore = storesRes.Value!.FirstOrDefault(s => s.VinculadaEnLocal);
        if (linkedStore is not null)
        {
            _activeStoreIdMp = linkedStore.StoreIdMp;
            SelectedStoreText.Text = $"Store activa: {linkedStore.Nombre} (store_id={linkedStore.StoreIdMp}, external_id={linkedStore.ExternalStoreId})";
        }

        var posRes = await _vm.ListarCajasPosMpAsync(_activeStoreIdMp);
        if (posRes.IsSuccess)
        {
            ExistingPosCombo.ItemsSource = posRes.Value;
            var linkedPos = posRes.Value!.FirstOrDefault(p => p.VinculadaEnLocal);
            if (linkedPos is not null)
            {
                _activePosIdMp = linkedPos.PosIdMp;
                PosQrInfoText.Text = $"POS activo: {linkedPos.Nombre} (pos_id={linkedPos.PosIdMp}, external_id={linkedPos.ExternalPosId})\nQR: {linkedPos.QrImageUrl ?? linkedPos.QrData ?? "(no devuelto)"}";
            }
        }

        ShowStatus($"Se cargaron {storesRes.Value!.Count} sucursal(es) de Mercado Pago.", InfoBarSeverity.Success);
    }

    private async void OnCrearVincularStoreClick(object sender, RoutedEventArgs e)
    {
        var selectedExisting = ExistingStoreCombo.SelectedItem as MpStoreDto;
        var res = await _vm.CrearOVincularSucursalMpAsync(
            selectedExisting?.StoreIdMp,
            StoreNameBox.Text,
            StreetNumberBox.Text,
            StreetNameBox.Text,
            CityNameBox.Text,
            StateNameBox.Text);

        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        var store = res.Value!;
        _activeStoreIdMp = store.StoreIdMp;
        SelectedStoreText.Text = $"Store activa: {store.Nombre} (store_id={store.StoreIdMp}, external_id={store.ExternalStoreId})";
        ShowStatus("Sucursal (Store) creada/vinculada correctamente en Mercado Pago.", InfoBarSeverity.Success);
    }

    private async void OnCrearVincularPosClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_activeStoreIdMp))
        {
            ShowStatus("Primero crea o selecciona una Sucursal (Store) de Mercado Pago.", InfoBarSeverity.Warning);
            return;
        }

        var selectedExisting = ExistingPosCombo.SelectedItem as MpPosDto;
        var res = await _vm.CrearOVincularCajaPosMpAsync(_activeStoreIdMp, selectedExisting?.PosIdMp, PosNameBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        var pos = res.Value!;
        _activePosIdMp = pos.PosIdMp;
        PosQrInfoText.Text = $"POS activo: {pos.Nombre} (pos_id={pos.PosIdMp}, external_id={pos.ExternalPosId})\nQR: {pos.QrImageUrl ?? pos.QrData ?? "(generado en MP)"}";
        ShowStatus("Caja (POS) creada/vinculada. Ahora asocia tu terminal Point en la app de Mercado Pago y pulsa 'Detectar terminales Point'.", InfoBarSeverity.Success);
    }

    private async void OnDetectarTerminalesClick(object sender, RoutedEventArgs e)
    {
        var res = await _vm.DetectarTerminalesAsync(_activeStoreIdMp, _activePosIdMp);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        TerminalsListView.ItemsSource = res.Value;
        ShowStatus(res.Value!.Count == 0
            ? "No se detectaron terminales Point activas todavía. Verifica haberla asociado en la app de Mercado Pago."
            : $"Se detectaron {res.Value.Count} terminal(es) Point.",
            res.Value.Count == 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
    }

    private async void OnAsignarTerminalClick(object sender, RoutedEventArgs e)
    {
        if (TerminalsListView.SelectedItem is not MpTerminalDto selected)
        {
            ShowStatus("Selecciona primero una terminal de la lista.", InfoBarSeverity.Warning);
            return;
        }

        var res = await _vm.AsignarTerminalACajaActualAsync(selected.DeviceId, TerminalAliasBox.Text);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Terminal {res.Value!.DeviceId} asignada a {_vm.NombreCajaActual}.", InfoBarSeverity.Success);
    }

    private async void OnCambiarModoClick(object sender, RoutedEventArgs e)
    {
        if (TerminalsListView.SelectedItem is not MpTerminalDto selected)
        {
            ShowStatus("Selecciona primero una terminal de la lista.", InfoBarSeverity.Warning);
            return;
        }

        var mode = (OperatingModeCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "PDV";
        var res = await _vm.CambiarModoOperacionAsync(selected.DeviceId, mode);
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }

        ShowStatus($"Modo de operación actualizado a {res.Value!.ModoOperacion} para {res.Value.DeviceId}.", InfoBarSeverity.Success);
    }

    private async Task RefrescarEstadoCuentaAsync()
    {
        var res = await _vm.ObtenerEstadoCuentaAsync();
        if (res.IsFailure)
        {
            AccountSummaryText.Text = $"Sin conexión al backend TakiOne.MpGateway.Api ({res.ErrorMessage}). Inicia TakiOne.MpGateway.Api para vincular Mercado Pago.";
            PointOnboardingPanel.Visibility = Visibility.Collapsed;
            return;
        }

        AplicarEstadoCuenta(res.Value!);
    }

    private void AplicarEstadoCuenta(LinkedAccountStatusDto status)
    {
        if (!status.Vinculada)
        {
            AccountSummaryText.Text = string.IsNullOrWhiteSpace(status.EstadoVinculacion)
                ? "Estado: No hay ninguna cuenta de Mercado Pago vinculada."
                : $"Estado: {status.EstadoVinculacion} (Requiere volver a conectar con Mercado Pago).";
            ConnectButton.Content = "Conectar con Mercado Pago";
            RefreshTokenButton.Visibility = Visibility.Collapsed;
            RevokeButton.Visibility = Visibility.Collapsed;
            PointOnboardingPanel.Visibility = Visibility.Collapsed;
            return;
        }

        var envLabel = status.LiveMode ? "Producción" : "Prueba / Sandbox";
        AccountSummaryText.Text =
            $"Estado: {status.EstadoVinculacion} ({envLabel} | Site: {status.SiteId ?? "MLM"})\n" +
            $"MP User ID: {status.MpUserId} | Titular: {status.NombreTitularMp ?? "-"} | Correo: {status.CorreoCuentaMp ?? "-"}\n" +
            $"Autorizada (UTC): {status.FechaAutorizacionUtc:yyyy-MM-dd HH:mm} | Último refresh: {status.UltimoRefreshUtc:yyyy-MM-dd HH:mm} | Expira: {status.TokenExpiraEnUtc:yyyy-MM-dd HH:mm}";

        ConnectButton.Content = "Reconectar con Mercado Pago";
        RefreshTokenButton.Visibility = Visibility.Visible;
        RevokeButton.Visibility = Visibility.Visible;
        PointOnboardingPanel.Visibility = Visibility.Visible;
    }

    private void SetOAuthBusy(bool busy)
    {
        ConnectButton.IsEnabled = !busy;
        CancelOAuthButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        WaitingPanel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
