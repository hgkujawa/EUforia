using EUforia.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace EUforia.Views;

/// <summary>Text mit anklickbaren Links, Hashtags und Erwähnungen, für Beiträge und Profilbeschreibungen.</summary>
public static class RichText
{
    /// <param name="clicked">Läuft vor jedem Klick auf einen Link, etwa damit der Beitrag sich nicht zusätzlich öffnet.</param>
    public static void Fill(InlineCollection inlines, IEnumerable<TextSegment> segments, Action? clicked = null)
    {
        foreach (var segment in segments)
        {
            if (segment.Link is not { } link) { inlines.AddText(segment.Text); continue; }
            var hyperlink = new Hyperlink();
            hyperlink.Inlines.AddText(segment.Text);
            if (clicked is not null) hyperlink.Click += (_, _) => clicked();
            if (segment.MentionedDid is { } actor)
            {
                hyperlink.Click += (_, _) => App.ShowProfile(actor);
                ProfileCard.Attach(hyperlink, actor);
            }
            else if (segment.Tag is { } tag) hyperlink.Click += (_, _) => App.ShowSearch($"#{tag}");
            else
            {
                hyperlink.Click += async (_, _) => await App.OpenAsync(link);
                ToolTipService.SetToolTip(hyperlink, link.ToString());
            }
            inlines.Add(hyperlink);
        }
    }
}
