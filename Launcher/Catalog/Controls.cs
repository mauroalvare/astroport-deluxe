using AstroHybrid.App.Models;
using AstroHybrid.App.Services;
using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

public static partial class Options
{
    private static readonly Say Pad = new("Controller");
    private static readonly Say Feel = new("Vibration and triggers");
    private static readonly Say Tilt = new("Motion and tilt");
    private static readonly Say Desk = new("Keyboard and mouse");

    private static bool Keyboard(Session s) => s.Settings.Controller == KeyBindings.KeyboardControllerIndex;
    private static bool Pads(Session s) => !Keyboard(s);
    /// <summary>A PlayStation controller is in use, or could be: nothing was detected yet, or it is chosen by hand.</summary>
    private static bool Sony(Session s) => s.Settings.Controller == 1 || s.Settings.Controller == 0 && (s.Pads.Count == 0 || s.Pads.Any(p => p.Type is "DualSense" or "DualShock 4"));
    private static bool DualSense(Session s) => s.Settings.Controller == 1 || s.Settings.Controller == 0 && (s.Pads.Count == 0 || s.Pads.Any(p => p.Type == "DualSense"));
    private static bool Switch2(Session s) => s.Settings.Controller == 3 || s.Settings.Controller == 0 && s.Pads.Any(p => p.Type == "Switch Pro");
    private static bool Tilts(Session s) => Pads(s) && (s.Settings.Controller is 2 or 4 || s.Settings.Controller == 0 && (s.Pads.Count == 0 || s.Pads.Any(p => !p.HasMotionSensors)));

    private static readonly string[] CentreKeys = ["F9", "Home", "F12", "Insert"];
    private static readonly string[] CentreButtons = ["guide", "touchpad", "back", "start"];
    private static readonly int[] Tilting = [25, 50, 75, 100, 150, 200];
    private static readonly int[] Triggers = [0, 33, 66, 100];

    private static LinuxExtras Extras(AppSettings s) => s.Linux ??= new();
    private static int Near(int[] list, int value) => list.OrderBy(v => Math.Abs(v - value)).First();
    private static int Position(string[] list, string? value) => Math.Max(0, Array.FindIndex(list, v => string.Equals(v, value, StringComparison.OrdinalIgnoreCase)));

