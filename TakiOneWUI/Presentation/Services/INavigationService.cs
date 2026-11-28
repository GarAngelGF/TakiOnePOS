using Microsoft.UI.Xaml.Controls;

namespace TakiOneWUI.Presentation.Services;

public interface INavigationService
{
    bool CanGoBack { get; }

    void Initialize(Frame frame);

    bool Navigate(Type pageType, object? parameter = null);

    bool Navigate<TPage>(object? parameter = null) where TPage : Page;

    bool GoBack();

    void ClearBackStack();
}
