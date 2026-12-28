using System.Reflection;
using System.Text.Json;
using AstroHybrid.App.Services;

namespace Astroport.Text;

/// <summary>A language of the launcher. English is in the code; every other one is a file of Text/Languages.</summary>
public sealed record Tongue(string Code, string Name, char Mark, string Thousands, int Game, string? Glyphs = null)
{
    /// <summary>Game is the number the console gives the language; Glyphs, the desktop's fonts for the letters ours do not have.</summary>
    public static readonly Tongue[] All =
    [
        new("en", "English", '.', ",", 1),
        new("es", "Español", ',', ".", 20),
        new("pt", "Português", ',', ".", 17),
        new("fr", "Français", ',', "\u202f", 2),
        new("de", "Deutsch", ',', ".", 4),
        new("it", "Italiano", ',', ".", 5),
        new("pl", "Polski", ',', "\u00a0", 16),
        new("ru", "Русский", ',', "\u00a0", 8),
        new("ja", "日本語", '.', ",", 0, "Yu Gothic UI, Noto Sans CJK JP, Noto Sans JP"),
        new("zh", "简体中文", '.', ",", 11, "Microsoft YaHei UI, Noto Sans CJK SC, Noto Sans SC"),
    ];

    /// <summary>These are written without spaces between sentences.</summary>
    public bool Tight => Glyphs is not null;

    public string[] Units => Code switch { "fr" => ["o", "Ko", "Mo", "Go", "To"], "ru" => ["Б", "КБ", "МБ", "ГБ", "ТБ"], _ => ["B", "KB", "MB", "GB", "TB"] };

    public static Tongue OfThePc { get; } = Named(DesktopLanguage.Name) ?? All[0];
    /// <summary>The chosen one, or the PC's when nothing was chosen.</summary>
    public static Tongue Find(string? code) => Named(code) ?? OfThePc;
    private static Tongue? Named(string? code) => string.IsNullOrEmpty(code) ? null : All.FirstOrDefault(t => code.StartsWith(t.Code, StringComparison.OrdinalIgnoreCase));

    private Dictionary<string, string>? _words;
    /// <summary>English text to this language. Read only when the language is used.</summary>
    internal Dictionary<string, string> Words => _words ??= Read();

    private Dictionary<string, string> Read()
    {
        if (this == All[0]) return [];
        try
        {
            using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream($"words.{Code}.json");
            return file is null ? [] : JsonSerializer.Deserialize(file, CoreJson.Default.DictionaryStringString) ?? [];
        }
        catch (JsonException) { return []; } // English is always there
    }
}
