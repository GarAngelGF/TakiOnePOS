using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Context;

namespace TakiOneWUI.Presentation.Views.Navigation;

public sealed partial class MenuHubPage : Page
{
    private readonly INavigationService _navigation;
    private readonly ISessionContext _session;

    public MenuHubPage()
    {
        InitializeComponent();
        _navigation = App.GetRequiredService<INavigationService>();
        _session = App.GetRequiredService<ISessionContext>();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        AplicarPermisosRol();
        ActualizarLayoutResponsivo(ActualWidth > 0 ? ActualWidth : 1280);
    }

    private void OnPageSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ActualizarLayoutResponsivo(e.NewSize.Width);
    }

    private void AplicarPermisosRol()
    {
        var esAdmin = _session.EsAdministrador;
        SubtitleText.Text = esAdmin
            ? $"Perfil Administrador · {_session.NombreUsuario} — Acceso completo"
            : $"Perfil Vendedor · {_session.NombreUsuario} — Operación diaria de mostrador";

        var adminVis = esAdmin ? Visibility.Visible : Visibility.Collapsed;
        ReportsColumnCard.Visibility = adminVis;
        SettingsColumnCard.Visibility = adminVis;
        TileProductEditor.Visibility = adminVis;
        TilePromotions.Visibility = adminVis;
        TilePurchases.Visibility = adminVis;
        TileReturns.Visibility = adminVis;
        TileSuppliers.Visibility = adminVis;
        TilePurchaseOrders.Visibility = adminVis;

        TileManualDrawerOpen.Visibility = _session.PermitirAperturaCajonSinVenta
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void ActualizarLayoutResponsivo(double width)
    {
        var esAdmin = _session.EsAdministrador;
        var star = new GridLength(1, GridUnitType.Star);
        var zero = new GridLength(0);

        if (width < 700)
        {
            // 1 columna apilada
            Col0Def.Width = star;
            Col1Def.Width = zero;
            ColReportsDef.Width = zero;
            ColSettingsDef.Width = zero;

            Grid.SetRow(OperationColumnCard, 0);
            Grid.SetColumn(OperationColumnCard, 0);
            Grid.SetRow(InventoryColumnCard, 1);
            Grid.SetColumn(InventoryColumnCard, 0);
            Grid.SetRow(ReportsColumnCard, 2);
            Grid.SetColumn(ReportsColumnCard, 0);
            Grid.SetRow(SettingsColumnCard, 3);
            Grid.SetColumn(SettingsColumnCard, 0);
        }
        else if (width < 1140 || !esAdmin)
        {
            // 2 columnas simétricas (para pantalla mediana o perfil Vendedor)
            Col0Def.Width = star;
            Col1Def.Width = star;
            ColReportsDef.Width = zero;
            ColSettingsDef.Width = zero;

            Grid.SetRow(OperationColumnCard, 0);
            Grid.SetColumn(OperationColumnCard, 0);
            Grid.SetRow(InventoryColumnCard, 0);
            Grid.SetColumn(InventoryColumnCard, 1);
            Grid.SetRow(ReportsColumnCard, 1);
            Grid.SetColumn(ReportsColumnCard, 0);
            Grid.SetRow(SettingsColumnCard, 1);
            Grid.SetColumn(SettingsColumnCard, 1);
        }
        else
        {
            // 4 columnas simétricas (Admin en pantalla ancha)
            Col0Def.Width = star;
            Col1Def.Width = star;
            ColReportsDef.Width = star;
            ColSettingsDef.Width = star;

            Grid.SetRow(OperationColumnCard, 0);
            Grid.SetColumn(OperationColumnCard, 0);
            Grid.SetRow(InventoryColumnCard, 0);
            Grid.SetColumn(InventoryColumnCard, 1);
            Grid.SetRow(ReportsColumnCard, 0);
            Grid.SetColumn(ReportsColumnCard, 2);
            Grid.SetRow(SettingsColumnCard, 0);
            Grid.SetColumn(SettingsColumnCard, 3);
        }
    }

    private void OnTileClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tag)
            return;

        _navigation.NavigateByRoute(tag);
    }
}
