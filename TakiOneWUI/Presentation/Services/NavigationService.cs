using Microsoft.UI.Xaml.Controls;

namespace TakiOneWUI.Presentation.Services;

public sealed class NavigationService : INavigationService
{
    private Frame? _frame;

    public bool CanGoBack => _frame?.CanGoBack == true;

    public void Initialize(Frame frame)
    {
        _frame = frame ?? throw new ArgumentNullException(nameof(frame));
    }

    public bool Navigate(Type pageType, object? parameter = null)
    {
        if (_frame is null)
            return false;

        return _frame.Navigate(pageType, parameter);
    }

    public bool Navigate<TPage>(object? parameter = null) where TPage : Page =>
        Navigate(typeof(TPage), parameter);

    public bool GoBack()
    {
        if (_frame is null || !_frame.CanGoBack)
            return false;

        _frame.GoBack();
        return true;
    }

    public void ClearBackStack()
    {
        _frame?.BackStack.Clear();
    }
}
