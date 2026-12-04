using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Ebay;

/// <summary>Annonce en cours sur eBay, réduite à ce qui sert à établir une cote.</summary>
public sealed record AnnonceEbay(string Titre, decimal Prix, string Devise);

/// <summary>Résultat d'un relevé : la cote obtenue, ou rien si aucune annonce n'est exploitable.</summary>
public sealed record ReleveEbay(Cote? Cote, int AnnoncesTrouvees, int AnnoncesRetenues, string Recherche, bool BacASable);

/// <summary>
/// Établit une cote à partir des annonces en cours sur eBay (API Browse). Ce sont des prix
/// demandés, pas des prix de vente : la cote vise le bas du marché, là où les cartes partent.
/// Seules les clés de l'application sont nécessaires, pas la connexion au compte vendeur.
/// </summary>
public sealed class ServiceCotesEbay(HttpClient http, Reglages reglages, ServiceCompteEbay compte, ILogger<ServiceCotesEbay> journal)
{
    private const int AnnoncesMax = 50;

    public async Task<ReleveEbay> ReleverAsync(Article article, CancellationToken annulation)
    {
        var recherche = AnalyseEbay.ConstruireRecherche(article);
        if (recherche.Length == 0)
        {
            throw new EbayException("Renseignez d'abord le nom de la carte.");
        }

        var jeton = await compte.ObtenirJetonApplicationAsync(annulation);
        var adresse = $"https://{compte.HoteApi}/buy/browse/v1/item_summary/search"
            + $"?q={Uri.EscapeDataString(recherche)}&limit={AnnoncesMax}"
            + "&filter=" + Uri.EscapeDataString("buyingOptions:{FIXED_PRICE}");
        using var requete = new HttpRequestMessage(HttpMethod.Get, adresse);
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        requete.Headers.Add("X-EBAY-C-MARKETPLACE-ID", reglages.Ebay.PlaceDeMarche);

        using var reponse = await http.SendAsync(requete, annulation);
        var contenu = await reponse.Content.ReadAsStringAsync(annulation);
        if (!reponse.IsSuccessStatusCode)
        {
            journal.LogWarning("eBay a refusé la recherche d'annonces : HTTP {Statut}", (int)reponse.StatusCode);
            throw new EbayException((int)reponse.StatusCode is 401 or 403
                ? "eBay a refusé la recherche : vérifiez les clés et les droits de l'application dans les Réglages."
                : $"eBay n'a pas pu répondre à la recherche (erreur {(int)reponse.StatusCode}).");
        }

        List<AnnonceEbay> trouvees;
        try
        {
            trouvees = AnalyseEbay.LireAnnonces(contenu);
        }
        catch (JsonException erreur)
        {
            throw new EbayException("La réponse d'eBay est illisible.", erreur);
        }

        var retenues = trouvees.Where(a => a.Devise == "EUR" && AnalyseEbay.EstPertinente(a.Titre, article)).ToList();
        var resume = AnalyseEbay.Resumer(retenues.Select(a => a.Prix));
        journal.LogInformation(
            "Relevé eBay ({Jeu}) : {Trouvees} annonce(s), {Retenues} retenue(s), {Gardees} après tri des prix",
            article.Jeu, trouvees.Count, retenues.Count, resume?.Nombre ?? 0);
        if (resume is null)
        {
            return new ReleveEbay(null, trouvees.Count, 0, recherche, compte.EstBacASable);
        }

        var gradation = article.LibelleGradation();
        var cible = gradation.Length == 0 ? "" : $" {gradation}";
        var cote = new Cote
        {
            Source = SourceCote.Ebay,
            Libelle = resume.Nombre == 1 ? $"1 annonce{cible} en cours (prix demandé)" : $"{resume.Nombre} annonces{cible} en cours (prix demandés)",
            Devise = "EUR",
            PrixMarche = resume.Reference,
            PrixBas = resume.Bas,
            MiseAJourUtc = DateTime.UtcNow,
            Retenue = true,
        };
        return new ReleveEbay(cote, trouvees.Count, resume.Nombre, recherche, compte.EstBacASable);
    }
}

/// <summary>Prix de référence tiré d'une série de prix demandés.</summary>
public sealed record ResumePrix(decimal Bas, decimal Reference, int Nombre);

/// <summary>Recherche, tri et résumé des annonces eBay, séparés des appels réseau pour être testés.</summary>
public static partial class AnalyseEbay
{
    /// <summary>Titres qui signalent autre chose qu'une carte à l'unité, ou une copie.</summary>
    private static readonly string[] MotsExclus =
    [
        "lot", "lots", "bundle", "x2", "x3", "x4", "x5", "x10",
        "proxy", "custom", "orica", "fake", "replica", "booster", "display", "coffret", "classeur",
        "copie", "replique", "rouleau",
    ];

    /// <summary>Titres d'articles gradés, écartés quand l'article à coter ne l'est pas.</summary>
    private static readonly string[] MotsGradation = ["psa", "bgs", "beckett", "cgc", "pca", "sgc", "aura", "pcgs", "ngc", "gradee", "graded", "slab"];

