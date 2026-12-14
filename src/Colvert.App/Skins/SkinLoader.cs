using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using Colvert.Core.Behavior;

namespace Colvert.App.Skins;

/// <param name="Body">Calque corps (même taille que l'image entière), ou null si la pose n'est pas découpée.</param>
/// <param name="Head">Calque tête, animé séparément autour du cou (PivotX, NeckY en fractions de l'image).</param>
/// <summary>Une patte découpée (image de la taille de la pose) et son point d'attache, en fractions.</summary>
public sealed record SkinFoot(BitmapSource Image, double PivotX, double PivotY);

public sealed record SkinPose(IReadOnlyList<BitmapSource> Frames, double FootY, double Scale,
    BitmapSource? Body = null, BitmapSource? Head = null, double NeckY = 0.57, double PivotX = 0.5,
    BitmapSource? Blink = null, IReadOnlyList<SkinFoot>? Feet = null)
{
    public bool HasLayers => Body is not null && Head is not null;
}

/// <summary>Un look de Colvert : une image (ou plusieurs) par pose, décrites par skin.json.</summary>
public sealed class Skin
{
    private readonly IReadOnlyDictionary<Pose, SkinPose> _poses;

    public Skin(string name, bool profileFacesLeft, int referenceHeight, IReadOnlyDictionary<Pose, SkinPose> poses)
    {
        Name = name;
        ProfileFacesLeft = profileFacesLeft;
        ReferenceHeight = referenceHeight;
        _poses = poses;
    }

    public string Name { get; }
    public bool ProfileFacesLeft { get; }
    /// <summary>Hauteur en pixels de l'image de référence (vue de face).</summary>
    public int ReferenceHeight { get; }
    public IEnumerable<Pose> Poses => _poses.Keys;

    public SkinPose Get(Pose p) => _poses.TryGetValue(p, out var sp) ? sp : _poses[Pose.Front];
}

public static class SkinLoader
{
    static SkinLoader()
    {
        // Enregistre le schéma « pack:// » même sans Application (tests).
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack;
    }

    private static Uri Pack(string path) => new($"pack://application:,,,/Colvert;component/{path}", UriKind.Absolute);

    public static Skin LoadEmbedded(string name = "defaut")
    {
        var info = Application.GetResourceStream(Pack($"skins/{name}/skin.json"))
                   ?? throw new FileNotFoundException($"skin {name} introuvable");
        using var stream = info.Stream;
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;

        bool facesLeft = !root.TryGetProperty("profileFaces", out var pf) || pf.GetString() != "right";
        int reference = root.TryGetProperty("referenceHeight", out var rh) ? rh.GetInt32() : 178;

        var poses = new Dictionary<Pose, SkinPose>();
        foreach (var prop in root.GetProperty("poses").EnumerateObject())
        {
            if (!Enum.TryParse<Pose>(prop.Name, out var pose)) continue;
            var frames = prop.Value.GetProperty("frames").EnumerateArray()
                .Select(f => LoadBitmap($"skins/{name}/{f.GetString()}"))
                .ToList();
            double footY = prop.Value.TryGetProperty("footY", out var fy) ? fy.GetDouble() : 1.0;
            double scale = prop.Value.TryGetProperty("scale", out var sc) ? sc.GetDouble() : 1.0;
            BitmapSource? body = prop.Value.TryGetProperty("body", out var bd) ? LoadBitmap($"skins/{name}/{bd.GetString()}") : null;
            BitmapSource? head = prop.Value.TryGetProperty("head", out var hd) ? LoadBitmap($"skins/{name}/{hd.GetString()}") : null;
            double neckY = prop.Value.TryGetProperty("neckY", out var ny) ? ny.GetDouble() : 0.57;
            double pivotX = prop.Value.TryGetProperty("pivotX", out var px) ? px.GetDouble() : 0.5;
            BitmapSource? blink = prop.Value.TryGetProperty("blink", out var bl) ? LoadBitmap($"skins/{name}/{bl.GetString()}") : null;
            var feet = new List<SkinFoot>();
            if (prop.Value.TryGetProperty("feet", out var fts))
                foreach (var f in fts.EnumerateArray())
                    feet.Add(new SkinFoot(LoadBitmap($"skins/{name}/{f.GetProperty("file").GetString()}"),
                        f.GetProperty("pivotX").GetDouble(), f.GetProperty("pivotY").GetDouble()));
            poses[pose] = new SkinPose(frames, footY, scale, body, head, neckY, pivotX, blink, feet);
        }
        if (!poses.ContainsKey(Pose.Front)) throw new InvalidDataException("le skin doit contenir la pose Front");
        return new Skin(name, facesLeft, reference, poses);
    }

    private static BitmapSource LoadBitmap(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.UriSource = Pack(path);
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
