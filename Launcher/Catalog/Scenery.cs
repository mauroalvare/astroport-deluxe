using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

public static partial class Options
{
    private static readonly (string Key, Say Name, Say Line, Say Fps, Say Picture, (Say Name, Say Line)[] Choices)[] SceneryWords =
    [
        ("shadows", new("Shadows"), new("From the Sun and the spotlights."), Lots, new("Less depth when lower"),
        [
            (new("Original|shadows"), default), (new("Medium|shadows"), new("Seen up to half the distance.")),
            (new("Low|shadows"), new("Also less defined.")), (new("Off|shadows"), new("The Sun casts none.")),
        ]),
        ("drawDistance", new("View distance"), new("Farther things are not drawn and may appear suddenly."), Lots, new("Emptier background"),
            [(new("Original"), default), ("75 %", default), ("50 %", default), ("25 %", default), ("10 %", default)]),
        ("models", new("Detail of the models"), new("How soon they change to simpler versions."), new("Some more when lower"), new("Simpler shapes"),
        [
            (new("Original"), default), (new("Lower"), new("They change at half the distance.")),
            (new("Lowest"), new("They change at a quarter.")), (new("One step less everywhere"), default),
        ]),
        ("textures", new("Textures"), new("The lower ones take less video memory."), Little, new("Blurrier when lower"),
        [
            (new("Original|shadows"), default), (new("Slightly softer|textures"), default), (new("4K ones at half size"), new("For cards with 8 GB.")),
            (new("Low|shadows"), new("Blurrier.")), (new("Lowest|textures"), new("The two previous ones together.")),
        ]),
        ("ao", new("Shade in corners"), new("Soft darkening where two things meet."), new("Some more without it"), new("Flatter without it"), OnOff),
        ("ssr", new("Reflections"), new("On shiny floors and water."), new("Some more without them"), new("Duller floors"), OnOff),
        ("sss", new("Contact shadows"), new("The small ones under each object."), new("Some more without them|effects"), new("Objects seem to float"), OnOff),
        ("dof", new("Blurred background"), new("Like in a photograph."), Little, new("Everything in focus without it"), OnOff),
        ("atmosphere", new("Haze and light beams"), new("Air that can be seen."), new("Some more without them"), new("Clearer, less depth"), OnOff),
        ("aa", new("Edge smoothing"), new("Off leaves jagged edges and some grain."), Little, new("Jagged without it"), OnOff),
        ("clouds", new("Clouds"), new("How finely they are drawn."), Little, default, [(new("Original|shadows"), default), (new("Low|shadows"), default)]),
        ("water", new("Water"), new("Relief of seas, lakes and rivers."), Little, new("Flatter waves"), [(new("Original"), default), (new("Low"), default)]),
    ];

    private static (Say, Say)[] OnOff => [(new("On|switch"), default), (new("Off|switch"), default)];

    private static Option Detail((string Key, Say Name, Say Line, Say Fps, Say Picture, (Say Name, Say Line)[] Choices) w)
    {
        var setting = ModdedGraphics.Settings.First(s => s.Key == w.Key);
        if (setting.Choices.Length != w.Choices.Length) throw new InvalidOperationException("scenery choices differ: " + w.Key);
        // Switches read as switches: on is the original game.
        var toggle = w.Choices.Length == 2 && w.Choices[1].Name.English.StartsWith("Off");
        return new Option
        {
            Id = "world-" + w.Key.ToLowerInvariant(), Room = Room.Graphics, Group = Scenery, Name = w.Name, Line = w.Line, Fps = w.Fps, Picture = w.Picture,
            Kind = toggle ? Kind.Switch : w.Choices.Length == 2 ? Kind.Segments : Kind.Picker, Also = setting.Label + " " + setting.Tooltip,
            Choices = toggle ? null : _ => w.Choices.Select(c => new Choice(c.Name, c.Line.Empty ? "" : c.Line.ToString())).ToArray(),
            Read = s => { var v = ModdedGraphics.Choice(s.ModdedGraphics, setting); return toggle ? 1 - v : v; },
            Write = (s, v) => { s.ModdedGraphics ??= []; var c = toggle ? 1 - (int)v : (int)v; if (c == 0) s.ModdedGraphics.Remove(w.Key); else s.ModdedGraphics[w.Key] = c; },
            Best = _ => toggle ? 1 : 0,
            Closed = s => s.Settings.PhysicsFixes ? default : new("Needs the physics fixes, in Advanced."),
        };
    }

    public static readonly Option[] World = [.. SceneryWords.Select(Detail)];
}
