using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FlashCote.Coeur.Modele;
using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Catalogue;

/// <summary>Produit scellé du catalogue Cardmarket.</summary>
/// <param name="Categorie">Catégorie Cardmarket, par exemple « Pokémon Elite Trainer Boxes ».</param>
public sealed record ProduitScelle(int Id, string Nom, string Categorie);

/// <summary>
/// Produits neufs scellés (boosters, displays, ETB, coffrets…) de Pokémon et One Piece, d'après les
/// fichiers publics de Cardmarket : la liste des produits « non singles » et le guide de prix, le même
/// que pour les cartes. Fichiers mis en cache une fois par jour.
/// </summary>
public sealed class CatalogueScelle(CacheFichiers cache, ILogger<CatalogueScelle> journal)
{
    /// <summary>Préfixe des identifiants de produits scellés, pour les distinguer de ceux des cartes.</summary>
    public const string Prefixe = "scelle:";

    private const string RacineCardmarket = "https://downloads.s3.cardmarket.com/productCatalog/";
    private const int ResultatsMax = 40;

    private readonly SemaphoreSlim _verrou = new(1, 1);
    private readonly Dictionary<Jeu, Catalogue> _catalogues = [];

    /// <summary>Jeux couverts : identifiant du jeu chez Cardmarket et nom du fichier de cotes en cache.</summary>
    private static readonly Dictionary<Jeu, (int Id, string FichierCotes)> Jeux = new()
    {
        [Jeu.Pokemon] = (6, "cardmarket-pokemon-cotes.json"),
        // Même fichier de cotes que les cartes One Piece : il n'est téléchargé qu'une fois.
        [Jeu.OnePiece] = (18, "cardmarket-onepiece-cotes.json"),
    };

    public static bool Couvre(Jeu jeu) => Jeux.ContainsKey(jeu);

    public static string AideRecherche =>
        "Nom du produit en anglais, comme sur Cardmarket (exemple : « 151 Elite Trainer Box », « Paramount War Booster Box »). Les versions non anglaises portent « Non-English » ou un nom japonais.";

    public async Task<IReadOnlyList<ResultatRecherche>> RechercherAsync(Jeu jeu, string texte, CancellationToken annulation)
    {
        if (!Couvre(jeu) || string.IsNullOrWhiteSpace(texte))
        {
            return [];
        }

        var catalogue = await ChargerAsync(jeu, annulation);
        return AnalyseScelle.Rechercher(catalogue.Produits, catalogue.Cotes, texte)
            .Take(ResultatsMax)
            .Select(p => new ResultatRecherche(jeu, Prefixe + p.Id.ToString(CultureInfo.InvariantCulture), p.Nom, "", null))
            .ToList();
    }

