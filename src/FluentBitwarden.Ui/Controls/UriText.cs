using FluentBitwarden.Ui.Infrastructure.Extensions;
using Microsoft.UI.Xaml.Documents;
using Windows.UI.Text;

namespace FluentBitwarden.Ui.Controls;

/// <summary>
/// Renders a URL as secondary text with its host highlighted and underlined.
/// </summary>
[DependencyProperty<string>("Value")]
[DependencyProperty<Brush>("HostForeground")]
public sealed partial class UriText : Control
{
    private TextBlock? _text;
    private Run? _host;

    public UriText() => DefaultStyleKey = typeof(UriText);

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        _text = GetTemplateChild("PART_Text") as TextBlock;

        UpdateText();
    }

    partial void OnValueChanged() => UpdateText();

    partial void OnHostForegroundChanged()
    {
        _host?.Foreground = HostForeground;
    }

    private void UpdateText()
    {
        if (_text is null)
            return;

        _text.Inlines.Clear();

        string value = Value ?? string.Empty;
        _host = new Run
        {
            Text = LoginUriDisplay.GetHost(value),
            Foreground = HostForeground,
            TextDecorations = TextDecorations.Underline,
        };

        _text.Inlines.Add(new Run { Text = LoginUriDisplay.GetLeading(value) });
        _text.Inlines.Add(_host);
        _text.Inlines.Add(new Run { Text = LoginUriDisplay.GetTrailing(value) });
    }
}
