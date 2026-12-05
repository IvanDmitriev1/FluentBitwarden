namespace FluentBitwarden.Ui.Dialogs.PasswordHistory;

[DependencyProperty<Cipher>("Cipher")]
public sealed partial class PasswordHistoryDialog : ContentDialog
{
    public PasswordHistoryDialog()
    {
        InitializeComponent();
    }
}
