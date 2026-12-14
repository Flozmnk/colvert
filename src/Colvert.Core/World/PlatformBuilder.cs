namespace Colvert.Core.World;

public static class PlatformBuilder
{
    /// <summary>
    /// Calcule les plateformes : la partie visible du bord supérieur de chaque fenêtre
    /// (moins ce que recouvrent les fenêtres au-dessus d'elle), plus le sol de chaque écran.
    /// </summary>
    public static IReadOnlyList<Platform> Build(WorldSnapshot world, int minWidth = 40)
    {
        var result = new List<Platform>();

        foreach (var m in world.Monitors)
            result.Add(new Platform(-(m.Index + 1), PlatformKind.Floor,
                m.WorkArea.Bottom, m.WorkArea.Left, m.WorkArea.Right, m.WorkArea.Left));

        var windows = world.Windows;
        for (int i = 0; i < windows.Count; i++)
        {
            var b = windows[i].Bounds;
            int y = b.Top;
            if (!world.Monitors.Any(m => m.WorkArea.Top < y && y < m.WorkArea.Bottom)) continue;

            var visible = new List<(int a, int b)> { (b.Left, b.Right) };
            for (int j = 0; j < i && visible.Count > 0; j++)
            {
                var o = windows[j].Bounds;
                if (o.Top <= y && y < o.Bottom)
                    visible = Subtract(visible, o.Left, o.Right);
            }

            foreach (var (x1, x2) in visible)
                if (x2 - x1 >= minWidth)
                    result.Add(new Platform(windows[i].Id, PlatformKind.WindowTop, y, x1, x2, b.Left));
        }
        return result;
    }

    private static List<(int a, int b)> Subtract(List<(int a, int b)> intervals, int cutA, int cutB)
    {
        var output = new List<(int a, int b)>(intervals.Count + 1);
        foreach (var (a, b) in intervals)
        {
            if (cutB <= a || cutA >= b) { output.Add((a, b)); continue; }
            if (cutA > a) output.Add((a, cutA));
            if (cutB < b) output.Add((cutB, b));
        }
        return output;
    }
}
