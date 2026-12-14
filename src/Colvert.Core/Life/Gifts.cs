namespace Colvert.Core.Life;

/// <summary>Un petit objet que Colvert trouve et offre à Flo.</summary>
public sealed record GiftItem(string Id, string Name, string Note);

public static class Gifts
{
    public static readonly TimeSpan GiftGap = TimeSpan.FromHours(20);
    public static readonly TimeSpan LetterGap = TimeSpan.FromDays(3);
    public const double GiftChancePerMinute = 1.0 / 120;
    public const double LetterChancePerMinute = 1.0 / 240;

    public static readonly IReadOnlyList<GiftItem> Catalog = new GiftItem[]
    {
        new("gland", "Un gland tout lisse", "Il l'a astiqué avec son pull."),
        new("plume", "Une plume (la sienne ?)", "Il jure qu'elle n'est pas à lui."),
        new("bouton", "Un bouton rouge", "Ne pas appuyer. Il a essayé, rien ne s'est passé."),
        new("caillou", "Un caillou qui brille", "Le plus beau du trottoir."),
        new("trefle", "Un trèfle à trois feuilles", "Presque quatre. Il a compté deux fois."),
        new("ticket", "Un ticket de bus de tonton Gaston", "Composté, avec le chapeau de pilote dessiné dessus."),
        new("miette", "Une miette de croissant", "Il en a mangé une partie. Pardon."),
        new("coquillage", "Un coquillage de la mare", "Si tu l'écoutes, on entend… un canard qui dort."),
        new("pixel", "Un pixel bleu", "Le cousin de celui qu'il a mangé."),
        new("chaussette", "Une chaussette toute seule", "Il cherche encore l'autre."),
        new("bille", "Une bille verte", "Elle roule très bien. Trop bien."),
        new("dessin", "Un dessin de toi", "Enfin, il dit que c'est toi. Il y a un bec."),
    };

    public static bool ShouldGiveGift(DateTime lastGiftUtc, DateTime nowUtc, int friendshipLevel, double roll) =>
        friendshipLevel >= 4 && nowUtc - lastGiftUtc >= GiftGap && roll < GiftChancePerMinute;

    public static bool ShouldWriteLetter(DateTime lastLetterUtc, DateTime nowUtc, int friendshipLevel, double roll) =>
        friendshipLevel >= 6 && nowUtc - lastLetterUtc >= LetterGap && roll < LetterChancePerMinute;

    /// <summary>Choisit un objet, de préférence un qu'il n'a pas encore offert.</summary>
    public static GiftItem Pick(IReadOnlyDictionary<string, int> collection, Random rng)
    {
        var fresh = Catalog.Where(g => !collection.ContainsKey(g.Id)).ToList();
        var pool = fresh.Count > 0 ? fresh : Catalog.ToList();
        return pool[rng.Next(pool.Count)];
    }
}
