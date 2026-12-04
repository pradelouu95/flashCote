using System.Text.Json;
using System.Text.RegularExpressions;
using FlashCote.Coeur.Modele;
using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Catalogue;

/// <summary>
/// Cartes One Piece : catalogue et cotes en euros depuis les fichiers quotidiens de Cardmarket,
/// cotes en dollars et nom d'extension depuis tcgcsv (copie quotidienne des prix TCGplayer).
/// </summary>
public sealed class SourceOnePiece(HttpClient http, CacheFichiers cache, ILogger<SourceOnePiece> journal) : ISourceCatalogue
{
    private const string UrlProduitsCardmarket = "https://downloads.s3.cardmarket.com/productCatalog/productList/products_singles_18.json";
    private const string UrlCotesCardmarket = "https://downloads.s3.cardmarket.com/productCatalog/priceGuide/price_guide_18.json";
    private const string RacineTcgcsv = "https://tcgcsv.com/tcgplayer/68/";
    private const int ResultatsMax = 40;

    private readonly SemaphoreSlim _verrou = new(1, 1);
    private CatalogueCardmarket? _catalogue;
    private Dictionary<string, List<ProduitTcgplayer>>? _indexTcgplayer;

    public Jeu Jeu => Jeu.OnePiece;

    public string AideRecherche => "Numéro imprimé sur la carte (exemple : « OP01-001 ») ou nom en anglais (exemple : « Roronoa Zoro »).";

