namespace Astroport;

public static partial class Options
{
    /// <summary>Every option of the launcher, in the order of its pages. Built on first use: the pages are filled by then.</summary>
    public static Option[] All => _all ??= [.. Graphics, .. World, .. Controls, .. Game, .. Installing, .. Advanced, .. AboutThis];
    private static Option[]? _all;

    public static IEnumerable<Option> In(Room room) => All.Where(o => o.Room == room);
}
