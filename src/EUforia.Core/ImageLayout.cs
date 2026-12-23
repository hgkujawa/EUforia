namespace EUforia.Core;

public readonly record struct ImageArea(double X, double Y, double Width, double Height);

/// <summary>
/// Ordnet mehrere Bilder so an, dass jedes ganz zu sehen ist: in Zeilen, in denen alle gleich hoch sind,
/// oder bei drei Bildern auch eines neben zwei übereinander. Die Reihenfolge bleibt erhalten.
/// </summary>
public static class ImageLayout
{
    public const double Spacing = 4, MaxRowHeight = 420;

    /// <summary>Sehr schmale und sehr breite Bilder werden doch etwas beschnitten, sonst bliebe von ihnen oder den Nachbarn nur ein Streifen.</summary>
    public static double Limit(double ratio) => double.IsFinite(ratio) && ratio > 0 ? Math.Clamp(ratio, 0.5, 2.5) : 1;

    /// <summary>Flächen für Bilder mit diesen Seitenverhältnissen (Breite durch Höhe). target ist die angestrebte Höhe im Verhältnis zur Breite.</summary>
    public static IReadOnlyList<ImageArea> Arrange(IReadOnlyList<double> ratios, double width, double target = 0.6)
    {
        if (ratios.Count == 0) return [];
        var limited = ratios.Select(Limit).ToList();
        IReadOnlyList<ImageArea> best = [];
        var bestCost = double.MaxValue;
        foreach (var candidate in Candidates(limited, Math.Max(width, 60)))
        {
            var off = Math.Log(candidate.Max(a => a.Y + a.Height) / (Math.Max(width, 60) * target));
            // Zu hoch stört in der Liste mehr als etwas zu niedrig.
            var cost = off > 0 ? off * 1.5 : -off;
            // Kein Bild soll neben den anderen winzig werden.
            cost += Math.Log(candidate.Average(a => a.Width * a.Height) / candidate.Min(a => a.Width * a.Height)) / 2;
            if (cost < bestCost - 1e-9) (best, bestCost) = (candidate, cost);
        }
        return best;
    }

    private static IEnumerable<IReadOnlyList<ImageArea>> Candidates(List<double> ratios, double width)
    {
        // Jedes Bit sagt, ob nach dem Bild eine neue Zeile beginnt; mehr als zehn Bilder hat kein Beitrag.
        var breaks = Math.Min(ratios.Count - 1, 9);
        for (var mask = 0; mask < 1 << breaks; mask++) yield return Rows(ratios, width, mask);
        if (ratios.Count != 3) yield break;
        yield return Beside(ratios[0], ratios[1], ratios[2], width, singleFirst: true);
        yield return Beside(ratios[2], ratios[0], ratios[1], width, singleFirst: false);
    }

    private static List<ImageArea> Rows(List<double> ratios, double width, int mask)
    {
        List<ImageArea> areas = [];
        double y = 0;
        for (var start = 0; start < ratios.Count;)
        {
            var end = start + 1;
            while (end < ratios.Count && (end > 9 || (mask & 1 << (end - 1)) == 0)) end++;
            var row = ratios.GetRange(start, end - start);
            var height = Math.Min(MaxRowHeight, Math.Max(1, width - Spacing * (row.Count - 1)) / row.Sum());
            double x = 0;
            foreach (var ratio in row)
            {
                areas.Add(new(x, y, height * ratio, height));
                x += height * ratio + Spacing;
            }
            y += height + Spacing;
            start = end;
        }
        return areas;
    }

    private static ImageArea[] Beside(double single, double upper, double lower, double width, bool singleFirst)
    {
        // Seitenverhältnis der beiden Bilder übereinander, ohne den Abstand dazwischen.
        var stack = 1 / (1 / upper + 1 / lower);
        var height = Math.Min(MaxRowHeight, (width - Spacing + Spacing * stack) / (single + stack));
        double alone = height * single, stacked = (height - Spacing) * stack;
        double left = singleFirst ? alone + Spacing : 0, first = stacked / upper;
        ImageArea one = new(singleFirst ? 0 : stacked + Spacing, 0, alone, height), two = new(left, 0, stacked, first),
            three = new(left, first + Spacing, stacked, stacked / lower);
        return singleFirst ? [one, two, three] : [two, three, one];
    }
}
