using FluentBitwarden.Ui.Dialogs.Abstractions;
using FluentBitwarden.Ui.Dialogs.PasswordHistory;

namespace FluentBitwarden.Ui.Features.Vault.CipherDetails;

[DependencyProperty<Cipher>("Cipher")]
public sealed partial class VaultCipherDetailsView : UserControl
{
    public VaultCipherDetailsView()
    {
        InitializeComponent();
    }

    private async void ShowHistoryDialog_OnClick(object sender, RoutedEventArgs e)
    {
        if (Cipher?.PasswordHistory.Length == 0)
            return;

        var host = App.Current.GetRequiredService<IContentDialogHost>();
        await host.ShowDialogAsync(new PasswordHistoryDialog { Cipher = Cipher }, CancellationToken.None);
    }
}
