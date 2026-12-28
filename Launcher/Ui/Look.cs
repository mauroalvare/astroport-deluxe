using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>The one place where the launcher's colours, letters and measures are written down.</summary>
public static class Look
{
    public static readonly Color Night = Color.Parse("#14060a");
    public static readonly Color Panel = Color.Parse("#1f0b10");
    public static readonly Color Wine = Color.Parse("#3a0d12");
    public static readonly Color Vermilion = Color.Parse("#ff5a38");
    public static readonly Color Apricot = Color.Parse("#ffc796");
    public static readonly Color Cream = Color.Parse("#fff0dc");
    public static readonly Color Ink = Color.Parse("#1c0709");

    public static IBrush Fill(Color colour, double alpha = 1) =>
        new ImmutableSolidColorBrush(Color.FromArgb((byte)Math.Round(alpha * 255), colour.R, colour.G, colour.B));

    public static readonly IBrush Text = Fill(Cream);
    public static readonly IBrush Soft = Fill(Cream, 0.70);
    public static readonly IBrush Faint = Fill(Cream, 0.50);
    public static readonly IBrush Hair = Fill(Cream, 0.10);
    public static readonly IBrush Veil = Fill(Cream, 0.07);
    public static readonly IBrush Accent = Fill(Vermilion);
    public static readonly IBrush Warm = Fill(Apricot);
    public static readonly IBrush OnAccent = Fill(Ink);
    public static readonly IBrush Sheet = Fill(Panel);

    public static FontFamily Body => Fonts().Body;
    public static FontFamily Display => Fonts().Display;
    private static (Text.Tongue Tongue, FontFamily Body, FontFamily Display)? _fonts;

    /// <summary>Our two fonts, and after them the desktop's for the languages whose letters they do not have.</summary>
    private static (Text.Tongue, FontFamily Body, FontFamily Display) Fonts()
    {
        var tongue = Say.Tongue;
        if (_fonts is { } known && known.Tongue == tongue) return known;
        var more = tongue.Glyphs is { } names ? ", " + names : "";
        var fonts = (tongue, new FontFamily("avares://AstroHybrid/Assets/Fonts#Manrope" + more), new FontFamily("avares://AstroHybrid/Assets/Fonts#Unbounded" + more));
        _fonts = fonts;
        return fonts;
    }

    public static TextBlock Words(string text, double size, FontWeight weight = FontWeight.Medium, IBrush? colour = null, bool wrap = false) => new()
    {
        Text = text, FontFamily = Body, FontSize = size, FontWeight = weight, Foreground = colour ?? Text,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, LineHeight = Math.Round(size * 1.42),
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
    };

    /// <summary>The desktop's fonts look thinner than ours at the same weight.</summary>
    public static FontWeight Heavy(FontWeight weight) => Say.Tongue.Tight ? FontWeight.Bold : weight;

    public static TextBlock Title(string text, double size, FontWeight weight = FontWeight.Medium) => new()
    {
        Text = text, FontFamily = Display, FontSize = size, FontWeight = Heavy(weight), Foreground = Text, LetterSpacing = -size * 0.02,
        TextWrapping = TextWrapping.Wrap, LineHeight = Math.Round(size * 1.16), ClipToBounds = false, // the tails of g and y pass the line
    };

    public static Color Mix(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        byte C(byte x, byte y) => (byte)Math.Round(x + (y - x) * t);
        return Color.FromArgb(C(a.A, b.A), C(a.R, b.R), C(a.G, b.G), C(a.B, b.B));
    }
}
