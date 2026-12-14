using Colvert.Core.Geometry;

namespace Colvert.Core.World;

/// <summary>Une fenêtre ouverte d'une autre appli.</summary>
public sealed record WindowInfo(long Id, RectI Bounds);

/// <summary>Un écran. <paramref name="Scale"/> = DPI / 96.</summary>
public sealed record MonitorInfo(int Index, RectI Bounds, RectI WorkArea, double Scale);

/// <summary>
/// Photo du bureau à un instant. <see cref="Windows"/> est ordonnée du plus haut
/// au plus bas dans l'empilement (la première fenêtre est devant toutes les autres).
/// </summary>
public sealed record WorldSnapshot(IReadOnlyList<WindowInfo> Windows, IReadOnlyList<MonitorInfo> Monitors)
{
    public static readonly WorldSnapshot Empty = new(Array.Empty<WindowInfo>(), Array.Empty<MonitorInfo>());
}

public enum PlatformKind { Floor, WindowTop }

/// <summary>
/// Un segment horizontal sur lequel Colvert peut se tenir, à la hauteur <see cref="Y"/>,
/// de <see cref="X1"/> à <see cref="X2"/>. <see cref="OwnerLeft"/> est le bord gauche de
/// la fenêtre propriétaire (ou de l'écran pour un sol), pour suivre ses déplacements.
/// Pour un sol : OwnerId = -(index de l'écran + 1).
/// </summary>
public readonly record struct Platform(long OwnerId, PlatformKind Kind, int Y, int X1, int X2, int OwnerLeft)
{
    public bool ContainsX(double x) => x >= X1 && x <= X2;
}
