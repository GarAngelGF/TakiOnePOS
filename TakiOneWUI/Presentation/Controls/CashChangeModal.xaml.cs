using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Presentation.Services;
using TakiOneWUI.Shared.Results;

namespace TakiOneWUI.Presentation.Controls;

public sealed partial class CashChangeModal : UserControl
{
    private TaskCompletionSource? _tcs;
    private Func<Task<Result>>? _onReprintTicketAsync;

    public CashChangeModal()
    {
        InitializeComponent();
    }

    public Task ShowAsync(
        CashChangeSummary summary,
        Func<Task<Result>>? onReprintTicketAsync = null)
    {
        _tcs?.TrySetResult();
        _tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _onReprintTicketAsync = onReprintTicketAsync;

        TitleText.Text = string.IsNullOrWhiteSpace(summary.Titulo)
            ? "Cobro en Efectivo Completado"
            : summary.Titulo;
        SubtitleText.Text = summary.SubtituloFolio ?? string.Empty;
        SubtitleText.Visibility = string.IsNullOrWhiteSpace(summary.SubtituloFolio)
            ? Visibility.Collapsed
            : Visibility.Visible;

        TotalAmountText.Text = summary.TotalCobrado.ToString("C2");
        ReceivedAmountText.Text = summary.EfectivoRecibido.ToString("C2");
        ChangeAmountText.Text = Math.Max(0m, summary.CambioEntregar).ToString("C2");

        if (!string.IsNullOrWhiteSpace(summary.AvisoImpresion))
        {
            PrintStatusBar.Severity = InfoBarSeverity.Warning;
            PrintStatusBar.Message = summary.AvisoImpresion;
            PrintStatusBar.IsOpen = true;
        }
        else
        {
            PrintStatusBar.IsOpen = false;
        }

        var hasReprint = onReprintTicketAsync is not null;
        ReprintBtn.Visibility = hasReprint ? Visibility.Visible : Visibility.Collapsed;
        ReprintBtn.IsEnabled = hasReprint;
        ReprintColumn.Width = hasReprint ? GridLength.Auto : new GridLength(0);

        Visibility = Visibility.Visible;
        CloseBtn.Focus(FocusState.Programmatic);
        return _tcs.Task;
    }

    private async void OnReprintClick(object sender, RoutedEventArgs e)
    {
        if (_onReprintTicketAsync is null)
            return;

        ReprintBtn.IsEnabled = false;
        try
        {
            var res = await _onReprintTicketAsync();
            if (res.IsSuccess)
            {
                PrintStatusBar.Severity = InfoBarSeverity.Success;
                PrintStatusBar.Message = "Ticket enviado a la impresora.";
                PrintStatusBar.IsOpen = true;
            }
            else
            {
                PrintStatusBar.Severity = InfoBarSeverity.Warning;
                PrintStatusBar.Message = res.ErrorMessage ?? "No se pudo reimprimir el ticket.";
                PrintStatusBar.IsOpen = true;
            }
        }
        finally
        {
            ReprintBtn.IsEnabled = true;
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Visibility = Visibility.Collapsed;
        _onReprintTicketAsync = null;
        var pending = _tcs;
        _tcs = null;
        pending?.TrySetResult();
    }
}
