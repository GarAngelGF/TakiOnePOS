using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using TakiOneWUI.Shared.Constants;

namespace TakiOneWUI.Presentation.Converters;

public sealed class RoleVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var role = value?.ToString();
        var required = parameter?.ToString() ?? RolesConstants.Admin;
        return string.Equals(role, required, StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
