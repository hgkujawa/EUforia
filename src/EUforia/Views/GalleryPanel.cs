using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace EUforia.Views;

/// <summary>Mehrere Bilder eines Beitrags, angeordnet von ImageLayout.</summary>
public sealed partial class GalleryPanel : Panel
{
    private readonly List<double> ratios = [];

    /// <summary>Angestrebte Höhe im Verhältnis zur Breite.</summary>
    public double Target { get; init; } = 0.6;

    public void Add(UIElement child, double ratio)
    {
        ratios.Add(ratio);
        Children.Add(child);
    }

    public void SetRatio(int index, double ratio)
    {
        ratios[index] = ratio;
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var areas = ImageLayout.Arrange(ratios, double.IsFinite(availableSize.Width) ? availableSize.Width : 560, Target);
        for (var i = 0; i < areas.Count; i++) Children[i].Measure(new(areas[i].Width, areas[i].Height));
        return areas.Count == 0 ? new() : new(areas.Max(a => a.X + a.Width), areas.Max(a => a.Y + a.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var areas = ImageLayout.Arrange(ratios, finalSize.Width, Target);
        for (var i = 0; i < areas.Count; i++) Children[i].Arrange(new(areas[i].X, areas[i].Y, areas[i].Width, areas[i].Height));
        return finalSize;
    }
}
