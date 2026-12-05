using System.Globalization;
using BitwardenApi.Primitives;
using Microsoft.UI.Xaml.Data;

namespace FluentBitwarden.Ui.Converters;

/// <summary>Formats a <see cref="FileSize" /> as a human-readable size, for example "206 bytes" or "1.4 KB".</summary>
public sealed partial class FileSizeToDisplayStringConverter : IValueConverter
{
    private const double Base = 1024;
    private static readonly string[] Units = ["KB", "MB", "GB", "TB"];

    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is FileSize size ? Format(size.Bytes, CultureInfo.CurrentCulture) : string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();

    public static string Format(long bytes, CultureInfo culture)
    {
        if (bytes == 1)
        {
            return "1 byte";
        }

        if (bytes < Base)
        {
            return string.Create(culture, $"{bytes} bytes");
        }

        var unitIndex = 0;
        var value = bytes / Base;
        while (value >= Base && unitIndex < Units.Length - 1)
        {
            value /= Base;
            unitIndex++;
        }

        value = Math.Round(value, 1, MidpointRounding.AwayFromZero);
        if (value >= Base && unitIndex < Units.Length - 1)
        {
            value /= Base;
            unitIndex++;
        }

        return string.Create(culture, $"{value.ToString("0.#", culture)} {Units[unitIndex]}");
    }
}
