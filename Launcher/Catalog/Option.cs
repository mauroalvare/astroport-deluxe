using AstroHybrid.App.Models;
using Astroport.Text;
using Astroport.Ui;

namespace Astroport;

public enum Room { Home, Graphics, Controls, Game, Install, Advanced, About }

public enum Kind { Switch, Segments, Picker, Amount, Action }

/// <summary>One setting: its only place in the launcher, its words and how it reads and writes the saved settings.</summary>
public sealed class Option
{
    public required string Id { get; init; }
    public required Room Room { get; init; }
    public required Say Group { get; init; }
    public required Say Name { get; init; }
    /// <summary>One line: what changes.</summary>
    public required Say Line { get; init; }
    /// <summary>The longer explanation, shown on the Moon.</summary>
    public Func<Say>? Detail { get; init; }
    /// <summary>What it does to the frame rate and to the picture; empty when nothing.</summary>
    public Say Fps { get; init; }
    public Say Picture { get; init; }
    /// <summary>Other words a player may search for.</summary>
    public string Also { get; init; } = "";

    public Kind Kind { get; init; } = Kind.Switch;
    public Func<Session, IReadOnlyList<Choice>>? Choices { get; init; }
    /// <summary>The value each choice stands for; the position itself when missing.</summary>
    public Func<Session, IReadOnlyList<int>>? Values { get; init; }
    public (double From, double To, double Step) Range { get; init; }
    public Func<double, string>? Amount { get; init; }

    public Func<AppSettings, double> Read { get; init; } = _ => 0;
    public Action<AppSettings, double> Write { get; init; } = (_, _) => { };
    public Func<Session, double>? Best { get; init; }
    public Action<Session>? Do { get; init; }
    public Say Button { get; init; }
    /// <summary>Replaces the word on the button when the action changes with the state.</summary>
    public Func<Session, Say> ButtonNow { get; init; } = _ => default;
    private Say Word => ButtonNow(S) is { Empty: false } now ? now : Button;

    /// <summary>False when the game cannot do it on that system.</summary>
    public bool Windows { get; init; } = true;
    public bool Linux { get; init; } = true;
    public Func<Session, bool> Shown { get; init; } = _ => true;
    /// <summary>Why it cannot be used now.</summary>
    public Func<Session, Say> Closed { get; init; } = _ => default;
    /// <summary>Two settings that get in each other's way.</summary>
    public Func<Session, Say> Clash { get; init; } = _ => default;
    /// <summary>Replaces the line when what matters is the choice in use.</summary>
    public Func<Session, Say> LineNow { get; init; } = _ => default;

    private static Session S => Session.Current;

    public double Value => Read(S.Settings);
    public double Recommended => Best?.Invoke(S) ?? Read(S.Best);
    public bool AsRecommended => Kind == Kind.Action || Math.Abs(Value - Recommended) < 0.0001;
    public void Put(double value) => S.Change(s => Write(s, value));
    public void Restore() => Put(Recommended);

    public int Index(double value)
    {
        if (Values is null) return (int)value;
        var values = Values(S);
        for (var i = 0; i < values.Count; i++) if (values[i] == (int)value) return i;
        return -1;
    }

    public void PutIndex(int index) => Put(Values is null ? index : Values(S)[index]);

    public string Say(double value) => Kind switch
    {
        Kind.Switch => value > 0 ? new Say("On|switch") : new Say("Off|switch"),
        Kind.Amount => Amount!(value),
        Kind.Action => "",
        _ => Choices!(S) is var choices && Index(value) is var i && i >= 0 && i < choices.Count ? choices[i].Label : "",
    };

    public IEditor Editor()
    {
        switch (Kind)
        {
            case Kind.Switch: return new Switch(() => Value > 0, on => Put(on ? 1 : 0));
            case Kind.Amount: return new Slide(Range.From, Range.To, Range.Step, () => Value, Put, Amount!);
            case Kind.Segments: return new Segments(Choices!(S).Select(c => c.Label).ToArray(), () => Index(Value), PutIndex);
            case Kind.Picker: return new Picker(Marked, () => Index(Value), PutIndex);
            default:
                var button = new ActionButton(() => Word);
                button.Clicked += () => Do!(S);
                return button;
        }
    }

    private IReadOnlyList<Choice> Marked()
    {
        var best = Index(Recommended);
        return Choices!(S).Select((c, i) => i == best && !c.Recommended ? c with { Recommended = true } : c).ToArray();
    }
}
