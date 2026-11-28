using System.Windows.Media;

namespace Relay.Desktop.Motion;

/// <summary>
/// A critically-damped-by-default spring in Apple's terms (response + damping ratio), integrated per
/// frame. Interruptible by construction: changing <see cref="Target"/> mid-flight keeps the current
/// value and velocity, so motion never jumps or restarts (apple-design §3–4).
/// </summary>
public sealed class Spring(double value, double response = 0.35, double damping = 1.0)
{
    public double Value { get; private set; } = value;
    public double Velocity { get; private set; }
    public double Target { get; set; } = value;
    public double Response { get; set; } = response;
    public double Damping { get; set; } = damping;
    public bool IsSettled => Math.Abs(Target - Value) < 0.05 && Math.Abs(Velocity) < 0.05;

    /// <summary>Jump straight to the target (reduced motion, first layout).</summary>
    public void Snap()
    {
        Value = Target;
        Velocity = 0;
    }

    /// <summary>Advance by <paramref name="dt"/> seconds. Sub-stepped so slow frames stay stable.</summary>
    public void Step(double dt)
    {
        double k = Math.Pow(2 * Math.PI / Response, 2);  // stiffness for unit mass
        double c = 4 * Math.PI * Damping / Response;     // 2·ζ·√k
        int steps = Math.Max(1, (int)Math.Ceiling(dt / (1.0 / 240)));
        double h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            double a = k * (Target - Value) - c * Velocity;
            Velocity += a * h;
            Value += Velocity * h;
        }
        if (IsSettled)
        {
            Snap();
        }
    }
}

/// <summary>Drives a set of springs from the display's frame clock, only while something is moving.</summary>
public sealed class SpringDriver
{
    private readonly List<(Spring Spring, Action<double> Apply)> _springs = [];
    private TimeSpan _last;
    private bool _running;

    /// <summary>When true (Windows "Show animations" off), springs jump to their targets.</summary>
    public bool ReducedMotion { get; set; }

    public Spring Add(Spring spring, Action<double> apply)
    {
        _springs.Add((spring, apply));
        apply(spring.Value);
        return spring;
    }

    /// <summary>Call after changing any target.</summary>
    public void Kick()
    {
        if (ReducedMotion)
        {
            foreach ((Spring s, Action<double> apply) in _springs)
            {
                s.Snap();
                apply(s.Value);
            }
            return;
        }
        if (!_running)
        {
            _running = true;
            _last = TimeSpan.Zero;
            CompositionTarget.Rendering += OnFrame;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
        if (_last == TimeSpan.Zero || now == _last)
        {
            _last = now;
            return;
        }
        double dt = Math.Min((now - _last).TotalSeconds, 1.0 / 20); // clamp after a stall
        _last = now;
        bool moving = false;
        foreach ((Spring s, Action<double> apply) in _springs)
        {
            if (!s.IsSettled)
            {
                s.Step(dt);
                apply(s.Value);
                moving |= !s.IsSettled;
            }
        }
        if (!moving)
        {
            CompositionTarget.Rendering -= OnFrame;
            _running = false;
        }
    }
}
