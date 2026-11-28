using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Promotions.DTOs;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Presentation.ViewModels.Promotions;

namespace TakiOneWUI.Presentation.Views.Promotions;

public sealed partial class PromotionsPage : Page
{
    private readonly PromotionsViewModel _vm;
    private readonly INavigationService _navigation;

    public PromotionsPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<PromotionsViewModel>();
        _navigation = App.GetRequiredService<INavigationService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private void OnNuevaClick(object sender, RoutedEventArgs e) =>
        _navigation.Navigate<PromotionEditorPage>();

    private void OnEditarClick(object sender, RoutedEventArgs e)
    {
        if (PromosList.SelectedItem is PromocionDto promo)
            _navigation.Navigate<PromotionEditorPage>(promo);
    }

    private async void OnReactivarClick(object sender, RoutedEventArgs e)
    {
        if (PromosList.SelectedItem is not PromocionDto promo) return;
        var res = await _vm.ReactivarAsync(promo.PromocionId, DateTime.UtcNow.AddDays(30), "Reactivada para pruebas");
        if (res.IsFailure)
        {
            ShowStatus($"{res.ErrorCode}: {res.ErrorMessage}", InfoBarSeverity.Error);
            return;
        }
        ShowStatus($"Promoción '{promo.Nombre}' reactivada (#{res.Value!.VecesReactivada}).", InfoBarSeverity.Success);
        await CargarAsync();
    }

    private async void OnDesactivarClick(object sender, RoutedEventArgs e)
    {
        if (PromosList.SelectedItem is not PromocionDto promo) return;
        var res = await _vm.DesactivarAsync(promo.PromocionId);
        if (res.IsSuccess)
        {
            ShowStatus($"Promoción '{promo.Nombre}' desactivada.", InfoBarSeverity.Success);
            await CargarAsync();
        }
    }

    private async Task CargarAsync()
    {
        var list = await _vm.ListarAsync();
        if (list.IsSuccess) PromosList.ItemsSource = list.Value;

        var hist = await _vm.ObtenerHistorialAplicacionesAsync();
        if (hist.IsSuccess) HistorialList.ItemsSource = hist.Value;
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusBar.Severity = severity;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
