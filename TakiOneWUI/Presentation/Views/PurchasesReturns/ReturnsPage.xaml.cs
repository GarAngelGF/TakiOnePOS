using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.ViewModels.PurchasesReturns;

namespace TakiOneWUI.Presentation.Views.PurchasesReturns;

public sealed partial class ReturnsPage : Page
{
    private readonly ReturnsViewModel _vm;

    public ReturnsPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<ReturnsViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await CargarAsync();

    private async Task CargarAsync()
    {
        var devs = await _vm.ListarDevolucionesAsync();
        if (devs.IsSuccess)
            DevolucionesList.ItemsSource = devs.Value!.Select(d => new DevolucionRowItem(d)).ToList();
    }

    private async void OnRegistrarDevolucionClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        var tipo = (TipoDevBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "CLIENTE_VENTA";

        if (!long.TryParse(DevDocIdBox.Text?.Trim(), out var docId) || docId <= 0 ||
            !TryParseDecimal(DevCantBox.Text, out var cant) || cant <= 0m ||
            !TryParseDecimal(DevMontoBox.Text, out var monto) || monto < 0m)
        {
            ShowStatus("Verifica el ID de documento, la cantidad y el monto unitario.", InfoBarSeverity.Warning);
            return;
        }

        RegistrarDevBtn.IsEnabled = false;
        try
        {
            var res = await _vm.RegistrarDevolucionAsync(
                tipo,
                docId,
                DevCodigoBox.Text,
                cant,
                monto,
                ReingresaCheck.IsChecked == true,
                AfectaCajaCheck.IsChecked == true,
                DevMotivoBox.Text);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            TipoDevBox.SelectedIndex = 0;
            DevDocIdBox.Text = string.Empty;
            DevCodigoBox.Text = string.Empty;
            DevCantBox.Text = "1";
            DevMontoBox.Text = "0";
            DevMotivoBox.Text = string.Empty;
            ReingresaCheck.IsChecked = true;
            AfectaCajaCheck.IsChecked = true;
            _vm.LimpiarFormulario();
            ShowStatus($"Devolución #{res.Value!.DevolucionId} registrada por {res.Value.MontoReembolsado:C2}.", InfoBarSeverity.Success);
            await CargarAsync();
            DevDocIdBox.Focus(FocusState.Programmatic);
        }
        finally
        {
            RegistrarDevBtn.IsEnabled = true;
        }
    }

    private static bool TryParseDecimal(string? raw, out decimal value)
    {
        var t = raw?.Trim() ?? string.Empty;
        return decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out value)
            || decimal.TryParse(t, NumberStyles.Any, CultureInfo.CurrentCulture, out value);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }

    private sealed class DevolucionRowItem
    {
        public DevolucionRowItem(DevolucionDto dto)
        {
            var local = DateTime.SpecifyKind(dto.FechaDevolucionUtc, DateTimeKind.Utc).ToLocalTime();
            FolioTexto = $"Dev #{dto.DevolucionId}";
            TipoTexto = dto.TipoDevolucion;
            Motivo = dto.Motivo;
            FechaTexto = $"{local:dd/MM/yyyy HH:mm}" + (dto.AfectaCajaEfectivo ? " · Afectó efectivo en caja" : " · Sin afectación de caja");
            MontoTexto = dto.MontoReembolsado.ToString("C2");
        }

        public string FolioTexto { get; }
        public string TipoTexto { get; }
        public string Motivo { get; }
        public string FechaTexto { get; }
        public string MontoTexto { get; }
    }
}
