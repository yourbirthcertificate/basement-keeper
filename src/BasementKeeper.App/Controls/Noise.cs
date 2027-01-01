namespace BasementKeeper.App.Controls;

/// <summary>Repeatable noise from 0 to 1, so hand-drawn shapes stay the same between runs.</summary>
internal static class Noise
{
    public static double At(int x, int y, int seed)
    {
        unchecked
        {
            var h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h = (h ^ (h >> 16)) * 2246822519u;
            return (h ^ (h >> 15)) / (double)uint.MaxValue;
        }
    }

    public static double Smooth(double x, double y, int seed)
    {
        int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
        double tx = Ease(x - left), ty = Ease(y - top);
        var upper = Mix(At(left, top, seed), At(left + 1, top, seed), tx);
        var lower = Mix(At(left, top + 1, seed), At(left + 1, top + 1, seed), tx);
        return Mix(upper, lower, ty);
    }

    /// <summary>Three layers of smooth noise: big bends, small bends and a little grit.</summary>
    public static double Rough(double x, double y, int seed) =>
        0.55 * Smooth(x, y, seed) + 0.3 * Smooth(x * 2, y * 2, seed + 1) + 0.15 * Smooth(x * 5, y * 5, seed + 2);

    private static double Ease(double t) => t * t * (3 - 2 * t);

    private static double Mix(double a, double b, double t) => a + (b - a) * t;
}