    public async Task<FicheCarte?> ObtenirFicheAsync(Jeu jeu, string identifiant, CancellationToken annulation)
    {
        if (!Couvre(jeu) || !identifiant.StartsWith(Prefixe, StringComparison.Ordinal)
            || !int.TryParse(identifiant[Prefixe.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            return null;
        }

        var catalogue = await ChargerAsync(jeu, annulation);
        if (catalogue.Produits.FirstOrDefault(p => p.Id == id) is not { } produit)
        {
            return null;
        }

        var cotes = new List<Cote>();
        if (catalogue.Cotes.TryGetValue(id, out var cote))
        {
            cotes.Add(new Cote
            {
                Source = SourceCote.Cardmarket,
                Libelle = "Produit scellé",
                Devise = "EUR",
                PrixMarche = cote.Tendance,
                PrixBas = cote.Bas,
                MiseAJourUtc = catalogue.MiseAJourUtc,
                Retenue = true,
            });
        }

        return new FicheCarte(jeu, identifiant, produit.Nom, "", AnalyseScelle.TypeProduit(produit.Categorie), null, cotes);
    }

    private async Task<Catalogue> ChargerAsync(Jeu jeu, CancellationToken annulation)
    {
        await _verrou.WaitAsync(annulation);
        try
        {
            if (_catalogues.TryGetValue(jeu, out var deja))
            {
                return deja;
            }

            var (idJeu, fichierCotes) = Jeux[jeu];
            var produits = await cache.ObtenirAsync($"{RacineCardmarket}productList/products_nonsingles_{idJeu}.json", $"cardmarket-scelles-{idJeu}.json", annulation);
            var cotes = await cache.ObtenirAsync($"{RacineCardmarket}priceGuide/price_guide_{idJeu}.json", fichierCotes, annulation);
            var liste = AnalyseScelle.LireProduits(await File.ReadAllTextAsync(produits, annulation));
            var ids = liste.Select(p => p.Id).ToHashSet();
            var (prix, miseAJour) = AnalyseScelle.LireCotes(await File.ReadAllTextAsync(cotes, annulation), ids);
            var catalogue = new Catalogue(liste, prix, miseAJour);
            _catalogues[jeu] = catalogue;
            journal.LogInformation("Produits scellés {Jeu} chargés : {Nombre} produits, {Cotes} cotes", jeu, liste.Count, prix.Count);
            return catalogue;
        }
        finally
        {
            _verrou.Release();
        }
    }

    private sealed record Catalogue(List<ProduitScelle> Produits, Dictionary<int, CoteCardmarket> Cotes, DateTime? MiseAJourUtc);
}

/// <summary>Lecture et recherche des produits scellés, séparées des téléchargements pour être testées.</summary>
public static partial class AnalyseScelle
{
    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex ModeleMot();

    public static List<ProduitScelle> LireProduits(string json)
    {
        using var document = JsonDocument.Parse(json);
        var produits = new List<ProduitScelle>();
        if (!document.RootElement.TryGetProperty("products", out var liste) || liste.ValueKind != JsonValueKind.Array)
        {
            return produits;
        }

        foreach (var produit in liste.EnumerateArray())
        {
            if (produit.Nombre("idProduct") is { } id && produit.Texte("name") is { Length: > 0 } nom)
            {
                produits.Add(new ProduitScelle((int)id, nom.Trim(), produit.Texte("categoryName") ?? ""));
            }
        }

        return produits;
    }

    /// <summary>Cotes des seuls produits demandés : le guide de prix contient aussi toutes les cartes.</summary>
    public static (Dictionary<int, CoteCardmarket> Cotes, DateTime? MiseAJourUtc) LireCotes(string json, IReadOnlySet<int> ids)
    {
        using var document = JsonDocument.Parse(json);
        var cotes = new Dictionary<int, CoteCardmarket>();
        if (document.RootElement.TryGetProperty("priceGuides", out var liste) && liste.ValueKind == JsonValueKind.Array)
        {
            foreach (var cote in liste.EnumerateArray())
            {
                if (cote.Nombre("idProduct") is { } id && ids.Contains((int)id))
                {
                    cotes[(int)id] = new CoteCardmarket(cote.Prix("trend") ?? cote.Prix("avg"), cote.Prix("low"));
                }
            }
        }

        return (cotes, document.RootElement.DateUtc("createdAt"));
    }

    /// <summary>Mots qui ne désignent pas un produit en particulier : ils ne comptent pas dans la recherche.</summary>
    private static readonly HashSet<string> MotsGeneriques = ["pokemon", "one", "piece", "tcg", "jcc", "card", "game", "the", "de", "la", "le", "of", "and", "et"];

    /// <summary>
    /// Produits dont le nom contient tous les mots cherchés, sans tenir compte des accents ni de la
    /// casse ; les noms les plus proches de la recherche d'abord, puis les plus chers. Si aucun ne
    /// les contient tous (lecture par l'IA, nom écrit autrement), ceux qui en contiennent le plus,
    /// à partir des deux tiers. « ETB » vaut « Elite Trainer Box », « Display » vaut « Booster Box ».
    /// </summary>
    public static IEnumerable<ProduitScelle> Rechercher(IEnumerable<ProduitScelle> produits, IReadOnlyDictionary<int, CoteCardmarket> cotes, string texte)
    {
        var cherches = Developper(Mots(texte)).Where(m => !MotsGeneriques.Contains(m)).Distinct().ToList();
        if (cherches.Count == 0)
        {
            return [];
        }

        var candidats = produits.Select(p => (Produit: p, Mots: Mots(p.Nom))).ToList();
        decimal Prix(ProduitScelle p) => cotes.TryGetValue(p.Id, out var cote) ? cote.Tendance ?? 0m : 0m;

        var exacts = candidats.Where(p => cherches.All(p.Mots.Contains)).ToList();
        if (exacts.Count > 0)
        {
            return exacts
                .OrderBy(p => p.Mots.Count(m => !MotsGeneriques.Contains(m)) - cherches.Count)
                .ThenByDescending(p => Prix(p.Produit))
                .Select(p => p.Produit);
        }

        var seuil = Math.Max(2, (int)Math.Ceiling(cherches.Count * 2 / 3.0));
        return candidats
            .Select(p => (p.Produit, p.Mots, Communs: cherches.Count(p.Mots.Contains)))
            .Where(p => p.Communs >= seuil)
            .OrderByDescending(p => p.Communs)
            .ThenBy(p => p.Mots.Count(m => !MotsGeneriques.Contains(m)) - p.Communs)
            .ThenByDescending(p => Prix(p.Produit))
            .Select(p => p.Produit);
    }

    private static IEnumerable<string> Developper(IEnumerable<string> mots)
    {
        foreach (var mot in mots)
        {
            switch (mot)
            {
                case "etb":
                    yield return "elite";
                    yield return "trainer";
                    yield return "box";
                    break;
                case "display":
                    yield return "booster";
                    yield return "box";
                    break;
                default:
                    yield return mot;
                    break;
            }
        }
    }

    /// <summary>Type de produit en français, d'après la catégorie Cardmarket.</summary>
    public static string TypeProduit(string categorie)
    {
        var c = categorie.ToLowerInvariant();
        return c switch
        {
            _ when c.Contains("elite trainer") => "Elite Trainer Box",
            _ when c.Contains("booster box") || c.Contains("display") => "Display",
            _ when c.Contains("booster") => "Booster",
            _ when c.Contains("tin") => "Pokébox (tin)",
            _ when c.Contains("blister") => "Blister",
            _ when c.Contains("deck") => "Deck",
            _ when c.Contains("box set") || c.Contains("set") => "Coffret",
            _ when c.Contains("coin") => "Pièce",
            _ when c.Contains("lot") => "Lot",
            _ when c.Contains("promo") => "Produit promotionnel",
            _ => "Produit scellé",
        };
    }

    private static List<string> Mots(string texte)
    {
        var decompose = texte.Normalize(NormalizationForm.FormD);
        var sansAccents = new string(decompose.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        return ModeleMot().Matches(sansAccents.ToLowerInvariant()).Select(m => m.Value).ToList();
    }
}
