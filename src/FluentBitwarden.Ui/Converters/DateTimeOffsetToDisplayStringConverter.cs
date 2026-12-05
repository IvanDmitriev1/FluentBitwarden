using System.Globalization;
using Microsoft.UI.Xaml.Data;

namespace FluentBitwarden.Ui.Converters;

/// <summary>Formats a <see cref="DateTimeOffset" /> as local date and time, for example "Dec 3, 2026 · 10:24 AM".</summary>
public sealed partial class DateTimeOffsetToDisplayStringConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not DateTimeOffset date)
        {
            return string.Empty;
        }

        var local = date.ToLocalTime();
        return string.Create(CultureInfo.CurrentCulture, $"{local:MMM d, yyyy} · {local:t}");
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}
