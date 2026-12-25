using Avalonia;
using Avalonia.Controls;

namespace Album.UI;

/// <summary>Krótkie ruchy liczone klatka po klatce. Każdy da się przerwać i zacząć od miejsca, w którym stanął.</summary>
public sealed class Anim
{
    bool _stopped;
    public void Stop() => _stopped = true;

    public static double Out(double t) => 1 - Math.Pow(1 - t, 3);
    public static double InOut(double t) => t < .5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
    /// <summary>Krzywa ruchu z Windows 11: rusza od razu i długo hamuje.</summary>
    public static double Slow(double t) => 1 - Math.Pow(1 - t, 4.5);
    /// <summary>Lekko przestrzeli i wróci, jak coś, co ma ciężar.</summary>
    public static double Spring(double t) => 1 + 2.4 * Math.Pow(t - 1, 3) + 1.4 * Math.Pow(t - 1, 2);

    public static Anim Run(Visual v, double ms, Action<double> step, Action? done = null, Func<double, double>? ease = null, double delay = 0)
    {
        var a = new Anim(); ease ??= Out;
        if (!Motion.Allowed || TopLevel.GetTopLevel(v) is not { } top) { step(1); done?.Invoke(); return a; }
        TimeSpan? start = null;
        if (delay > 0) step(0);
        void Tick(TimeSpan now)
        {
            if (a._stopped) return;
            start ??= now;
            var t = Math.Clamp(((now - start.Value).TotalMilliseconds - delay) / ms, 0, 1);
            step(t >= 1 ? 1 : ease(t));
            if (t >= 1) done?.Invoke(); else top.RequestAnimationFrame(Tick);
        }
        top.RequestAnimationFrame(Tick);
        return a;
    }
}

public static class Motion
{
    /// <summary>Album rusza się zawsze. Kto woli spokój, wyłącza animacje w menu.</summary>
    public static bool Allowed { get; set; } = true;
}