    /// <summary>Mots trop communs dans le nom d'une pièce pour la distinguer d'une autre.</summary>
    private static readonly string[] MotsGeneriquesPiece =
    [
        "euro", "euros", "franc", "francs", "cent", "cents", "centime", "centimes", "piece", "pieces",
        "dollar", "dollars", "commemorative", "argent", "silver", "gold", "les", "des", "and", "the",
    ];

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex ModeleMot();

    /// <summary>« 1st Edition », « 1st Ed », « 1ère édition », « Edition 1 », « Première édition ».</summary>
    [GeneratedRegex(@"\b(1st|1ere|1re|premiere)\s*ed(ition)?\b|\bedition\s*1\b")]
    private static partial Regex PremiereEdition();

    /// <summary>Mots-clés de recherche : nom, numéro, version notable, et collection quand il n'y a pas de numéro d'extension.</summary>
    public static string ConstruireRecherche(Article article)
    {
        if (string.IsNullOrWhiteSpace(article.Nom))
        {
            return "";
        }

        // Produit scellé : son nom, précédé du jeu s'il n'y figure pas, sans les mentions de Cardmarket
        // entre parenthèses (« (Non-English) »).
        if (article.Nature == NatureArticle.ProduitScelle)
        {
            var nom = Regex.Replace(article.Nom, @"\s*\([^)]*\)", "").Trim();
            return nom.Contains(article.Jeu.Nom(), StringComparison.OrdinalIgnoreCase) ? nom : $"{article.Jeu.Nom()} {nom}";
        }

        // « Edward.Newgate » (nom officiel) s'écrit le plus souvent « Edward Newgate » dans les annonces.
        var parties = new List<string> { article.Nom.Trim().Replace('.', ' '), article.Numero.Trim() };
        if (!string.IsNullOrWhiteSpace(article.Version) && article.Version != "Normale")
        {
            parties.Add(Annonces.GenerateurAnnonce.VersionCourte(article.Version.Split('·')[0]));
        }

        // Pokémon et One Piece : le numéro désigne déjà l'extension. Topps : la collection est indispensable.
        if (article.Jeu == Jeu.Topps)
        {
            parties.Add(article.Extension.Trim());
        }

        // Tirage limité : la taille du tirage (« /100 »), pas le rang de l'exemplaire, qui est propre à chacun.
        var tirage = Tirage.TailleTirage(article.Numerotation);
        if (tirage.Length > 0)
        {
            parties.Add("/" + tirage);
        }

        // Carte gradée : la société et la note font l'essentiel du prix.
        parties.Add(article.LibelleGradation());

        return string.Join(' ', parties.Where(p => p.Length > 0));
    }

    public static List<AnnonceEbay> LireAnnonces(string json)
    {
        var annonces = new List<AnnonceEbay>();
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("itemSummaries", out var liste) || liste.ValueKind != JsonValueKind.Array)
        {
            return annonces;
        }

        foreach (var annonce in liste.EnumerateArray())
        {
            // eBay donne le montant sous forme de texte : "12.50".
            if (annonce.Objet("price") is { } prix
                && decimal.TryParse(prix.Texte("value"), NumberStyles.Number, CultureInfo.InvariantCulture, out var montant)
                && montant > 0)
            {
                annonces.Add(new AnnonceEbay(annonce.Texte("title") ?? "", montant, prix.Texte("currency") ?? ""));
            }
        }

