namespace Colvert.Core.Dialogue;

/// <summary>Choisit quoi dire, sans se répéter, et remplace {surnom}.</summary>
public sealed class DialoguePicker
{
    public static readonly TimeSpan StoryCooldown = TimeSpan.FromDays(3);
    private const int Memory = 3;

    private readonly DialogueBank _bank;
    private readonly Random _rng;
    private readonly Func<string?> _nickname;
    private readonly Dictionary<string, List<int>> _recent = new();

    public DialoguePicker(DialogueBank bank, Random rng, Func<string?> nickname)
    {
        _bank = bank;
        _rng = rng;
        _nickname = nickname;
    }

    public DialogueBank Bank => _bank;

    /// <summary>Une réplique (une ou plusieurs bulles) de la catégorie, différente des 3 dernières.</summary>
    public IReadOnlyList<string> Pick(string category)
    {
        var entries = _bank.Entries(category);
        if (entries.Count == 0) return Array.Empty<string>();

        if (!_recent.TryGetValue(category, out var recent)) _recent[category] = recent = new List<int>();
        int avoid = Math.Min(Memory, entries.Count - 1);
        var candidates = Enumerable.Range(0, entries.Count).Where(i => !recent.TakeLast(avoid).Contains(i)).ToList();
        int index = candidates[_rng.Next(candidates.Count)];
        recent.Add(index);
        if (recent.Count > 10) recent.RemoveAt(0);

        return entries[index].Select(Fill).ToList();
    }

    /// <summary>Une histoire pas racontée depuis 3 jours (et note qu'elle vient d'être racontée), ou null.</summary>
    public IReadOnlyList<string>? NextStory(IDictionary<int, DateTime> told, DateTime nowUtc)
    {
        var candidates = Enumerable.Range(0, _bank.Stories.Count)
            .Where(i => !told.TryGetValue(i, out var when) || nowUtc - when >= StoryCooldown || when > nowUtc)
            .ToList();
        if (candidates.Count == 0) return null;
        int index = candidates[_rng.Next(candidates.Count)];
        told[index] = nowUtc;
        return _bank.Stories[index].Lines.Select(Fill).ToList();
    }

    public string Fill(string line)
    {
        var name = _nickname();
        return line.Replace("{surnom}", string.IsNullOrWhiteSpace(name) ? "toi" : name.Trim());
    }
}
