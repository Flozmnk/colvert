using Colvert.Core.Play;
using Colvert.Core.World;

namespace Colvert.App.Win32;

/// <summary>
/// Range la fenêtre de Colvert dans la pile des fenêtres de Windows : devant tout, juste au-dessus de la fenêtre
/// sur laquelle il est posé, ou sur le bureau derrière toutes les fenêtres. Ne touche jamais aux fenêtres des autres.
/// </summary>
internal static class ZOrder
{
    private const uint Flags = Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER;

    /// <param name="windows">Fenêtres visibles, de la plus haute à la plus basse (sans les nôtres).</param>
    public static void Apply(IntPtr pet, IReadOnlyCollection<IntPtr> companions, ZLayer layer, long? standingOn,
        IReadOnlyList<WindowInfo> windows)
    {
        if (pet == IntPtr.Zero) return;
        if (layer == ZLayer.Front)
        {
            Native.SetWindowPos(pet, Native.HWND_TOPMOST, 0, 0, 0, 0, Flags);
            foreach (var c in companions) Native.SetWindowPos(c, Native.HWND_TOPMOST, 0, 0, 0, 0, Flags);
            return;
        }

        if (IsTopmost(pet)) Native.SetWindowPos(pet, Native.HWND_NOTOPMOST, 0, 0, 0, 0, Flags);

        var own = new HashSet<IntPtr>(companions) { pet };
        if (layer == ZLayer.AboveWindow && standingOn is { } id && windows.Any(w => w.Id == id))
        {
            PlaceJustAbove(pet, new IntPtr(id), own);
        }
        else
        {
            // Sur le bureau : juste sous la fenêtre la plus basse.
            var lowest = windows.LastOrDefault(w => !IsTopmost(new IntPtr(w.Id)));
            if (lowest is not null) Native.SetWindowPos(pet, new IntPtr(lowest.Id), 0, 0, 0, 0, Flags);
        }

        // La bulle suit Colvert : juste au-dessus de lui.
        foreach (var c in companions)
        {
            if (IsTopmost(c)) Native.SetWindowPos(c, Native.HWND_NOTOPMOST, 0, 0, 0, 0, Flags);
            PlaceJustAbove(c, pet, own);
        }
    }

    /// <summary>Devant les fenêtres ordinaires, mais derrière celles « toujours visibles » (barre des tâches).</summary>
    public static void TopOfNormal(IntPtr pet, IReadOnlyCollection<IntPtr> companions)
    {
        if (pet == IntPtr.Zero) return;
        Native.SetWindowPos(pet, Native.HWND_NOTOPMOST, 0, 0, 0, 0, Flags);
        foreach (var c in companions) Native.SetWindowPos(c, Native.HWND_TOPMOST, 0, 0, 0, 0, Flags);
    }

    private static void PlaceJustAbove(IntPtr hwnd, IntPtr target, HashSet<IntPtr> own)
    {
        var prev = Native.GetWindow(target, Native.GW_HWNDPREV);
        if (prev == hwnd) return;
        while (prev != IntPtr.Zero && own.Contains(prev) && prev != hwnd) prev = Native.GetWindow(prev, Native.GW_HWNDPREV);
        if (prev == hwnd) return;
        if (prev == IntPtr.Zero || IsTopmost(prev))
            Native.SetWindowPos(hwnd, Native.HWND_NOTOPMOST, 0, 0, 0, 0, Flags);   // en haut des fenêtres normales
        else
            Native.SetWindowPos(hwnd, prev, 0, 0, 0, 0, Flags);                     // juste sous « prev », donc juste au-dessus de la cible
    }

    private static bool IsTopmost(IntPtr h) =>
        (Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64() & Native.WS_EX_TOPMOST) != 0;
}
