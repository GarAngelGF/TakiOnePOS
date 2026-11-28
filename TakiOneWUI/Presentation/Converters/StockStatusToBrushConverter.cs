using Microsoft.UI;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;

namespace TakiOneWUI.Presentation.Converters;

public sealed class StockStatusToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var status = value?.ToString()?.ToUpperInvariant();
        return status switch
        {
            "AGOTADO" => new SolidColorBrush(Colors.Crimson),
            "STOCK_BAJO" => new SolidColorBrush(Colors.DarkOrange),
            _ => new SolidColorBrush(Colors.ForestGreen)
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