    public static readonly Option[] Controls =
    [
        new()
        {
            Id = "controller", Room = Room.Controls, Group = Pad, Kind = Kind.Picker,
            Name = new("Play with"),
            Line = new("Automatic recognises the controller you connect."),
            LineNow = s => s.Pads.Count == 0 || s.Settings.Controller != 0 ? default
                : new Say($"Connected: {string.Join(", ", s.Pads.Select(p => PadName(p)))}."),
            Detail = () => new("The game was made for the PlayStation 5 controller: with a DualSense, by cable or Bluetooth, it has everything, including the speaker, the triggers and the motion. Any other controller works too, and so do the keyboard and the mouse."),
            Also = "gamepad joystick dualsense dualshock xbox switch pro joystick",
            Choices = _ =>
            [
                new(new Say("Automatic")),
                new("PlayStation"),
                new("Xbox", new Say("And controllers that behave like one.")),
                new("Switch Pro"),
                new(new Say("Another controller")),
                .. Here.Linux ? Array.Empty<Choice>() : [new(new Say("Keyboard and mouse"))],
            ],
            Read = s => s.Controller, Write = (s, v) => s.Controller = (int)v, Best = _ => 0,
        },
        new()
        {
            Id = "prompts", Room = Room.Controls, Group = Pad, Kind = Kind.Segments,
            Name = new("Buttons shown in the game"),
            Line = new("The ones drawn in menus and signs."),
            Detail = () => new("With Xbox, the menus, the tutorials and the signs of the levels show A, B, X and Y instead of the PlayStation shapes. The game files are not touched: the drawings are swapped while it runs."),
            Also = "xbox icons glyphs prompts a b x y", Shown = Pads,
            Choices = _ => [new("PlayStation"), new("Xbox")],
            Read = s => s.ControllerPrompts, Write = (s, v) => s.ControllerPrompts = (int)v,
            Best = s => s.Settings.Controller == 2 || s.Settings.Controller == 0 && s.Pads.Count > 0 && s.Pads.All(p => p.Type == "Xbox") ? 1 : 0,
        },
        new()
        {
            Id = "centre-button", Room = Room.Controls, Group = Pad, Kind = Kind.Picker,
            Name = new("Button for the game menu"),
            Line = new("Vibration, FPS and cheats without leaving the game, and the way out."),
            Also = "control centre center guide touchpad menu", Shown = Pads,
            Choices = _ => [new(new Say("PS / Xbox button")), new(new Say("Touchpad")), new("Share / View"), new("Options / Menu")],
            Read = s => Position(CentreButtons, s.ControlCentreButton), Write = (s, v) => s.ControlCentreButton = CentreButtons[(int)v],
        },
        new()
        {
            Id = "centre-key", Room = Room.Controls, Group = Desk, Kind = Kind.Segments,
            Name = new("Key for the game menu"),
            Line = new("Vibration, FPS and cheats without leaving the game, and the way out."),
            Also = "control centre center f9 home menu",
            Choices = _ => CentreKeys.Select(k => new Choice(k switch { "Home" => new Say("Home|key"), "Insert" => "Insert", _ => k })).ToArray(),
            Read = s => Position(CentreKeys, s.ControlCentreKey), Write = (s, v) => s.ControlCentreKey = CentreKeys[(int)v],
        },
        new()
        {
            Id = "rumble", Room = Room.Controls, Group = Feel, Kind = Kind.Amount,
            Name = new("Vibration"),
            Line = new("0 % turns it off."),
            Detail = () => new("The game vibrates with every step, every surface and every blow. 70 % feels like the console on most controllers; above 100 % it is stronger than the original."),
            Also = "rumble haptics", Shown = Pads, Range = (0, RumbleSetting.MaxPercent, 5), Amount = v => $"{v:0} %",
            Read = s => s.EffectiveRumblePercent, Write = (s, v) => { s.RumblePercent = RumbleSetting.ClampPercent((int)v); s.Rumble = RumbleSetting.ToLegacyIndex(s.RumblePercent); },
        },
        new()
        {
            Id = "switch-boost", Room = Room.Controls, Group = Feel,
            Name = new("Stronger vibration on Switch Pro"),
            Line = new("Its motors are weaker than those of the others."),
            Also = "nintendo", Shown = s => Pads(s) && Switch2(s), Read = s => s.SwitchBoost ? 1 : 0, Write = (s, v) => s.SwitchBoost = v > 0,
        },
        new()
        {
            Id = "triggers", Linux = false, Room = Room.Controls, Group = Feel, Kind = Kind.Segments,
            Name = new("Trigger resistance"),
            Line = new("How hard L2 and R2 push back on a DualSense."),
            Detail = () => new("The game stiffens the triggers when you squeeze a sponge or pull a lever. It only changes how they feel: everything works the same with the resistance off."),
            Also = "adaptive triggers l2 r2", Shown = s => Pads(s) && DualSense(s),
            Values = _ => Triggers,
            Choices = _ => [new(new Say("Off|feature")), new(new Say("Light")), new(new Say("Medium")), new(new Say("Full"))],
            Read = s => Near(Triggers, s.TriggerStrength), Write = (s, v) => s.TriggerStrength = (int)v,
        },
        new()
        {
            Id = "speaker", Room = Room.Controls, Group = Feel,
            Name = new("Controller speaker"),
            Line = new("Some sounds come out of the DualSense."),
            Detail = () => new("Turn it off to play in silence with headphones. The vibration stays on."),
            Also = "speaker sound", Shown = s => Pads(s) && DualSense(s), Read = s => s.DualSenseSpeaker ? 1 : 0, Write = (s, v) => s.DualSenseSpeaker = v > 0,
        },
        new()
        {
            Id = "speaker-volume", Room = Room.Controls, Group = Feel, Kind = Kind.Amount,
            Name = new("Speaker volume"),
            Line = new("Only the one in the controller."),
            Shown = s => Pads(s) && DualSense(s) && s.Settings.DualSenseSpeaker, Range = (0, 100, 5), Amount = v => $"{v:0} %",
            Read = s => Math.Clamp(s.DualSenseSpeakerVolume, 0, 100), Write = (s, v) => s.DualSenseSpeakerVolume = (int)v,
        },
        new()
        {
            Id = "wireless-haptics", Windows = false, Room = Room.Controls, Group = Feel,
            Name = new("Fine vibration over Bluetooth"),
            Line = new("The DualSense vibrates in detail also without a cable."),
            Also = "haptics wireless", Shown = s => Pads(s) && DualSense(s), Read = s => Extras(s).WirelessHaptics ? 1 : 0, Write = (s, v) => Extras(s).WirelessHaptics = v > 0,
        },
        new()
        {
            Id = "motion", Room = Room.Controls, Group = Tilt,
            Name = new("Motion sensors"),
            Line = new("Tilting the controller moves things in the game."),
            Detail = () => new("The ship and parts of some levels are steered by tilting the controller. With one that has no sensors, the right stick does it."),
            Also = "gyro tilt", Shown = Pads, Read = s => s.MotionControls ? 1 : 0, Write = (s, v) => s.MotionControls = v > 0,
        },
        new()
        {
            Id = "tilt-hold", Room = Room.Controls, Group = Tilt, Kind = Kind.Segments,
            Name = new("Tilt with the right stick"),
            Line = new("The View button changes the stick from camera to tilt."),
            Also = "gyro xbox view back select", Shown = Tilts,
            Choices = _ => [new(new Say("While held")), new(new Say("Press to change"))],
            Read = s => s.TiltToggle ? 1 : 0, Write = (s, v) => s.TiltToggle = v > 0,
        },
        new()
        {
            Id = "tilt-strength", Room = Room.Controls, Group = Tilt, Kind = Kind.Segments,
            Name = new("Strength of the tilt"),
            Line = new("How far the stick tilts."),
            Shown = Tilts, Values = _ => Tilting, Choices = _ => Tilting.Select(v => new Choice($"{v} %")).ToArray(),
            Read = s => Near(Tilting, s.TiltStrength), Write = (s, v) => s.TiltStrength = (int)v,
        },
        new()
        {
            Id = "tilt-x", Room = Room.Controls, Group = Tilt,
            Name = new("Reverse left and right"), Line = new("Only for the tilt."),
            Also = "invert x", Shown = Tilts, Read = s => s.TiltInvertX ? 1 : 0, Write = (s, v) => s.TiltInvertX = v > 0,
        },
        new()
        {
            Id = "tilt-y", Room = Room.Controls, Group = Tilt,
            Name = new("Reverse up and down"), Line = new("Only for the tilt."),
            Also = "invert y", Shown = Tilts, Read = s => s.TiltInvertY ? 1 : 0, Write = (s, v) => s.TiltInvertY = v > 0,
        },
        new()
        {
            Id = "keys", Linux = false, Room = Room.Controls, Group = Desk, Kind = Kind.Action,
            Name = new("Keys"),
            Line = new("Choose the key or mouse button for each action."),
            LineNow = s => s.Settings.KeyBindings is null ? default : new Say("You have your own keys."),
            Detail = () => new("The keyboard always works, even with a controller connected. While you play, F7 frees the mouse."),
            Also = "keyboard bindings remap wasd", Button = new("Change"), Do = _ => Shell.Current.Dive(KeysPage.Make()),
        },
        new()
        {
            Id = "mouse", Linux = false, Room = Room.Controls, Group = Desk, Kind = Kind.Amount,
            Name = new("Mouse speed"),
            Line = new("How fast the camera turns."),
            Also = "sensitivity", Range = (0.1, 5, 0.1), Amount = v => Decimal(v, "0.0") + "×",
            Read = s => KeyBindings.ClampSensitivity(s.MouseSensitivity), Write = (s, v) => s.MouseSensitivity = Math.Round(v, 1),
        },
    ];

    public static string PadName(ControllerInfo pad) => pad.Type switch
    {
        "DualSense" => "DualSense", "DualShock 4" => "DualShock 4", "Switch Pro" => "Switch Pro", "Xbox" => "Xbox", _ => pad.Name,
    };

    internal static string Decimal(double value, string format) =>
         value.ToString(format, System.Globalization.CultureInfo.InvariantCulture).Replace('.', Text.Say.Tongue.Mark);
}
