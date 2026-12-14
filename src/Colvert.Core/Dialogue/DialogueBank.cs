using System.Text.Json;

namespace Colvert.Core.Dialogue;

public sealed record Story(string Title, IReadOnlyList<string> Lines);

/// <summary>
/// Toutes les répliques de Colvert. Une catégorie contient des « entrées » ;
/// une entrée est une suite de bulles (le plus souvent une seule).
/// </summary>
public sealed class DialogueBank
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<string>>> _categories;

    public DialogueBank(IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyList<string>>> categories,
        IReadOnlyList<Story> stories, IReadOnlyList<string> letters)
    {
        _categories = categories;
        Stories = stories;
        Letters = letters;
    }

    public IReadOnlyList<Story> Stories { get; }
    public IReadOnlyList<string> Letters { get; }
    public IEnumerable<string> Categories => _categories.Keys;

    public IReadOnlyList<IReadOnlyList<string>> Entries(string category) =>
        _categories.TryGetValue(category, out var e) ? e : Array.Empty<IReadOnlyList<string>>();

    public static DialogueBank LoadDefault()
    {
        using var stream = typeof(DialogueBank).Assembly.GetManifestResourceStream("Colvert.Core.Dialogue.dialogues.json")
                           ?? throw new InvalidOperationException("dialogues.json introuvable");
        return Parse(stream);
    }

    public static DialogueBank Parse(Stream json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var categories = new Dictionary<string, IReadOnlyList<IReadOnlyList<string>>>();
        foreach (var cat in root.GetProperty("categories").EnumerateObject())
        {
            categories[cat.Name] = cat.Value.EnumerateArray()
                .Select(entry => (IReadOnlyList<string>)entry.EnumerateArray().Select(b => b.GetString() ?? "").ToList())
                .ToList();
        }

        var stories = root.GetProperty("stories").EnumerateArray()
            .Select(s => new Story(
                s.GetProperty("title").GetString() ?? "",
                s.GetProperty("lines").EnumerateArray().Select(l => l.GetString() ?? "").ToList()))
            .ToList();

        var letters = root.TryGetProperty("letters", out var ls)
            ? ls.EnumerateArray().Select(l => l.GetString() ?? "").ToList()
            : new List<string>();

        return new DialogueBank(categories, stories, letters);
    }
}
