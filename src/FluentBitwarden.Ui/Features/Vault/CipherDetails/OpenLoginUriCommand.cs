using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using FluentBitwarden.Ui.Behaviours;
using FluentBitwarden.Ui.Dialogs;
using FluentBitwarden.Ui.Dialogs.Abstractions;
using FluentBitwarden.Ui.Infrastructure.Extensions;
using Windows.System;

namespace FluentBitwarden.Ui.Features.Vault.CipherDetails;

public sealed partial class OpenLoginUriCommand : ICommand
{
    private readonly AsyncRelayCommand<LoginUri> _command = new(OpenLoginUriAsync);

    public event EventHandler? CanExecuteChanged
    {
        add => _command.CanExecuteChanged += value;
        remove => _command.CanExecuteChanged -= value;
    }

    public bool CanExecute(object? parameter) => parameter is LoginUri uri && _command.CanExecute(uri);

    public void Execute(object? parameter) => _command.Execute(parameter as LoginUri);

    private static async Task OpenLoginUriAsync(LoginUri? loginUri)
    {
        if (loginUri is null)
            return;

        if (!LoginUriDisplay.TryGetWebUri(loginUri.Value, out var webUri))
        {
            new CopyTextCommand().Execute(loginUri.Value);
            return;
        }

        bool launched;
        try
        {
            launched = await Launcher.LaunchUriAsync(webUri);
        }
        catch (Exception)
        {
            launched = false;
        }

        if (!launched)
        {
            var dialogService = App.Current.GetRequiredService<IDialogService>();
            await dialogService.ShowAsync<MessageDialog, MessageDialogArgs, MessageDialogResult>(new("Could not open website", "The website could not be opened."));
        }
    }
}
