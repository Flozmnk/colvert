namespace Colvert.Core.Life;

/// <summary>Ce que Flo fait sur son ordi, vu par Colvert.</summary>
public static class Habits
{
    private static readonly HashSet<string> MusicApps = new(StringComparer.OrdinalIgnoreCase)
    {
        "spotify", "deezer", "vlc", "musicbee", "foobar2000", "itunes", "applemusic", "tidal", "winamp", "aimp",
        "music.ui", "qobuz", "amazon music", "youtubemusic", "soundcloud",
    };

    private static readonly string[] MusicTitles = { "youtube", "spotify", "deezer", "soundcloud", "twitch" };

    /// <summary>De la musique (ou une vidéo) au premier plan ?</summary>
    public static bool IsMusic(string? processName, string? windowTitle)
    {
        if (processName is not null && MusicApps.Contains(processName)) return true;
        if (string.IsNullOrEmpty(windowTitle)) return false;
        var t = windowTitle.ToLowerInvariant();
        return MusicTitles.Any(m => t.Contains(m));
    }

    /// <summary>
    /// Mode taquin : il peut pousser un peu la fenêtre de Flo, seulement s'il est collé à la vitre (palier 3),
    /// si Flo l'a activé, s'il a 7 cœurs, si Flo ne tape pas (2 s de calme), si la fenêtre n'est pas
    /// maximisée, au plus 40 px au total par fenêtre et une fois toutes les 10 minutes.
    /// </summary>
    public static bool CanTease(bool enabled, int friendshipLevel, int attentionLevel, TimeSpan idle,
        DateTime lastPushUtc, DateTime nowUtc, bool maximized, double pushedSoFar) =>
        enabled && friendshipLevel >= 7 && attentionLevel >= 3 && idle >= TimeSpan.FromSeconds(2)
        && nowUtc - lastPushUtc >= TimeSpan.FromMinutes(10) && !maximized && pushedSoFar < TeaseBudget;

    public const double TeaseStep = 20;
    public const double TeaseBudget = 40;
}
