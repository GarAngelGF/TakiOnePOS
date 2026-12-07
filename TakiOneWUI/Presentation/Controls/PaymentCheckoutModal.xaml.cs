using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Constants;
using TakiOneWUI.Shared.Context;
using Windows.System;

namespace TakiOneWUI.Presentation.Controls;

public sealed partial class PaymentCheckoutModal : UserControl
{
    private TaskCompletionSource<PaymentCheckoutResult?>? _tcs;
    private PaymentCheckoutRequest? _request;
    private string _metodoSeleccionado = MetodosPagoConstants.Efectivo;
    private ISessionContext? _session;

    public PaymentCheckoutModal()
    {
        InitializeComponent();
    }

    public void ConfigureSession(ISessionContext session)
    {
        _session = session;
    }

    public Task<PaymentCheckoutResult?> ShowAsync(PaymentCheckoutRequest request)
    {
        _tcs?.TrySetResult(null);

        _request = request;
        _tcs = new TaskCompletionSource<PaymentCheckoutResult?>(TaskCreationOptions.RunContinuationsAsynchronously);

        ModalTitleText.Text = request.Titulo;
        CancelBtn.Content = request.EtiquetaCancelar;
        ConfirmBtn.Content = request.EtiquetaConfirmar;

        _metodoSeleccionado = MetodosPagoConstants.Efectivo;
        TotalText.Text = request.TotalACobrar.ToString("C2");
        CashInput.Text = string.Empty;
        ExternalRefBox.Text = string.Empty;
        ErrorBar.IsOpen = false;

        var mostrarNumPad = _session?.DebeMostrarNumPadPos ?? true;
        CheckoutNumPad.Visibility = mostrarNumPad ? Visibility.Visible : Visibility.Collapsed;

        AplicarEstiloMetodo();
        RecalcularCambio();

        Visibility = Visibility.Visible;
        ActualizarDisposicionModal(ActualWidth);
        CashInput.Focus(FocusState.Programmatic);
        return _tcs.Task;
    }

