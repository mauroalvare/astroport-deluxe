using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Astroport.Text;

/// <summary>
/// A text of the launcher, written in English where it is used and shown in the language of the moment. What follows a bar
/// ("Off|shadows") is not shown: it tells apart two equal English words that other languages say differently.
/// </summary>
public readonly struct Say : IEquatable<Say>
{
    public static Tongue Tongue { get; private set; } = Tongue.OfThePc;
    public static event Action? Changed;

    public static void Use(Tongue tongue)
    {
        if (tongue == Tongue) return;
        Tongue = tongue;
        Changed?.Invoke();
    }

#if DEBUGSHOTS
    internal static readonly HashSet<string> Missing = [];
#endif
    private readonly string? _text;
    private readonly object[]? _values;
    private readonly bool _raw;

    public Say(string english) => _text = english;
    public Say(Phrase english) => (_text, _values) = (english.Text, english.Values);
    private Say(string text, bool raw, object[]? values = null) => (_text, _raw, _values) = (text, raw, values);

    /// <summary>A name or a text from somewhere else: the same in every language.</summary>
    public static implicit operator Say(string same) => new(same, true);
    public static implicit operator string(Say text) => text.ToString();
    /// <summary>Two sentences, one after the other.</summary>
    public static Say operator +(Say a, Say b) => a.Empty ? b : b.Empty ? a : new("\u0001", true, [a, b]);

    public string English => Told(Tongue.All[0]);
    public override string ToString() => Told(Tongue);
    public bool Empty => string.IsNullOrEmpty(_text);
    /// <summary>An empty text is no text: a choice that is not closed, a line that says nothing.</summary>
    public string? OrNull => Empty ? null : ToString();

    private string Told(Tongue tongue)
    {
        if (string.IsNullOrEmpty(_text)) return "";
        if (_text == "\u0001") return ((Say)_values![0]).Told(tongue) + (tongue.Tight ? "" : " ") + ((Say)_values[1]).Told(tongue);
        if (_raw) return _text;
        if (!tongue.Words.TryGetValue(_text, out var text))
        {
#if DEBUGSHOTS
            if (tongue != Tongue.All[0]) Missing.Add(_text);
#endif
            text = _text.IndexOf('|') is > 0 and var bar ? _text[..bar] : _text;
        }
        if (_values is null) return text;
        var all = new StringBuilder(text.Length + 32);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '{' && i + 2 < text.Length && text[i + 2] == '}' && text[i + 1] - '0' is var n && n >= 0 && n < _values.Length)
            {
                all.Append(_values[n] switch
                {
                    Say inside => inside.Told(tongue),
                    long count => Count(count, tongue),
                    double number => number.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', tongue.Mark),
                    var other => other.ToString(),
                });
                i += 2;
            }
            else all.Append(text[i]);
        }
        return all.ToString();
    }

    /// <summary>Other words a player may search an option by, in the language of the moment.</summary>
    public static string Also(string option) => Tongue.Words.GetValueOrDefault("?" + option) ?? (option.LastIndexOf('-') is > 0 and var end ? Tongue.Words.GetValueOrDefault("?" + option[..end], "") : "");

    public bool Equals(Say other) => _text == other._text && ToString() == other.ToString();
    public override bool Equals(object? other) => other is Say say && Equals(say);
    public override int GetHashCode() => _text?.GetHashCode() ?? 0;
    public static bool operator ==(Say a, Say b) => a.Equals(b);
    public static bool operator !=(Say a, Say b) => !a.Equals(b);

    // ---------- Dates, numbers and sizes ----------

    private static readonly Say[] Months = [new("January"), new("February"), new("March"), new("April"), new("May"), new("June"), new("July"), new("August"), new("September"), new("October"), new("November"), new("December")];

    /// <summary>"today at 23:10", "yesterday at 9:05", "on 3 March".</summary>
    public static Say When(DateTime local, DateTime? now = null)
    {
        var today = (now ?? DateTime.Now).Date;
        var clock = $"{local.Hour}:{local.Minute:00}";
        if (local.Date == today) return new($"today at {clock}");
        if (local.Date == today.AddDays(-1)) return new($"yesterday at {clock}");
        var (day, month) = (local.Day, Months[local.Month - 1]);
        return local.Year == today.Year ? new($"on {day} {month}") : new($"on {day} {month} {local.Year}");
    }

    /// <summary>"1,702". Four digits stay together where a point or a space separates them: "1702".</summary>
    public static string Count(long value) => Count(value, Tongue);

    private static string Count(long value, Tongue tongue)
    {
        var text = value.ToString(CultureInfo.InvariantCulture);
        if (text.Length < (tongue.Thousands == "," ? 4 : 5)) return text;
        for (var i = text.Length - 3; i > 0; i -= 3) text = text.Insert(i, tongue.Thousands);
        return text;
    }

    /// <summary>Rounded so that it does not dance: seconds in tens, then minutes.</summary>
    public static Say Remaining(TimeSpan left)
    {
        var seconds = left.TotalSeconds;
        if (seconds < 8) return new("A few seconds left");
        if (seconds < 55) return new($"About {(int)Math.Ceiling(seconds / 10) * 10} seconds left");
        var minutes = (int)Math.Round(seconds / 60);
        return minutes <= 1 ? new("About a minute left") : new($"About {minutes} minutes left");
    }

    /// <summary>"12.4 GB" with the decimal mark of the language.</summary>
    public static string Size(long bytes)
    {
        double value = bytes;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var unit = 0;
        while (value >= 1000 && unit < units.Length - 1) { value /= 1024; unit++; }
        var text = value.ToString(value >= 100 || unit < 2 ? "0" : "0.0", CultureInfo.InvariantCulture);
        return text.Replace('.', Tongue.Mark) + "\u00a0" + units[unit];
    }
}

/// <summary>Keeps an interpolated text apart from its values: "{0} free" can then be found in a language file.</summary>
[InterpolatedStringHandler]
public readonly struct Phrase(int literals, int holes)
{
    private readonly StringBuilder _text = new(literals + holes * 3);
    private readonly List<object> _values = new(holes);
    internal string Text => _text.ToString();
    internal object[] Values => [.. _values];

    public void AppendLiteral(string text) => _text.Append(text);
    public void AppendFormatted(Say value) => Put(value);
    public void AppendFormatted(string? value) => Put(value ?? "");
    public void AppendFormatted(int value) => Put(value);
    public void AppendFormatted(long value) => Put(value);
    public void AppendFormatted(double value) => Put(value);
    public void AppendFormatted(double value, string format) => Put((Say)value.ToString(format, CultureInfo.InvariantCulture).Replace('.', Say.Tongue.Mark));

    private void Put(object value)
    {
        _text.Append('{').Append(_values.Count).Append('}');
        _values.Add(value);
    }
}
