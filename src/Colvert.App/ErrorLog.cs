using System.IO;

namespace Colvert.App;

/// <summary>Note les erreurs dans %APPDATA%\Colvert\erreurs.log pour pouvoir les corriger, sans jamais planter.</summary>
public static class ErrorLog
{
    public static string Path => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Colvert", "erreurs.log");

    public static void Write(Exception e)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            var info = new FileInfo(Path);
            if (info.Exists && info.Length > 512 * 1024) info.Delete();
            File.AppendAllText(Path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // Rien à faire : on ne doit jamais planter en notant une erreur.
        }
    }
}
