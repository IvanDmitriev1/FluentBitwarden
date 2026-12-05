using Microsoft.UI.Xaml.Input;

namespace FluentBitwarden.Ui.Behaviours;

/// <summary>
/// Opt-in light dismiss for <see cref="ContentDialog" />: a tap on the dimmed smoke layer outside the dialog box hides it.
/// </summary>
[AttachedDependencyProperty<bool, ContentDialog>("IsEnabled")]
public static partial class LightDismiss
{
    static partial void OnIsEnabledChanged(ContentDialog contentDialog, bool oldValue, bool newValue)
    {
        contentDialog.Opened -= OnOpened;

        if (newValue)
            contentDialog.Opened += OnOpened;
    }

    private static void OnOpened(ContentDialog dialog, ContentDialogOpenedEventArgs args)
    {
        // The smoke layer is not part of the dialog's visual tree, so its events never reach the dialog. ContentDialog hosts
        // it as a separate open popup whose child is a Rectangle (implementation detail, not public API). If that stops
        // being true, light dismiss silently does nothing.
        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(dialog.XamlRoot))
        {
            if (popup.Child is not Rectangle smoke)
                continue;

            smoke.Tapped += OnTapped;
            dialog.Closed += OnClosed;
            return;

            void OnTapped(object sender, TappedRoutedEventArgs e) => dialog.Hide();

            void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs closedArgs)
            {
                smoke.Tapped -= OnTapped;
                dialog.Closed -= OnClosed;
            }
        }
    }
}
