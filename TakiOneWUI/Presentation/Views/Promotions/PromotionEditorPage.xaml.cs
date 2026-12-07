using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Promotions;

namespace TakiOneWUI.Presentation.Views.Promotions;

public sealed partial class PromotionEditorPage : Page
{
    private readonly PromotionEditorViewModel _vm;
    private readonly INavigationService _navigation;
    private int? _editId;

    public PromotionEditorPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PromotionEditorViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
        InicioPicker.Date = DateTimeOffset.Now;
        FinPicker.Date = DateTimeOffset.Now.AddDays(30);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is PromocionDto p)
        {
            _editId = p.PromocionId;
            NombreBox.Text = p.Nombre;
            ValorDescBox.Text = p.ValorDescuento?.ToString("0.##") ?? string.Empty;
            NCompraBox.Text = p.CantidadCompraNxM?.ToString() ?? string.Empty;
            MPagaBox.Text = p.CantidadPagaNxM?.ToString() ?? string.Empty;
            MontoMinBox.Text = p.MontoMinimoCompra?.ToString("0.##") ?? string.Empty;
            CodigoCondBox.Text = p.Condiciones.FirstOrDefault()?.CodigoProducto ?? string.Empty;
            CodigoBenBox.Text = p.Beneficios.FirstOrDefault()?.CodigoProducto ?? string.Empty;
        }
    }

    private void OnVolverClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<PromotionsPage>();

    private async void OnGuardarClick(object sender, RoutedEventArgs e)
    {
        var tipo = (TipoBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "PORCENTAJE";
        var alcance = (AlcanceBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "COMPRA_GENERAL";

        decimal? valDesc = decimal.TryParse(ValorDescBox.Text, out var vd) ? vd : null;
        int? nComp = int.TryParse(NCompraBox.Text, out var nc) ? nc : null;
        int? mPaga = int.TryParse(MPagaBox.Text, out var mp) ? mp : null;
        decimal? montoMin = decimal.TryParse(MontoMinBox.Text, out var mm) ? mm : null;
        decimal.TryParse(CantCondBox.Text, out var cc);
        decimal.TryParse(CantBenBox.Text, out var cb);

        var res = await _vm.GuardarAsync(
            _editId,
            NombreBox.Text,
            tipo,
            alcance,
            valDesc,
            nComp,
            mPaga,
            montoMin,
            InicioPicker.Date.UtcDateTime.Date,
            FinPicker.Date.UtcDateTime.Date.AddDays(1).AddSeconds(-1),
            CodigoCondBox.Text,
            cc,
            CodigoBenBox.Text,
            cb);

        if (res.IsFailure)
        {
            StatusBar.Severity = InfoBarSeverity.Error;
            StatusBar.Message = $"{res.ErrorCode}: {res.ErrorMessage}";
            StatusBar.IsOpen = true;
            return;
        }

        _editId = null;
        NombreBox.Text = string.Empty;
        TipoBox.SelectedIndex = 0;
        AlcanceBox.SelectedIndex = 0;
        ValorDescBox.Text = "10";
        MontoMinBox.Text = string.Empty;
        NCompraBox.Text = string.Empty;
        MPagaBox.Text = string.Empty;
        CodigoCondBox.Text = string.Empty;
        CantCondBox.Text = "1";
        CodigoBenBox.Text = string.Empty;
        CantBenBox.Text = "1";
        InicioPicker.Date = DateTimeOffset.Now;
        FinPicker.Date = DateTimeOffset.Now.AddDays(30);
        _vm.LimpiarFormulario();

        StatusBar.Severity = InfoBarSeverity.Success;
        StatusBar.Message = $"Promoción '{res.Value!.Nombre}' guardada (ID #{res.Value.PromocionId}).";
        StatusBar.IsOpen = true;
        NombreBox.Focus(FocusState.Programmatic);
    }
}
