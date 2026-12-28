using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Astroport.Motion;
using Astroport.Text;

namespace Astroport.Ui;

/// <summary>Finds an option by any of its words, in either language, and takes the player to its place.</summary>
public sealed class Finder : Panel, ILayer
{
    private readonly Action<Option> _go;
    private readonly Field _field;
    private readonly Border _sheet, _light;
    private readonly TranslateTransform _drop = new(), _lightAt = new();
    private readonly Canvas _rows = new();
    private readonly Glide _open, _height, _lightY;
    private readonly IInputElement? _before;
    private IReadOnlyList<Option> _found = [];
    private int _at;
    private bool _closing;
    private const double Wide = 620, Row = 58, Bar = 62;

    public static void Open(Action<Option> go)
    {
        if (Glass.Current is not { Busy: false } glass) return;
        glass.Add(new Finder(glass, go));
    }

    private Finder(Glass glass, Action<Option> go)
    {
        _go = go;
        _before = TopLevel.GetTopLevel(glass)?.FocusManager?.GetFocusedElement();
        Background = Brushes.Transparent;
        _field = new Field(new Say("Find an option"), 17) { VerticalAlignment = VerticalAlignment.Center, Height = 30 };
        var bar = new DockPanel { Height = Bar, Margin = new Thickness(20, 0), LastChildFill = true };
        var icon = new Icon("search", 21) { Ink = Look.Warm, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(icon, Dock.Left);
        bar.Children.Add(icon);
        bar.Children.Add(_field);
        _light = new Border { Width = Wide - 16, Height = Row, CornerRadius = new CornerRadius(11), Background = Look.Fill(Look.Cream, 0.09), RenderTransform = _lightAt, IsHitTestVisible = false };
        _lightAt.X = 7;
        _sheet = new Border
        {
            Width = Wide, CornerRadius = new CornerRadius(18), Background = Look.Sheet, BorderBrush = Look.Hair, BorderThickness = new Thickness(1), ClipToBounds = true,
            Child = new StackPanel { Children = { bar, _rows } },
        };
        var shade = new Border
        {
            CornerRadius = new CornerRadius(18), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 74, 0, 0),
            BoxShadow = new BoxShadows(new BoxShadow { OffsetY = 18, Blur = 60, Color = Color.FromArgb(170, 0, 0, 0) }), Child = _sheet, RenderTransform = _drop,
        };
        Children.Add(shade);
        _lightY = new Glide(0, 0.18, 1, v => _lightAt.Y = v, 0.05);
        _height = new Glide(Bar, 0.28, 1, v => _sheet.Height = Math.Max(Bar, v), 0.1);
        _open = new Glide(0, 0.30, 0.92, v => { shade.Opacity = Math.Clamp(v * 1.5, 0, 1); _drop.Y = (1 - v) * -16; });
        _open.To(1);
        _field.TextChanged += (_, _) => Search();
        _field.AddHandler(KeyDownEvent, Keys, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AttachedToVisualTree += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => _field.Focus(), Avalonia.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>For tests and the development probe.</summary>
    internal void Write(string text) => _field.Text = text;

    /// <summary>Lower case without accents. The program carries no culture tables, so the letters are listed here.</summary>
    internal static string Plain(string text) => string.Create(text.Length, text, static (to, from) =>
    {
        const string marked = "áàâäãéèêëíìîïóòôöõúùûüñç", plain = "aaaaaeeeeiiiiooooouuuunc";
        for (var i = 0; i < to.Length; i++)
        {
            var c = char.ToLowerInvariant(from[i]);
            var at = c < 128 ? -1 : marked.IndexOf(c);
            to[i] = at < 0 ? c : plain[at];
        }
    });

    internal static IReadOnlyList<Option> Find(string query, Session session)
    {
        var words = Plain(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        var ranked = new List<(int Score, int Order, Option Option)>();
        var order = 0;
        foreach (var option in Options.All)
        {
            order++;
            if (!option.Shown(session)) continue;
            string name = Plain(option.Name), both = Plain(option.Name.English),
                rest = Plain($"{option.Also} {Say.Also(option.Id)} {option.Line} {option.Group} {option.Line} {option.Group}");
            var score = 0;
            foreach (var word in words)
            {
                var one = name.StartsWith(word) ? 100 : name.Contains(" " + word) ? 80 : both.Contains(word) ? 60 : rest.Contains(" " + word) || rest.StartsWith(word) ? 30 : word.Length > 3 && rest.Contains(word) ? 10 : -1;
                if (one < 0) { score = -1; break; }
                score += one;
            }
            if (score > 0) ranked.Add((score, order, option));
        }
        return ranked.OrderByDescending(r => r.Score).ThenBy(r => r.Order).Select(r => r.Option).Take(7).ToArray();
    }

    private void Search()
    {
        var query = _field.Text ?? "";
        _found = Find(query, Session.Current);
        _rows.Children.Clear();
        _at = 0;
        _lightY.Set(0);
        if (_found.Count > 0) _rows.Children.Add(_light);
        for (var i = 0; i < _found.Count; i++)
        {
            var option = _found[i];
            var place = Look.Words($"{Header.Names[option.Room]}", 13, FontWeight.Medium, Look.Faint);
            var line = Look.Words(option.Line, 13, FontWeight.Medium, Look.Soft);
            line.TextTrimming = TextTrimming.CharacterEllipsis;
            var words = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { Look.Words(option.Name, 15, FontWeight.SemiBold), line } };
            var row = new Grid { Width = Wide, Height = Row, ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { words, place } };
            words.Margin = new Thickness(22, 0, 16, 0);
            place.Margin = new Thickness(0, 0, 24, 0);
            Grid.SetColumn(place, 1);
            Canvas.SetTop(row, i * Row);
            _rows.Children.Add(row);
        }
        var rows = _found.Count * Row;
        if (_found.Count == 0 && query.Trim().Length > 1)
        {
            var none = Look.Words(new Say("Nothing matches. Try another word, such as brightness or controller."), 14, FontWeight.Medium, Look.Soft);
            Canvas.SetLeft(none, 22);
            Canvas.SetTop(none, 6);
            _rows.Children.Add(none);
            rows = 38;
        }
        _rows.Height = rows;
        _height.To(Bar + rows + (rows > 0 ? 9 : 0));
    }

    private void Move(int to) { if (_found.Count == 0) return; _at = Math.Clamp(to, 0, _found.Count - 1); _lightY.To(_at * Row); }

    private void Keys(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Up: Move(_at - 1); e.Handled = true; break;
            case Key.Down: Move(_at + 1); e.Handled = true; break;
            case Key.Enter: Choose(_at); e.Handled = true; break;
            case Key.Escape: Close(); e.Handled = true; break;
        }
    }

    private int Under(PointerEventArgs e)
    {
        var at = e.GetPosition(_rows);
        return at.X < 0 || at.X > Wide || at.Y < 0 || at.Y >= _found.Count * Row ? -1 : (int)(at.Y / Row);
    }

    protected override void OnPointerMoved(PointerEventArgs e) { base.OnPointerMoved(e); if (Under(e) is >= 0 and var i && i != _at) Move(i); }
    protected override void OnPointerPressed(PointerPressedEventArgs e) { base.OnPointerPressed(e); e.Handled = true; }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Handled = true;
        var index = Under(e);
        if (index >= 0) Choose(index);
        else if (!new Rect(_sheet.Bounds.Size).Contains(e.GetPosition(_sheet))) Close();
    }

    private void Choose(int index)
    {
        if (index < 0 || index >= _found.Count) return;
        var option = _found[index];
        Shut();
        _go(option);
    }

    public void Close() { (_before as Control)?.Focus(); Shut(); }

    private void Shut()
    {
        if (_closing) return;
        _closing = true;
        IsHitTestVisible = false;
        _open.Tune(0.16, 1).To(0, 0, () => Glass.Current?.Remove(this));
    }
}
