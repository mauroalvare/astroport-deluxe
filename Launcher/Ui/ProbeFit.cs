#if DEBUGSHOTS
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>Development only: finds texts that do not fit where they are, in every language and page.</summary>
internal static class Fit
{
    public static IEnumerable<string> Problems(Window window, string where)
    {
        var all = new List<(TextBlock Block, Rect Area)>();
        foreach (var block in window.GetVisualDescendants().OfType<TextBlock>())
        {
            if (!block.IsEffectivelyVisible || string.IsNullOrWhiteSpace(block.Text)) continue;
            var opacity = block.GetSelfAndVisualAncestors().Aggregate(1.0, (o, v) => o * v.Opacity);
            if (opacity < 0.3 || block.TranslatePoint(default, window) is not { } at || block.TranslatePoint(new Point(block.Bounds.Width, block.Bounds.Height), window) is not { } end) continue;
            var area = new Rect(at, end);
            var said = $"{where}: \"{block.Text!.Replace('\n', ' ')[..Math.Min(70, block.Text.Length)]}\"";
            var layout = block.TextLayout;
            if (layout.TextLines.Any(l => l.HasCollapsed)) yield return $"SHORTENED {said}";
            if (layout.TextLines.Max(l => l.Width) > block.Bounds.Width + 1) yield return $"NARROW {layout.TextLines.Max(l => l.Width):0} in {block.Bounds.Width:0} {said}";
            if (layout.Height > block.Bounds.Height + 1.5) yield return $"LOW {layout.Height:0} in {block.Bounds.Height:0} {said}";
            if (area.Left < -0.5 || area.Right > window.ClientSize.Width + 0.5) yield return $"OUTSIDE {area} {said}";
            var seen = area;
            foreach (var parent in block.GetVisualAncestors().OfType<Control>())
            {
                if (parent == window || !parent.ClipToBounds) continue;
                if (parent.TranslatePoint(default, window) is not { } corner || parent.TranslatePoint(new Point(parent.Bounds.Width, parent.Bounds.Height), window) is not { } far) continue;
                if (area.Left < corner.X - 1 || area.Right > far.X + 1) yield return $"CUT by {parent.GetType().Name} {said}";
                seen = seen.Intersect(new Rect(corner, far));
            }
            if (seen.Width > 1 && seen.Height > 1) all.Add((block, seen));
        }
        for (var i = 0; i < all.Count; i++)
            for (var j = i + 1; j < all.Count; j++)
            {
                var both = all[i].Area.Intersect(all[j].Area);
                if (both.Width > 3 && both.Height > 5) yield return $"OVER {both.Width:0}x{both.Height:0} {where}: \"{all[i].Block.Text}\" and \"{all[j].Block.Text}\"";
            }
    }

    /// <summary>The explanation of every option, measured in the place it has on the Moon.</summary>
    public static IEnumerable<string> Lessons(Size place, string where)
    {
        foreach (var option in Options.All)
        {
            if (new OptionRow(option).Lesson is not { } lesson) continue;
            foreach (var restore in new Action?[] { null, () => { } })
            {
                var words = MoonText.Write(lesson with { Restore = restore });
                words.Measure(new Size(place.Width, double.PositiveInfinity));
                if (restore is not null && words.DesiredSize.Height > place.Height) yield return $"MOON {words.DesiredSize.Height:0} in {place.Height:0} {where}: {option.Id}";
                foreach (var block in words.GetLogicalTexts())
                    if (restore is null && block.TextLayout.TextLines.Max(l => l.Width) > place.Width + 1) yield return $"MOON WIDE {where}: {option.Id} \"{block.Text}\"";
            }
        }
    }

    private static IEnumerable<TextBlock> GetLogicalTexts(this Panel panel) =>
        panel.Children.SelectMany(c => c is TextBlock t ? [t] : c is Panel p ? p.GetLogicalTexts() : []);
}
#endif
