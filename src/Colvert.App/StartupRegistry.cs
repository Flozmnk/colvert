using Microsoft.Win32;

namespace Colvert.App;

/// <summary>Lancement de Colvert à l'ouverture de la session Windows (clé « Run » de l'utilisateur).</summary>
public static class StartupRegistry
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Colvert";

    public static void Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (key is null) return;
            if (enabled && Environment.ProcessPath is { } exe)
                key.SetValue(Name, $"\"{exe}\"");
            else if (key.GetValue(Name) is not null)
                key.DeleteValue(Name, throwOnMissingValue: false);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            ErrorLog.Write(e);
        }
    }
}
