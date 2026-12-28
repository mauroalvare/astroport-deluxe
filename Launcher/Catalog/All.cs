namespace Astroport;

public static partial class Options
{
    /// <summary>The options of this system, in the order of the pages. Built on first use: the pages are filled by then.</summary>
    public static Option[] All => _all ??= Every.Where(o => Here.Linux ? o.Linux : o.Windows).ToArray();
    private static Option[]? _all;

    internal static IEnumerable<Option> Every => [.. Graphics, .. World, .. Controls, .. Game, .. Installing, .. Advanced, .. AboutThis];

    public static IEnumerable<Option> In(Room room) => All.Where(o => o.Room == room);
}
