namespace Colvert.Core.Physics;

public static class JumpPlanner
{
    /// <summary>
    /// Vitesse de départ pour sauter de (x0, y0) et retomber sur (x1, y1), en passant
    /// <paramref name="clearance"/> pixels au-dessus du plus haut des deux points.
    /// Null si le sommet est plus haut que <paramref name="maxHeight"/> au-dessus du départ.
    /// Suppose une physique sans traînée de l'air (AirDrag = 0).
    /// </summary>
    public static (double vx, double vy)? Plan(double x0, double y0, double x1, double y1,
        double gravity, double maxHeight, double clearance)
    {
        if (gravity <= 0) return null;
        double apexY = Math.Min(y0, y1) - clearance;
        double rise = y0 - apexY;
        if (rise > maxHeight || rise <= 0) return null;

        double vy = -Math.Sqrt(2 * gravity * rise);
        double tUp = -vy / gravity;
        double fall = y1 - apexY;
        double tDown = Math.Sqrt(2 * fall / gravity);
        double vx = (x1 - x0) / (tUp + tDown);
        return (vx, vy);
    }
}
