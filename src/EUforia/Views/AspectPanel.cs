using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace EUforia.Views;

/// <summary>Gibt dem Inhalt ein festes Seitenverhältnis, so breit wie möglich, aber höchstens so hoch wie erlaubt.</summary>
public sealed partial class AspectPanel : Panel
{
    private const double MaxImageHeight = 420;

    /// <summary>Breite geteilt durch Höhe.</summary>
    public double Ratio
    {
        get;
        set { field = value; InvalidateMeasure(); }
    } = 1;

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = Math.Min(availableSize.Width, MaxImageHeight * Ratio);
        var size = new Size(width, width / Ratio);
        foreach (var child in Children) child.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children) child.Arrange(new(new Point(), finalSize));
        return finalSize;
    }
}
