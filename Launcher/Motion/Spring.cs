namespace Astroport.Motion;

/// <summary>
/// A damped spring solved exactly, so it behaves the same at 60 and at 240 Hz. A new target keeps the speed the value
/// already has: an animation can be interrupted at any point without a jump.
/// </summary>
public struct SpringState
{
    public double Value, Velocity, Target;
    private double _omega, _zeta;

    /// <param name="response">Seconds the spring takes to answer; about the length of the animation.</param>
    /// <param name="damping">1 stops without going past the target; lower values bounce a little.</param>
    public SpringState(double value, double response = 0.4, double damping = 1)
    {
        Value = Target = value;
        Tune(response, damping);
    }

    public void Tune(double response, double damping)
    {
        _omega = Math.Tau / Math.Max(0.01, response);
        _zeta = damping;
    }

    public bool Resting(double epsilon = 0.0005) => Math.Abs(Value - Target) < epsilon && Math.Abs(Velocity) < epsilon * 20;

    public void Step(double dt)
    {
        double x = Value - Target, v = Velocity;
        if (_zeta < 0.999)
        {
            double wd = _omega * Math.Sqrt(1 - _zeta * _zeta), e = Math.Exp(-_zeta * _omega * dt);
            double c = Math.Cos(wd * dt), s = Math.Sin(wd * dt);
            Value = Target + e * (x * c + (v + _zeta * _omega * x) / wd * s);
            Velocity = e * (v * c - (_zeta * _omega * v + _omega * _omega * x) / wd * s);
        }
        else
        {
            double e = Math.Exp(-_omega * dt), k = v + _omega * x;
            Value = Target + e * (x + k * dt);
            Velocity = e * (v - k * _omega * dt);
        }
    }

    public void Land() { Value = Target; Velocity = 0; }
}
