using Microsoft.UI.Xaml.Controls;
using TakiOneWUI.Presentation.Services;

namespace TakiOneWUI.Presentation.Controls;

public sealed partial class AlertToastHost : UserControl
{
    public AlertToastHost()
    {
        InitializeComponent();
    }

    public void Attach(IToastNotificationService toastService)
    {
        toastService.NotificationRaised += (_, item) =>
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                ToastBar.Title = item.Title;
                ToastBar.Message = item.Message;
                ToastBar.Severity = item.Severity switch
                {
                    ToastSeverity.Success => InfoBarSeverity.Success,
                    ToastSeverity.Warning => InfoBarSeverity.Warning,
                    ToastSeverity.Error => InfoBarSeverity.Error,
                    _ => InfoBarSeverity.Informational
                };
                ToastBar.IsOpen = true;
            });
        };
    }
}
