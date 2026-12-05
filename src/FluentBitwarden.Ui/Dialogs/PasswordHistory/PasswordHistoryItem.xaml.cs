namespace FluentBitwarden.Ui.Dialogs.PasswordHistory;

[DependencyProperty<PasswordHistoryEntry>("Entry")]
[DependencyProperty<bool>("ShowPassword")]
public sealed partial class PasswordHistoryItem : UserControl
{
    private const string MaskText = "••••••••••••";

    public PasswordHistoryItem()
    {
        InitializeComponent();
    }

    partial void OnEntryChanged() => ShowPassword = false;

    public static string GetDisplayText(PasswordHistoryEntry entry, bool showPassword) =>
        showPassword ? entry.Password : MaskText;

    public static string GetToggleGlyph(bool showPassword) => showPassword ? "\uE7B4" : "\uE7B3";
}
