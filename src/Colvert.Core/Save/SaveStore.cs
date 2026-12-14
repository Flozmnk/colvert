using System.Text.Json;

namespace Colvert.Core.Save;

/// <summary>
/// Sauvegarde dans save.json, sans jamais laisser un fichier à moitié écrit :
/// on écrit save.json.tmp, puis on remplace save.json en gardant l'ancien dans save.json.bak.
/// </summary>
public sealed class SaveStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public SaveStore(string directory)
    {
        Directory = directory;
    }

    public string Directory { get; }
    public string SavePath => Path.Combine(Directory, "save.json");
    public string BackupPath => Path.Combine(Directory, "save.json.bak");
    private string TempPath => Path.Combine(Directory, "save.json.tmp");

    /// <summary>Si le fichier était illisible et qu'on est reparti de la copie ou de zéro.</summary>
    public bool RecoveredFromCorruption { get; private set; }

    public SaveData LoadOrCreate(DateTime nowUtc)
    {
        RecoveredFromCorruption = false;
        if (TryRead(SavePath, out var main)) return main!;
        bool mainExisted = File.Exists(SavePath);
        if (TryRead(BackupPath, out var bak))
        {
            RecoveredFromCorruption = mainExisted;
            return bak!;
        }
        RecoveredFromCorruption = mainExisted || File.Exists(BackupPath);
        return SaveData.New(nowUtc);
    }

    public void Save(SaveData data)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(data, Json);
        using (var fs = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            fs.Write(bytes, 0, bytes.Length);
            fs.Flush(flushToDisk: true);
        }

        if (File.Exists(SavePath))
        {
            // Une sauvegarde illisible ne doit pas écraser une bonne copie de secours.
            if (TryRead(SavePath, out _))
                File.Replace(TempPath, SavePath, BackupPath, ignoreMetadataErrors: true);
            else
                File.Move(TempPath, SavePath, overwrite: true);
        }
        else
        {
            File.Move(TempPath, SavePath);
        }
    }

    private static bool TryRead(string path, out SaveData? data)
    {
        data = null;
        try
        {
            if (!File.Exists(path)) return false;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length == 0) return false;
            data = JsonSerializer.Deserialize<SaveData>(bytes, Json);
            if (data is null || data.Needs is null) return false;
            // Migration : les champs absents d'une ancienne version gardent leur valeur par défaut.
            data = data with
            {
                Version = SaveData.CurrentVersion,
                StoriesTold = data.StoriesTold ?? new(),
                Collection = data.Collection ?? new(),
                CelebratedOccasions = data.CelebratedOccasions ?? new(),
                SizeFactor = data.SizeFactor is >= 0.5 and <= 2 ? data.SizeFactor : 1.0,
                Volume = data.Volume is >= 0 and <= 1 ? data.Volume : 0.7,
            };
            return true;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            data = null;
            return false;
        }
    }
}