    private void OnModalSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ActualizarDisposicionModal(e.NewSize.Width);
    }

    private void ActualizarDisposicionModal(double modalWidth)
    {
        if (NumPadColumn is null || LeftCheckoutStack is null || CheckoutNumPad is null || ConfirmBtn is null)
            return;

        var mostrarNumPad = _session?.DebeMostrarNumPadPos ?? true;
        if (!mostrarNumPad)
        {
            NumPadColumn.Width = new GridLength(0);
            Grid.SetRow(LeftCheckoutStack, 1);
            Grid.SetColumn(LeftCheckoutStack, 0);
            Grid.SetColumnSpan(LeftCheckoutStack, 2);
            Grid.SetRow(ConfirmBtn, 2);
            return;
        }

        var w = modalWidth > 0 ? modalWidth : 880;
        if (w < 760)
        {
            NumPadColumn.Width = new GridLength(0);
            Grid.SetRow(LeftCheckoutStack, 1);
            Grid.SetColumn(LeftCheckoutStack, 0);
            Grid.SetColumnSpan(LeftCheckoutStack, 2);

            Grid.SetRow(CheckoutNumPad, 2);
            Grid.SetColumn(CheckoutNumPad, 0);
            Grid.SetColumnSpan(CheckoutNumPad, 2);
            CheckoutNumPad.MaxHeight = 290;

            Grid.SetRow(ConfirmBtn, 3);
            ModalCardBorder.Padding = new Thickness(14);
        }
        else
        {
            var padW = Math.Clamp(Math.Round(w * 0.34), 250, 320);
            NumPadColumn.Width = new GridLength(padW);
            Grid.SetRow(LeftCheckoutStack, 1);
            Grid.SetColumn(LeftCheckoutStack, 0);
            Grid.SetColumnSpan(LeftCheckoutStack, 1);

            Grid.SetRow(CheckoutNumPad, 1);
            Grid.SetColumn(CheckoutNumPad, 1);
            Grid.SetColumnSpan(CheckoutNumPad, 1);
            CheckoutNumPad.MaxHeight = double.PositiveInfinity;

            Grid.SetRow(ConfirmBtn, 2);
            ModalCardBorder.Padding = new Thickness(w < 960 ? 18 : 24);
        }
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        var pending = _tcs;
        _tcs = null;
        pending?.TrySetResult(null);
    }

    private void OnSelectMethodClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string metodo)
        {
            _metodoSeleccionado = metodo;
            ErrorBar.IsOpen = false;
            AplicarEstiloMetodo();
            RecalcularCambio();
        }
    }

    private void AplicarEstiloMetodo()
    {
        var primary = (Style)Application.Current.Resources["TouchPrimaryButtonStyle"];
        var normal = (Style)Application.Current.Resources["TouchButtonStyle"];

        PayMethodCashBtn.Style = _metodoSeleccionado == MetodosPagoConstants.Efectivo ? primary : normal;
        PayMethodMpBtn.Style = _metodoSeleccionado == MetodosPagoConstants.TarjetaMercadoPago ? primary : normal;
        PayMethodTransferBtn.Style = _metodoSeleccionado == MetodosPagoConstants.Transferencia ? primary : normal;

        var esEfectivo = _metodoSeleccionado == MetodosPagoConstants.Efectivo;
        var permitirRef = _request?.MostrarReferenciaExterna ?? true;

        CashPanel.Visibility = esEfectivo ? Visibility.Visible : Visibility.Collapsed;
        ExternalRefPanel.Visibility = esEfectivo ? Visibility.Collapsed : Visibility.Visible;
        ExternalRefBox.Visibility = permitirRef ? Visibility.Visible : Visibility.Collapsed;
        ExternalHintText.Text = _metodoSeleccionado == MetodosPagoConstants.TarjetaMercadoPago
            ? "Envía o verifica el cobro en tu terminal Mercado Pago Point y pulsa confirmar."
            : "Confirma la recepción de la transferencia bancaria y pulsa confirmar.";
        CheckoutNumPad.IsEnabled = esEfectivo;
    }

    private void OnQuickCashClick(object sender, RoutedEventArgs e)
    {
        if (_request is null || sender is not Button btn || btn.Tag is not string tag)
            return;

        CashInput.Text = tag == "EXACT"
            ? _request.TotalACobrar.ToString("0.00", CultureInfo.InvariantCulture)
            : tag;
    }

    private void OnCashInputChanged(object sender, TextChangedEventArgs e) =>
        RecalcularCambio();

    private void OnCashInputKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            IntentarConfirmar();
            e.Handled = true;
        }
    }

    private void OnNumPadKey(object? sender, string key)
    {
        if (key == "." && (CashInput.Text?.Contains('.') == true))
            return;
        CashInput.Text = (CashInput.Text ?? string.Empty) + key;
    }

    private void OnNumPadBackspace(object? sender, EventArgs e)
    {
        if (!string.IsNullOrEmpty(CashInput.Text))
            CashInput.Text = CashInput.Text[..^1];
    }

    private void OnNumPadClear(object? sender, EventArgs e) =>
        CashInput.Text = string.Empty;

    private void OnNumPadEnter(object? sender, EventArgs e) =>
        IntentarConfirmar();

    private void OnConfirmClick(object sender, RoutedEventArgs e) =>
        IntentarConfirmar();

    private void RecalcularCambio()
    {
        var total = _request?.TotalACobrar ?? 0m;
        if (_metodoSeleccionado != MetodosPagoConstants.Efectivo)
        {
            ReceivedText.Text = total.ToString("C2");
            ChangeLabel.Text = "CAMBIO";
            ChangeText.Text = "$0.00";
            ChangeText.Foreground = (Brush)Application.Current.Resources["SuccessBrush"];
            ConfirmBtn.IsEnabled = total > 0m;
            return;
        }

        TryParseAmount(CashInput.Text, out var recibido);
        ReceivedText.Text = recibido.ToString("C2");

        var diff = Math.Round(recibido - total, 2, MidpointRounding.AwayFromZero);
        if (diff < 0m)
        {
            ChangeLabel.Text = "FALTA";
            ChangeText.Text = Math.Abs(diff).ToString("C2");
            ChangeText.Foreground = (Brush)Application.Current.Resources["DangerBrush"];
            ConfirmBtn.IsEnabled = false;
        }
        else
        {
            ChangeLabel.Text = "CAMBIO";
            ChangeText.Text = diff.ToString("C2");
            ChangeText.Foreground = (Brush)Application.Current.Resources["SuccessBrush"];
            ConfirmBtn.IsEnabled = total > 0m;
        }
    }

    private void IntentarConfirmar()
    {
        if (_request is null)
            return;

        ErrorBar.IsOpen = false;
        var total = Math.Round(_request.TotalACobrar, 2, MidpointRounding.AwayFromZero);
        decimal? efectivoRecibido = null;
        decimal cambio = 0m;

        if (_metodoSeleccionado == MetodosPagoConstants.Efectivo)
        {
            if (!TryParseAmount(CashInput.Text, out var ef) || ef < total)
            {
                ErrorBar.Message = "El efectivo recibido debe ser igual o mayor al monto a cobrar.";
                ErrorBar.IsOpen = true;
                return;
            }

            efectivoRecibido = Math.Round(ef, 2, MidpointRounding.AwayFromZero);
            cambio = Math.Round(efectivoRecibido.Value - total, 2, MidpointRounding.AwayFromZero);
        }

        var refExt = _request.MostrarReferenciaExterna && !string.IsNullOrWhiteSpace(ExternalRefBox.Text)
            ? ExternalRefBox.Text.Trim()
            : null;

        var result = new PaymentCheckoutResult(
            _metodoSeleccionado,
            total,
            efectivoRecibido,
            cambio,
            refExt);

        Visibility = Visibility.Collapsed;
        var pending = _tcs;
        _tcs = null;
        pending?.TrySetResult(result);
    }

    private static bool TryParseAmount(string? raw, out decimal value)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = 0m;
            return false;
        }

        var trimmed = raw.Trim();
        return decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.InvariantCulture, out value)
            || decimal.TryParse(trimmed, NumberStyles.Any, CultureInfo.CurrentCulture, out value);
    }
}
