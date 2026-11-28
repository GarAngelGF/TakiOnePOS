using System.Globalization;
using Microsoft.UI.Xaml.Data;

namespace TakiOneWUI.Presentation.Converters;

public sealed class CurrencyConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is decimal dec)
            return dec.ToString("C2", CultureInfo.CurrentCulture);
        if (value is double dbl)
            return dbl.ToString("C2", CultureInfo.CurrentCulture);
        return "$0.00";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        decimal.TryParse(value?.ToString(), NumberStyles.Currency, CultureInfo.CurrentCulture, out var parsed) ? parsed : 0m;
}
