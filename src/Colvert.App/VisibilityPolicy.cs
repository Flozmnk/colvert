using Colvert.App.Win32;

namespace Colvert.App;

public static class VisibilityPolicy
{
    /// <summary>
    /// Colvert se cache en mode Ne pas déranger, pendant un jeu, une vidéo plein écran ou une présentation,
    /// quoi qu'il soit en train de faire (même tenu ou en chute).
    /// </summary>
    public static bool ShouldHide(bool doNotDisturb, NotificationState state, bool foregroundCoversMonitor) =>
        doNotDisturb
        || state is NotificationState.Busy or NotificationState.FullscreenD3D or NotificationState.Presentation
        || foregroundCoversMonitor;
}