        return annonces;
    }

    /// <summary>
    /// Vrai si le titre peut désigner cette carte à l'unité : pas de lot, le numéro de la carte s'il
    /// est connu, et au moins un mot de son nom. Carte non gradée : aucune annonce gradée. Carte
    /// gradée : seulement les annonces de la même société avec la même note.
    /// </summary>
    public static bool EstPertinente(string titre, Article article)
    {
        var mots = Mots(titre);
        if (article.Nature == NatureArticle.ProduitScelle)
        {
            return EstProduitPertinent(mots, article);
        }
        if (mots.Any(MotsExclus.Contains))
        {
            return false;
        }

        if (article.EstGradee() ? !PorteLaGradation(titre, article) : mots.Any(MotsGradation.Contains))
        {
            return false;
        }

        // Première édition ou non : les deux se vendent à des prix sans rapport.
        if (PremiereEdition().IsMatch(SansAccents(titre).ToLowerInvariant()) != article.PremiereEdition)
        {
            return false;
        }

        // Tirage limité : l'annonce doit citer la même taille de tirage (« /100 », « 040/100 », « #/100 »).
        var tirage = Tirage.TailleTirage(article.Numerotation);
        if (tirage.Length > 0 && !Regex.IsMatch(titre, $@"/\s*0*{tirage}(?!\d)"))
        {
            return false;
        }

        if (article.Jeu.EstPiece() ? !EstLaMemePiece(titre, mots, article) : !Mots(article.Nom).Where(m => m.Length >= 3).Any(mots.Contains))
        {
            return false;
        }

        // « 025/165 » se trouve aussi écrit « 025 » ; « OP18-031 » et « 125 » se cherchent tels quels.
        var numero = article.Numero.Split('/')[0].Trim();
        if (numero.Length == 0)
        {
            return true;
        }

        var cherches = Mots(numero);
        return cherches.All(mots.Contains) || mots.Contains(string.Concat(cherches));
    }

    /// <summary>
    /// Résume des prix demandés : les valeurs aberrantes sont écartées (moins du quart ou plus de
    /// quatre fois la médiane), puis la référence est la médiane de la moitié la moins chère,
    /// dix annonces au plus. Null s'il ne reste aucun prix.
    /// </summary>
    public static ResumePrix? Resumer(IEnumerable<decimal> prix)
    {
        var tries = prix.Where(p => p > 0).Order().ToList();
        if (tries.Count == 0)
        {
            return null;
        }

        var mediane = Mediane(tries);
        var gardes = tries.Where(p => p >= mediane / 4m && p <= mediane * 4m).ToList();
        var moinsChers = gardes.Take(Math.Min(10, (gardes.Count + 1) / 2)).ToList();
        return new ResumePrix(gardes[0], Math.Round(Mediane(moinsChers), 2, MidpointRounding.AwayFromZero), gardes.Count);
    }

    /// <summary>
    /// Pièce : la même valeur faciale (« 2 », « 10 »), deux mots distinctifs du nom au moins (tous
    /// s'il y en a moins), et la même qualité de frappe : une belle épreuve vaut bien plus qu'une
    /// pièce de circulation, et inversement elle ne la cote pas.
    /// </summary>
    private static bool EstLaMemePiece(string titre, HashSet<string> mots, Article article)
    {
        var nom = Mots(article.Nom);
        if (!nom.Where(m => m.All(char.IsAsciiDigit)).All(mots.Contains))
        {
            return false;
        }

        var distinctifs = nom.Where(m => m.Length >= 3 && !m.All(char.IsAsciiDigit) && !MotsGeneriquesPiece.Contains(m)).ToList();
        if (distinctifs.Count(mots.Contains) < Math.Min(2, distinctifs.Count))
        {
            return false;
        }

        var texte = SansAccents(titre).ToLowerInvariant();
        var belleEpreuve = mots.Contains("be") || mots.Contains("proof") || texte.Contains("belle epreuve");
        return belleEpreuve == (article.Version.Trim().ToUpperInvariant() == "BE");
    }

    /// <summary>Annonces qui signalent un produit ouvert, vide ou partiel.</summary>
    private static readonly string[] MotsProduitIncomplet = ["vide", "empty", "ouvert", "opened", "open", "sans", "without", "lot", "lots", "proxy", "fake", "replica"];

    /// <summary>
    /// Produit scellé : tous les mots du nom (hors mentions entre parenthèses), et aucune trace d'un
    /// produit ouvert, vide ou vendu par lot.
    /// </summary>
    private static bool EstProduitPertinent(HashSet<string> mots, Article article)
    {
        if (mots.Any(MotsProduitIncomplet.Contains))
        {
            return false;
        }

        var nom = Regex.Replace(article.Nom, @"\s*\([^)]*\)", "");
        return Mots(nom).Where(m => m.Length >= 2 || m.All(char.IsAsciiDigit)).All(mots.Contains);
    }

    /// <summary>
    /// Vrai si le titre cite la société puis la note de la carte : « PSA 10 », « PSA10 », « BGS 9,5 ».
    /// « PSA 9 » ne vaut pas pour une PSA 10, ni « PSA 10 » pour une PSA 1.
    /// </summary>
    private static bool PorteLaGradation(string titre, Article article)
    {
        var texte = SansAccents(titre).ToLowerInvariant();
        var noms = article.SocieteGradation.Trim().ToLowerInvariant() switch
        {
            "bgs" => new[] { "bgs", "beckett" },
            "collect aura" => ["collect aura", "aura"],
            var societe => [societe],
        };
        var note = article.NoteGradation.Trim().Replace(',', '.').Replace(" ", "").ToLowerInvariant();
        if (note.Length == 0)
        {
            return noms.Any(n => Regex.IsMatch(texte, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(n)}(?![\p{{L}}])"));
        }

        // Note de pièce à préfixe : « MS 65 » se trouve aussi écrit « MS65 » ou « MS-65 ».
        var motifNote = Regex.Replace(Regex.Escape(note).Replace(@"\.", "[.,]"), @"(?<=[a-z])(?=\d)", @"[\s-]*");
        return noms.Any(n => Regex.IsMatch(texte, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(n)}\W{{0,3}}{motifNote}(?![\d.,]*\d)"));
    }

    private static decimal Mediane(List<decimal> tries) =>
        tries.Count % 2 == 1 ? tries[tries.Count / 2] : (tries[tries.Count / 2 - 1] + tries[tries.Count / 2]) / 2m;

    /// <summary>Mots d'un texte, en minuscules et sans accents, pour comparer sans tenir compte de la graphie.</summary>
    private static HashSet<string> Mots(string texte) =>
        ModeleMot().Matches(SansAccents(texte).ToLowerInvariant()).Select(m => m.Value).ToHashSet();

    private static string SansAccents(string texte) =>
        new(texte.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
}
