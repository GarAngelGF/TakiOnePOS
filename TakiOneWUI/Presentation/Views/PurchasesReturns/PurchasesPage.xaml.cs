using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Modules.Suppliers.DTOs;
using TakiOneWUI.Presentation.ViewModels.PurchasesReturns;

namespace TakiOneWUI.Presentation.Views.PurchasesReturns;

public sealed partial class PurchasesPage : Page
{
    private readonly PurchasesViewModel _vm;

    public PurchasesPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PurchasesViewModel>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await CargarAsync();

    private async Task CargarAsync()
    {
        var provs = await _vm.ListarProveedoresAsync();
        if (provs.IsSuccess)
        {
            ProveedorBox.ItemsSource = provs.Value;
            if (provs.Value!.Count > 0 && ProveedorBox.SelectedIndex < 0)
                ProveedorBox.SelectedIndex = 0;
        }

        var compras = await _vm.ListarComprasAsync();
        if (compras.IsSuccess)
            ComprasList.ItemsSource = compras.Value!.Select(c => new CompraRowItem(c)).ToList();
    }

    private async void OnRegistrarCompraClick(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (ProveedorBox.SelectedItem is not ProveedorDto prov)
        {
            ShowStatus("Crea o selecciona un proveedor primero.", InfoBarSeverity.Warning);
            return;
        }

        if (!TryParseDecimal(CompraCantBox.Text, out var cant) || cant <= 0m ||
            !TryParseDecimal(CompraCostoBox.Text, out var costo) || costo < 0m)
        {
            ShowStatus("Verifica la cantidad y el costo unitario de la compra.", InfoBarSeverity.Warning);
            return;
        }

        RegistrarCompraBtn.IsEnabled = false;
        try
        {
            var res = await _vm.RegistrarCompraAsync(
                prov.ProveedorId,
                CompraCodigoBox.Text,
                cant,
                costo,
                PagadaCajaCheck.IsChecked == true,
                CompraFolioBox.Text);

            if (res.IsFailure)
            {
                ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
                return;
            }

            CompraCodigoBox.Text = string.Empty;
            CompraFolioBox.Text = string.Empty;
            ShowStatus($"Compra #{res.Value!.CompraId} registrada por {res.Value.TotalCompra:C2}.", InfoBarSeverity.Success);
            await CargarAsync();
        }
        finally
        {
            RegistrarCompraBtn.IsEnabled = true;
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

    private sealed class CompraRowItem
    {
        public CompraRowItem(CompraDto dto)
        {
            var local = DateTime.SpecifyKind(dto.FechaCompraUtc, DateTimeKind.Utc).ToLocalTime();
            FolioTexto = $"Compra #{dto.CompraId}";
            ProveedorNombre = dto.ProveedorNombre;
            DetalleTexto = $"{local:dd/MM/yyyy HH:mm}" + (string.IsNullOrWhiteSpace(dto.FolioDocumento) ? string.Empty : $" · Factura: {dto.FolioDocumento}");
            PagoTexto = dto.PagadaDesdeCaja ? "Pagada desde caja" : "Pago externo";
            TotalTexto = dto.TotalCompra.ToString("C2");
        }

        public string FolioTexto { get; }
        public string ProveedorNombre { get; }
        public string DetalleTexto { get; }
        public string PagoTexto { get; }
        public string TotalTexto { get; }
    }
}
