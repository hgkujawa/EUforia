using System.Text.Json.Nodes;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Dialoge für Listen und Meldungen, aus dem Profil- und dem Beitragsmenü.</summary>
public static class ModerationDialogs
{
    // WinUI erlaubt nur einen offenen Dialog.
    private static bool open;

    /// <summary>Eigene Listen mit Häkchen; jedes Häkchen fügt das Konto sofort hinzu oder nimmt es heraus.</summary>
    public static async Task ShowListsAsync(FrameworkElement owner, Profile profile)
    {
        if (open || owner.XamlRoot is null) return;
        open = true;
        try
        {
            var panel = new StackPanel { Spacing = 4, MinWidth = 320 };
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };
            panel.Children.Add(new ProgressRing { Width = 24, Height = 24, HorizontalAlignment = HorizontalAlignment.Left });
            var dialog = new ContentDialog
            {
                XamlRoot = owner.XamlRoot, RequestedTheme = owner.ActualTheme, Title = Texts.ListsFor(profile.Name),
                Content = new ScrollViewer { Content = panel, MaxHeight = 420 }, CloseButtonText = Texts.Close,
            };
            var shown = dialog.ShowAsync();
            try
            {
                var lists = await Source.ListsWithMembershipAsync(profile.Did, CancellationToken.None);
                panel.Children.Clear();
                if (lists.Count == 0) panel.Children.Add(new TextBlock { Text = Texts.NoOwnLists, TextWrapping = TextWrapping.Wrap });
                foreach (var list in lists)
                {
                    var item = list.ItemUri;
                    var box = new CheckBox { Content = list.IsModeration ? $"{list.Name} ({Texts.ModerationListShort})" : list.Name, IsChecked = item is not null };
                    box.Click += async (_, _) =>
                    {
                        box.IsEnabled = false;
                        try
                        {
                            if (box.IsChecked == true)
                                item = (await Source.Writer.CreateAsync("app.bsky.graph.listitem", new JsonObject { ["subject"] = profile.Did, ["list"] = list.Uri })).Uri;
                            else if (item is not null)
                            {
                                await Source.Writer.DeleteAsync(item);
                                item = null;
                            }
                        }
                        catch (Exception ex)
                        {
                            box.IsChecked = item is not null;
                            status.Text = App.Describe(ex);
                            status.Visibility = Visibility.Visible;
                        }
                        box.IsEnabled = true;
                    };
                    panel.Children.Add(box);
                }
            }
            catch (Exception ex)
            {
                panel.Children.Clear();
                status.Text = App.Describe(ex);
                status.Visibility = Visibility.Visible;
            }
            panel.Children.Add(status);
            await shown;
        }
        finally { open = false; }
    }

    private static readonly (ReportReason Reason, string Title, string Hint)[] Reasons =
    [
        (ReportReason.Spam, Texts.ReportSpam, Texts.ReportSpamHint),
        (ReportReason.Violation, Texts.ReportViolation, Texts.ReportViolationHint),
        (ReportReason.Misleading, Texts.ReportMisleading, Texts.ReportMisleadingHint),
        (ReportReason.Sexual, Texts.ReportSexual, Texts.ReportSexualHint),
        (ReportReason.Rude, Texts.ReportRude, Texts.ReportRudeHint),
        (ReportReason.Other, Texts.ReportOther, Texts.ReportOtherHint),
    ];

    /// <summary>Meldet ein Konto (did) oder einen Beitrag (uri und cid) an die Moderation von Bluesky.</summary>
    public static async Task ReportAsync(FrameworkElement owner, string title, string? did, PostRef? post)
    {
        if (open || owner.XamlRoot is null) return;
        open = true;
        try
        {
            var choices = new RadioButtons();
            foreach (var (_, name, hint) in Reasons)
            {
                var label = new StackPanel();
                label.Children.Add(new TextBlock { Text = name });
                label.Children.Add(new TextBlock
                {
                    Text = hint, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
                });
                choices.Items.Add(new RadioButton { Content = label });
            }
            var details = new TextBox
            {
                PlaceholderText = Texts.ReportDetails, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 2000, Height = 80,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(details, Texts.ReportDetails);
            var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SystemFillColorCriticalBrush"] };
            var panel = new StackPanel { Spacing = 12, MinWidth = 360 };
            panel.Children.Add(new TextBlock { Text = Texts.ReportWhy, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(choices);
            panel.Children.Add(details);
            panel.Children.Add(error);
            var dialog = new ContentDialog
            {
                XamlRoot = owner.XamlRoot, RequestedTheme = owner.ActualTheme, Title = title,
                Content = new ScrollViewer { Content = panel, MaxHeight = 520 },
                PrimaryButtonText = Texts.ReportSend, CloseButtonText = Texts.Cancel, DefaultButton = ContentDialogButton.Primary, IsPrimaryButtonEnabled = false,
            };
            choices.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = choices.SelectedIndex >= 0;
            dialog.PrimaryButtonClick += async (_, args) =>
            {
                var deferral = args.GetDeferral();
                try
                {
                    JsonObject subject = post is { } p
                        ? new() { ["$type"] = "com.atproto.repo.strongRef", ["uri"] = p.Uri, ["cid"] = p.Cid }
                        : new() { ["$type"] = "com.atproto.admin.defs#repoRef", ["did"] = did };
                    await Source.ReportAsync(subject, Reasons[choices.SelectedIndex].Reason, details.Text);
                }
                catch (Exception ex)
                {
                    args.Cancel = true;
                    error.Text = App.Describe(ex);
                    error.Visibility = Visibility.Visible;
                }
                deferral.Complete();
            };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary) App.ShowNotice(Texts.ReportSent);
        }
        finally { open = false; }
    }
}
