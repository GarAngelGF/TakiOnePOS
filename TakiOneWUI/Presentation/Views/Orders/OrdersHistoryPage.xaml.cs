using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Modules.Sales.DTOs;
using TakiOneWUI.Presentation.ViewModels.Orders;

namespace TakiOneWUI.Presentation.Views.Orders;

public sealed partial class OrdersHistoryPage : Page
{
    private readonly OrdersHistoryViewModel _vm;

    public OrdersHistoryPage()
    {
        InitializeComponent();
        _vm = App.GetRequiredService<OrdersHistoryViewModel>();
        DesdePicker.Date = DateTimeOffset.Now.AddMonths(-1);
        HastaPicker.Date = DateTimeOffset.Now;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await CargarAsync();
    }

    private async void OnConsultarClick(object sender, RoutedEventArgs e) => await CargarAsync();

    private async Task CargarAsync()
    {
        var tag = (PeriodoBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Mes";
        var periodo = Enum.TryParse<PeriodoHistorialPedidos>(tag, out var parsed)
            ? parsed
            : PeriodoHistorialPedidos.Mes;

        var res = await _vm.ConsultarHistorialAsync(periodo, DesdePicker.Date.DateTime, HastaPicker.Date.DateTime);
        if (res.IsSuccess)
            HistoryList.ItemsSource = res.Value;
    }
}
