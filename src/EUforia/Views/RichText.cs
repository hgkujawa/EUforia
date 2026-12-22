using EUforia.Core;
using Microsoft.UI.Xaml;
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
            // Erwähnungen und Hashtags werden erst unter der Maus unterstrichen, wie bei Bluesky.
            var hyperlink = new Hyperlink { UnderlineStyle = segment.MentionedDid is not null || segment.Tag is not null ? UnderlineStyle.None : UnderlineStyle.Single };
            hyperlink.Inlines.AddText(segment.Text);
            if (hyperlink.UnderlineStyle == UnderlineStyle.None) HoverLinks.Add(hyperlink, true);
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

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RichTextBlock, object> Watched = new();
    private static Hyperlink? hovered;

    /// <summary>Unterstreicht die Erwähnung oder den Hashtag unter der Maus. Ein Hyperlink meldet die Maus nicht selbst.</summary>
    public static void UnderlineOnHover(RichTextBlock block)
    {
        if (!Watched.TryAdd(block, true)) return;
        block.PointerMoved += (_, e) => Hover(LinkAt(block, block.GetPositionFromPoint(e.GetCurrentPoint(block).Position)));
        block.PointerExited += (_, _) => Hover(null);
        block.Unloaded += (_, _) => Hover(null);
    }

    // Der Link, in dessen Text die Stelle liegt.
    private static Hyperlink? LinkAt(RichTextBlock block, TextPointer? position)
    {
        if (position is null) return null;
        foreach (var paragraph in block.Blocks.OfType<Paragraph>())
            foreach (var link in paragraph.Inlines.OfType<Hyperlink>())
                if (IsHoverLink(link) && link.ContentStart.Offset <= position.Offset && position.Offset < link.ContentEnd.Offset) return link;
        return null;
    }

    private static void Hover(Hyperlink? link)
    {
        if (link == hovered) return;
        if (hovered is not null) hovered.UnderlineStyle = UnderlineStyle.None;
        hovered = link;
        if (hovered is not null) hovered.UnderlineStyle = UnderlineStyle.Single;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Hyperlink, object> HoverLinks = new();
    private static bool IsHoverLink(Hyperlink link) => HoverLinks.TryGetValue(link, out _);
}
