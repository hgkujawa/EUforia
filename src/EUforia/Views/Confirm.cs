using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Rückfrage vor Schritten, die sich nicht zurücknehmen lassen.</summary>
public static class Confirm
{
    // WinUI erlaubt nur einen offenen Dialog, ein zweiter würde die App beenden.
    private static bool open;

    /// <summary>Drei Wege: Primary (etwa Speichern), Secondary (etwa Verwerfen) oder Abbrechen (None).</summary>
    public static async Task<ContentDialogResult> ChooseAsync(FrameworkElement owner, string title, string question, string primary, string secondary)
    {
        if (open || owner.XamlRoot is null) return ContentDialogResult.None;
        open = true;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = owner.XamlRoot, RequestedTheme = owner.ActualTheme, Title = title,
                Content = new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap },
                PrimaryButtonText = primary, SecondaryButtonText = secondary, CloseButtonText = Texts.Cancel, DefaultButton = ContentDialogButton.Primary,
            };
            return await dialog.ShowAsync();
        }
        finally { open = false; }
    }

    public static async Task<bool> AskAsync(FrameworkElement owner, string title, string question, string action)
    {
        if (open || owner.XamlRoot is null) return false;
        open = true;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = owner.XamlRoot, RequestedTheme = owner.ActualTheme, Title = title, Content = question,
                PrimaryButtonText = action, CloseButtonText = Texts.Cancel, DefaultButton = ContentDialogButton.Close,
            };
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        finally { open = false; }
    }
}
