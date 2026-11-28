using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TakiOneWUI.Presentation.Controls;

public sealed partial class NumericKeypad : UserControl
{
    public event EventHandler<string>? KeyPressed;
    public event EventHandler? ClearPressed;

    public NumericKeypad()
    {
        InitializeComponent();
    }

    private void OnKeyClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Content is string key)
            KeyPressed?.Invoke(this, key);
    }

    private void OnClearClick(object sender, RoutedEventArgs e) =>
        ClearPressed?.Invoke(this, EventArgs.Empty);
}