    public async Task<IReadOnlyList<ResultatRecherche>> RechercherAsync(string texte, string? langue, CancellationToken annulation)
    {
        // Le catalogue One Piece ne distingue pas les langues : la carte se retrouve par son numéro, commun à toutes.
        texte = texte.Trim();
        if (texte.Length < 2)
        {
            return [];
        }

        var catalogue = await ChargerCatalogueAsync(annulation);
        var parNumero = AnalyseOnePiece.EstNumero(texte);
        return catalogue.Produits
            .Where(p => parNumero
                ? string.Equals(p.Numero, texte, StringComparison.OrdinalIgnoreCase)
                : p.Nom.Contains(texte, StringComparison.OrdinalIgnoreCase))
            .GroupBy(p => p.Numero, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Take(ResultatsMax)
            .Select(g => new ResultatRecherche(Jeu.OnePiece, g.Key, g.First().Nom, g.Key, null))
            .ToList();
    }

    public async Task<FicheCarte?> ObtenirFicheAsync(string identifiant, CancellationToken annulation)
    {
        var catalogue = await ChargerCatalogueAsync(annulation);
        var produits = catalogue.Produits
            .Where(p => string.Equals(p.Numero, identifiant, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (produits.Count == 0)
        {
            return null;
        }

        var cotes = AnalyseOnePiece.CotesCardmarket(produits, catalogue);
        var extension = AnalyseOnePiece.Prefixe(identifiant);
        string? image = null;
        try
        {
            var complement = await LireTcgplayerAsync(identifiant, annulation);
            if (complement is not null)
            {
                extension = complement.Extension;
                image = complement.UrlImage;
                AnalyseOnePiece.ApparierCardmarket(cotes, complement.Cotes);
                cotes.AddRange(complement.Cotes);
            }
        }
        catch (Exception erreur) when (erreur is HttpRequestException or JsonException)
        {
            // TCGplayer est un complément : la fiche reste utilisable avec Cardmarket seul.
            journal.LogWarning(erreur, "Cotes TCGplayer indisponibles pour {Numero}", identifiant);
        }

        return new FicheCarte(Jeu.OnePiece, produits[0].Numero, produits[0].Nom, produits[0].Numero, extension, image, cotes);
    }

    private async Task<CatalogueCardmarket> ChargerCatalogueAsync(CancellationToken annulation)
    {
        if (_catalogue is not null)
        {
            return _catalogue;
        }

        await _verrou.WaitAsync(annulation);
        try
        {
            if (_catalogue is null)
            {
                var produits = await cache.ObtenirAsync(UrlProduitsCardmarket, "cardmarket-onepiece-produits.json", annulation);
                var cotes = await cache.ObtenirAsync(UrlCotesCardmarket, "cardmarket-onepiece-cotes.json", annulation);
                _catalogue = AnalyseOnePiece.LireCardmarket(
                    await File.ReadAllTextAsync(produits, annulation),
                    await File.ReadAllTextAsync(cotes, annulation));
                journal.LogInformation("Catalogue Cardmarket One Piece chargé : {Nombre} produits", _catalogue.Produits.Count);
            }

            return _catalogue;
        }
        finally
        {
            _verrou.Release();
        }
    }

    private async Task<ComplementTcgplayer?> LireTcgplayerAsync(string numero, CancellationToken annulation)
    {
        var index = await ChargerIndexTcgplayerAsync(annulation);
        return AnalyseOnePiece.CotesTcgplayer(index.GetValueOrDefault(numero.ToUpperInvariant()) ?? []);
    }

    /// <summary>
    /// Index de toutes les cartes One Piece de TCGplayer, par numéro. Le numéro ne dit pas dans quel
    /// groupe se trouve une carte (promotions, rééditions) : l'index couvre donc tous les groupes.
    /// Il est construit une fois par jour et gardé sur le disque ; les images, elles, ne sont
    /// téléchargées qu'à l'affichage.
    /// </summary>
    private async Task<Dictionary<string, List<ProduitTcgplayer>>> ChargerIndexTcgplayerAsync(CancellationToken annulation)
    {
        if (_indexTcgplayer is not null)
        {
            return _indexTcgplayer;
        }

        await _verrou.WaitAsync(annulation);
        try
        {
            if (_indexTcgplayer is not null)
            {
                return _indexTcgplayer;
            }

            List<ProduitTcgplayer>? produits = null;
            var fichier = new FileInfo(Path.Combine(cache.Dossier, "tcgplayer-onepiece-index.json"));
            if (fichier.Exists && DateTime.UtcNow - fichier.LastWriteTimeUtc < cache.DureeValidite)
            {
                try
                {
                    produits = JsonSerializer.Deserialize<List<ProduitTcgplayer>>(await File.ReadAllTextAsync(fichier.FullName, annulation));
                }
                catch (JsonException)
                {
                    // Fichier abîmé : il est reconstruit.
                }
            }

            if (produits is null)
            {
                (produits, var complet) = await ConstruireIndexTcgplayerAsync(annulation);

                // Un index incomplet sert pour la session mais n'est pas gardé : il cacherait des cartes une journée entière.
                if (complet)
                {
                    Directory.CreateDirectory(cache.Dossier);
                    await File.WriteAllTextAsync(fichier.FullName, JsonSerializer.Serialize(produits), annulation);
                }
            }

            _indexTcgplayer = produits
                .GroupBy(p => p.Numero, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key.ToUpperInvariant(), g => g.ToList());
            journal.LogInformation("Index TCGplayer One Piece chargé : {Cartes} cartes, {Numeros} numéros", produits.Count, _indexTcgplayer.Count);
            return _indexTcgplayer;
        }
        finally
        {
            _verrou.Release();
        }
    }

    private async Task<(List<ProduitTcgplayer> Produits, bool Complet)> ConstruireIndexTcgplayerAsync(CancellationToken annulation)
    {
        var groupes = AnalyseOnePiece.LireGroupes(await http.GetStringAsync(RacineTcgcsv + "groups", annulation));
        var produits = new System.Collections.Concurrent.ConcurrentBag<ProduitTcgplayer>();
        var echecs = 0;

        // Quatre groupes à la fois : assez rapide sans peser sur un service gratuit.
        await Parallel.ForEachAsync(
            groupes,
            new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = annulation },
            async (groupe, jeton) =>
            {
                try
                {
                    var jsonProduits = await http.GetStringAsync($"{RacineTcgcsv}{groupe.Id}/products", jeton);
                    var jsonPrix = await http.GetStringAsync($"{RacineTcgcsv}{groupe.Id}/prices", jeton);
                    foreach (var produit in AnalyseOnePiece.IndexerGroupe(jsonProduits, jsonPrix, groupe.Nom))
                    {
                        produits.Add(produit);
                    }
                }
                catch (Exception erreur) when (erreur is HttpRequestException or JsonException)
                {
                    Interlocked.Increment(ref echecs);
                }
            });

        if (produits.IsEmpty)
        {
            throw new HttpRequestException("Aucun groupe TCGplayer n'a pu être lu.");
        }

        if (echecs > 0)
        {
            journal.LogWarning("Index TCGplayer One Piece incomplet : {Echecs} groupe(s) sur {Groupes} illisible(s)", echecs, groupes.Count);
        }

        return ([.. produits.OrderBy(p => p.Id)], echecs == 0);
    }
}

public sealed record ProduitCardmarket(int Id, string Nom, string Numero);

public sealed record CoteCardmarket(decimal? Tendance, decimal? Bas);

public sealed record CatalogueCardmarket(
    IReadOnlyList<ProduitCardmarket> Produits,
    IReadOnlyDictionary<int, CoteCardmarket> Cotes,
    DateTime? CotesMisesAJourUtc);

public sealed record GroupeTcgplayer(int Id, string Nom);

public sealed record PrixTcgplayer(string SousType, decimal Marche, decimal? Bas);

/// <summary>Carte du catalogue TCGplayer : une illustration précise, dans un groupe donné.</summary>
public sealed record ProduitTcgplayer(int Id, string Nom, string Numero, string? UrlImage, string Groupe, List<PrixTcgplayer> Prix);

public sealed record ComplementTcgplayer(string Extension, string? UrlImage, IReadOnlyList<Cote> Cotes);

/// <summary>Lecture des fichiers Cardmarket et tcgcsv, séparée des appels réseau pour être testée.</summary>
public static partial class AnalyseOnePiece
{
    [GeneratedRegex(@"^[A-Za-z]{1,3}\d{0,2}-\d{3}$")]
    private static partial Regex ModeleNumero();

    [GeneratedRegex(@"^(?<nom>.*?)\s*\((?<numero>[A-Za-z]{1,3}\d{0,2}-\d{3})\)")]
    private static partial Regex ModeleNomProduit();

    public static bool EstNumero(string texte) => ModeleNumero().IsMatch(texte);

    /// <summary>Partie du numéro qui désigne l'extension : « OP01 » pour « OP01-001 ».</summary>
    public static string Prefixe(string numero)
    {
        var tiret = numero.IndexOf('-');
        return (tiret > 0 ? numero[..tiret] : numero).ToUpperInvariant();
    }

    public static CatalogueCardmarket LireCardmarket(string jsonProduits, string jsonCotes)
    {
        var produits = new List<ProduitCardmarket>();
        using (var document = JsonDocument.Parse(jsonProduits))
        {
            if (document.RootElement.TryGetProperty("products", out var liste) && liste.ValueKind == JsonValueKind.Array)
            {
                foreach (var produit in liste.EnumerateArray())
                {
                    // Le numéro de carte n'existe que dans le nom : « Roronoa Zoro (OP01-001) ».
                    var correspondance = ModeleNomProduit().Match(produit.Texte("name") ?? "");
                    if (correspondance.Success && produit.Nombre("idProduct") is { } id)
                    {
                        produits.Add(new ProduitCardmarket(
                            (int)id,
                            correspondance.Groups["nom"].Value,
                            correspondance.Groups["numero"].Value.ToUpperInvariant()));
                    }
                }
            }
        }

        var cotes = new Dictionary<int, CoteCardmarket>();
        DateTime? date;
        using (var document = JsonDocument.Parse(jsonCotes))
        {
            date = document.RootElement.DateUtc("createdAt");
            if (document.RootElement.TryGetProperty("priceGuides", out var liste) && liste.ValueKind == JsonValueKind.Array)
            {
                foreach (var cote in liste.EnumerateArray())
                {
                    if (cote.Nombre("idProduct") is { } id)
                    {
                        cotes[(int)id] = new CoteCardmarket(cote.Prix("trend"), cote.Prix("low"));
                    }
                }
            }
        }

        return new CatalogueCardmarket(produits, cotes, date);
    }

    /// <summary>
    /// Une cote par produit Cardmarket portant ce numéro. Cardmarket ne nomme pas les versions
    /// (normale, art alternatif…) : elles sont présentées de la plus chère à la moins chère, et la
    /// plus chère est retenue par défaut (voir decisions.md : on met en vente des cartes de valeur).
    /// </summary>
    public static List<Cote> CotesCardmarket(IEnumerable<ProduitCardmarket> produits, CatalogueCardmarket catalogue)
    {
        var cotes = produits
            .Select(p => (Produit: p, Cote: catalogue.Cotes.GetValueOrDefault(p.Id)))
            .Where(x => x.Cote?.Tendance is not null)
            .OrderByDescending(x => x.Cote!.Tendance)
            .Select((x, rang) => new Cote
            {
                Source = SourceCote.Cardmarket,
                Libelle = $"Version {rang + 1} (produit {x.Produit.Id})",
                Devise = "EUR",
                PrixMarche = x.Cote!.Tendance,
                PrixBas = x.Cote.Bas,
                MiseAJourUtc = catalogue.CotesMisesAJourUtc,
                Retenue = rang == 0,
            })
            .ToList();
        return cotes;
    }

    /// <summary>Liste des extensions (« groupes ») du jeu chez TCGplayer.</summary>
    public static List<GroupeTcgplayer> LireGroupes(string jsonGroupes)
    {
        var groupes = new List<GroupeTcgplayer>();
        using var document = JsonDocument.Parse(jsonGroupes);
        if (document.RootElement.TryGetProperty("results", out var liste) && liste.ValueKind == JsonValueKind.Array)
        {
            foreach (var groupe in liste.EnumerateArray())
            {
                if (groupe.Nombre("groupId") is { } id)
                {
                    groupes.Add(new GroupeTcgplayer((int)id, groupe.Texte("name") ?? ""));
                }
            }
        }

        return groupes;
    }

    /// <summary>
    /// Cartes numérotées d'un groupe TCGplayer, avec leurs prix. Une carte promotionnelle ou une
    /// réédition peut se trouver dans un tout autre groupe que celui de son numéro.
    /// </summary>
    public static List<ProduitTcgplayer> IndexerGroupe(string jsonProduits, string jsonPrix, string nomGroupe)
    {
        var prixParProduit = new Dictionary<int, List<PrixTcgplayer>>();
        using (var document = JsonDocument.Parse(jsonPrix))
        {
            if (document.RootElement.TryGetProperty("results", out var liste) && liste.ValueKind == JsonValueKind.Array)
            {
                foreach (var prix in liste.EnumerateArray())
                {
                    if (prix.Nombre("productId") is { } id && prix.Prix("marketPrice") is { } marche)
                    {
                        if (!prixParProduit.TryGetValue((int)id, out var connus))
                        {
                            prixParProduit[(int)id] = connus = [];
                        }

                        connus.Add(new PrixTcgplayer(prix.Texte("subTypeName") ?? "Normal", marche, prix.Prix("lowPrice")));
                    }
                }
            }
        }

        var produits = new List<ProduitTcgplayer>();
        using (var document = JsonDocument.Parse(jsonProduits))
        {
            if (document.RootElement.TryGetProperty("results", out var liste) && liste.ValueKind == JsonValueKind.Array)
            {
                foreach (var produit in liste.EnumerateArray())
                {
                    if (produit.Nombre("productId") is { } id && LireNumero(produit) is { } numero)
                    {
                        produits.Add(new ProduitTcgplayer(
                            (int)id,
                            produit.Texte("name") ?? numero,
                            numero.ToUpperInvariant(),
                            // Le catalogue donne une vignette de 200 px ; la même image existe en 400 px.
                            produit.Texte("imageUrl")?.Replace("_200w.", "_400w."),
                            nomGroupe,
                            prixParProduit.GetValueOrDefault((int)id) ?? []));
                    }
                }
            }
        }

        return produits;
    }

    /// <summary>Cotes et versions tirées des produits TCGplayer qui portent un même numéro de carte.</summary>
    public static ComplementTcgplayer? CotesTcgplayer(IReadOnlyList<ProduitTcgplayer> produits)
    {
        var cotes = produits
            .SelectMany(produit => produit.Prix.Select(prix => new Cote
            {
                Source = SourceCote.Tcgplayer,
                Libelle = $"{produit.Nom} ({prix.SousType})",
                Devise = "USD",
                PrixMarche = prix.Marche,
                PrixBas = prix.Bas,
                // Chaque produit TCGplayer est une illustration distincte de la carte.
                CleVersion = produit.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                LibelleVersion = LibelleVersion(produit.Nom),
                UrlImageVersion = produit.UrlImage,
                // Une même carte paraît dans plusieurs séries selon la version : chacune garde la sienne.
                ExtensionVersion = produit.Groupe,
            }))
            // La plus chère d'abord : c'est elle qui est retenue par défaut.
            .OrderByDescending(c => c.PrixMarche)
            .ToList();
        if (produits.Count == 0)
        {
            return null;
        }

        if (cotes.Count > 0)
        {
            cotes[0].Retenue = true;
        }

        // Extension et image par défaut : celles de la version retenue, sinon du premier produit connu.
        var reference = cotes.Count > 0 ? produits.First(p => p.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) == cotes[0].CleVersion) : produits[0];
        return new ComplementTcgplayer(reference.Groupe, reference.UrlImage, cotes);
    }

    /// <summary>Cotes d'un numéro de carte lues dans les fichiers d'un seul groupe.</summary>
    public static ComplementTcgplayer LireTcgplayer(string jsonProduits, string jsonPrix, string numero, string extension)
    {
        var produits = IndexerGroupe(jsonProduits, jsonPrix, extension)
            .Where(p => string.Equals(p.Numero, numero, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return CotesTcgplayer(produits) ?? new ComplementTcgplayer(extension, null, []);
    }

    /// <summary>
    /// Nom de la version d'après le nom du produit TCGplayer : « Nico Robin (Manga) » donne « Manga »,
    /// « Roronoa Zoro (001) (Parallel) » donne « Parallel », un nom sans parenthèse donne « Normale ».
    /// </summary>
    public static string LibelleVersion(string nomProduit)
    {
        // Les parenthèses contiennent parfois le numéro de la carte (« Sabo (P-105) (SP) ») : ce n'est pas une version.
        var mentions = ModeleParentheses().Matches(nomProduit)
            .Select(m => m.Groups[1].Value.Trim())
            .Where(m => m.Length > 0 && !m.All(char.IsDigit) && !EstNumero(m))
            .ToList();
        return mentions.Count == 0 ? "Normale" : string.Join(" · ", mentions);
    }

    /// <summary>
    /// Rattache les cotes Cardmarket aux versions connues par TCGplayer. Cardmarket ne nomme pas ses
    /// versions : quand les deux sources en comptent autant, elles sont appariées par rang de prix
    /// (la moins chère avec la moins chère). Sinon les cotes Cardmarket restent sans version.
    /// </summary>
    public static void ApparierCardmarket(IReadOnlyList<Cote> cotesCardmarket, IReadOnlyList<Cote> cotesTcgplayer)
    {
        var versions = cotesTcgplayer
            .Where(c => c.CleVersion is not null)
            .GroupBy(c => c.CleVersion)
            .Select(g => g.OrderBy(c => c.PrixMarche).First())
            .OrderBy(c => c.PrixMarche)
            .ToList();
        if (versions.Count == 0 || versions.Count != cotesCardmarket.Count)
        {
            return;
        }

        var rang = 0;
        foreach (var cote in cotesCardmarket.OrderBy(c => c.PrixMarche))
        {
            var version = versions[rang++];
            cote.CleVersion = version.CleVersion;
            cote.LibelleVersion = version.LibelleVersion;
            cote.UrlImageVersion = version.UrlImageVersion;
            cote.ExtensionVersion = version.ExtensionVersion;
            cote.Libelle = $"{version.LibelleVersion} — appariée par le prix";
        }
    }

    [GeneratedRegex(@"\(([^()]*)\)")]
    private static partial Regex ModeleParentheses();

    /// <summary>Numéro de carte d'un produit TCGplayer ; null pour les boîtes, boosters et autres produits scellés.</summary>
    private static string? LireNumero(JsonElement produit)
    {
        if (!produit.TryGetProperty("extendedData", out var donnees) || donnees.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var donnee in donnees.EnumerateArray())
        {
            if (donnee.Texte("name") == "Number" && donnee.Texte("value") is { Length: > 0 } numero)
            {
                return numero.Trim();
            }
        }

        return null;
    }
}
