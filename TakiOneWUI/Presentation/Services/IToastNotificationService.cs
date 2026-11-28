namespace TakiOneWUI.Presentation.Services;

public enum ToastSeverity
{
    Info,
    Success,
    Warning,
    Error
}

public sealed record ToastNotificationItem(
    string Title,
    string Message,
    ToastSeverity Severity,
    DateTime TimestampUtc);

public interface IToastNotificationService
{
    event EventHandler<ToastNotificationItem>? NotificationRaised;

    void Show(string title, string message, ToastSeverity severity = ToastSeverity.Info);
}
