using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace Astroport.Motion;

/// <summary>Runs every spring of the window once per frame, and nothing at all while they rest.</summary>
public static class Mover
{
    private static readonly List<Glide> Active = [];
    private static TopLevel? _top;
    private static bool _running;
    private static TimeSpan _last;

    /// <summary>Windows' "animation effects" switch: off makes everything appear in place.</summary>
    public static bool Calm { get; set; } = AnimationsOff();

    /// <summary>After every step, for what has to stay with something that moves.</summary>
    public static event Action? Stepped;

    public static void Attach(TopLevel top) { _top = top; Wake(); }

    internal static void Add(Glide glide)
    {
        if (!Active.Contains(glide)) Active.Add(glide);
        Wake();
    }

    private static void Wake()
    {
        if (_running || _top is null || Active.Count == 0) return;
        _running = true;
        _last = TimeSpan.MinValue;
        _top.RequestAnimationFrame(Frame);
    }

    private static void Frame(TimeSpan now)
    {
        // The first frame after a rest has no previous one to measure from.
        var dt = _last == TimeSpan.MinValue ? 1 / 120.0 : Math.Clamp((now - _last).TotalSeconds, 0, 1 / 20.0);
        _last = now;
        for (var i = Active.Count - 1; i >= 0; i--)
        {
            if (i < Active.Count && !Active[i].Step(dt)) Active.RemoveAt(i);
        }
        Stepped?.Invoke();
        if (Active.Count > 0) _top!.RequestAnimationFrame(Frame);
        else _running = false;
    }

    private static bool AnimationsOff()
    {
        if (!OperatingSystem.IsWindows()) return false;
        try { return SystemParametersInfoW(0x1042, 0, out var on, 0) && on == 0; } catch { return false; }
    }

    [DllImport("user32.dll", ExactSpelling = true)] private static extern bool SystemParametersInfoW(uint action, uint parameter, out int value, uint flags);
}

/// <summary>A value of the interface that moves with a spring and tells its owner every time it changes.</summary>
public sealed class Glide
{
    private SpringState _spring;
    private readonly Action<double> _apply;
    private readonly double _epsilon;
    private double _delay;
    private Action? _landed;

    public Glide(double value, double response, double damping, Action<double> apply, double epsilon = 0.002)
    {
        _spring = new SpringState(value, response, damping);
        _apply = apply;
        _epsilon = epsilon;
        apply(value);
    }

    public double Value => _spring.Value;
    public double Target => _spring.Target;

    public Glide Tune(double response, double damping) { _spring.Tune(response, damping); return this; }

    public void To(double target, double delay = 0, Action? landed = null)
    {
        _landed = landed;
        if (Mover.Calm) { Set(target); return; }
        _delay = delay;
        _spring.Target = target;
        if (_spring.Resting(_epsilon) && landed is null) return;
        Mover.Add(this);
    }

    /// <summary>Starts from here with this speed, for a gesture that hands over to the animation.</summary>
    public void Push(double velocity) { _spring.Velocity = velocity; Mover.Add(this); }

    public void Set(double value)
    {
        _spring.Target = value;
        _spring.Land();
        _apply(value);
        Finish();
    }

    public void From(double value) { _spring.Value = value; _spring.Velocity = 0; _apply(value); }

    internal bool Step(double dt)
    {
        if (_delay > 0) { _delay -= dt; return true; }
        _spring.Step(dt);
        if (!_spring.Resting(_epsilon)) { _apply(_spring.Value); return true; }
        _spring.Land();
        _apply(_spring.Value);
        Finish();
        return false;
    }

    private void Finish() { var landed = _landed; _landed = null; landed?.Invoke(); }
}
