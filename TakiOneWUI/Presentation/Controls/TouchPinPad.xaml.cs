using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TakiOneWUI.Presentation.Controls;

public sealed partial class TouchPinPad : UserControl
{
    public event EventHandler<string>? DigitPressed;
    public event EventHandler? BackspacePressed;
    public event EventHandler? ClearPressed;

    public TouchPinPad()
    {
        InitializeComponent();
    }

    private void OnDigitClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Content is string digit)
            DigitPressed?.Invoke(this, digit);
    }

    private void OnBackspaceClick(object sender, RoutedEventArgs e) =>
        BackspacePressed?.Invoke(this, EventArgs.Empty);

    private void OnClearClick(object sender, RoutedEventArgs e) =>
        ClearPressed?.Invoke(this, EventArgs.Empty);
}
