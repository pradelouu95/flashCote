using System.Globalization;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FlashCote.Coeur.Catalogue;
using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Ebay;

/// <summary>Catégorie d'eBay où une annonce peut être déposée : son identifiant et son chemin, « Monnaies > Pièces euro > France ».</summary>
public sealed record CategorieTrouvee(string Identifiant, string Chemin)
{
    [JsonIgnore]
    public string Affichage => $"{Identifiant} — {Chemin}";
}

/// <summary>
/// Toutes les catégories d'eBay France (API Taxonomy, <c>get_category_tree</c>), téléchargées une fois
/// et gardées sur le poste : la recherche se fait ensuite sans réseau. Seules les clés de
/// l'application sont nécessaires.
/// </summary>
/// <param name="dossierCache">Dossier où la liste téléchargée est conservée.</param>
public sealed class ServiceCategoriesEbay(HttpClient http, ServiceCompteEbay compte, string dossierCache, ILogger<ServiceCategoriesEbay> journal)
{
    /// <summary>Arbre des catégories d'eBay France, le seul site vers lequel l'application publie.</summary>
    private const string ArbreFrance = "71";

    private IReadOnlyList<CategorieTrouvee>? _categories;

    private string Fichier => Path.Combine(dossierCache, $"categories-ebay-{ArbreFrance}.json");

    /// <summary>Les catégories connues : en mémoire, sinon sur le poste, sinon téléchargées depuis eBay.</summary>
    public async Task<IReadOnlyList<CategorieTrouvee>> ObtenirAsync(CancellationToken annulation)
    {
        if (_categories is not null)
        {
            return _categories;
        }

        if (File.Exists(Fichier))
        {
            try
            {
                var lues = JsonSerializer.Deserialize<List<CategorieTrouvee>>(await File.ReadAllTextAsync(Fichier, annulation));
                if (lues is { Count: > 0 })
                {
                    return _categories = lues;
                }
            }
            catch (Exception erreur) when (erreur is JsonException or IOException)
            {
                journal.LogWarning("Liste des catégories eBay illisible sur le poste : elle est téléchargée de nouveau");
            }
        }

        return await TelechargerAsync(annulation);
    }

    /// <summary>Télécharge la liste complète depuis eBay et remplace celle du poste.</summary>
    public async Task<IReadOnlyList<CategorieTrouvee>> TelechargerAsync(CancellationToken annulation)
    {
        var jeton = await compte.ObtenirJetonApplicationAsync(annulation);
        using var requete = new HttpRequestMessage(HttpMethod.Get, $"https://{compte.HoteApi}/commerce/taxonomy/v1/category_tree/{ArbreFrance}");
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);

        // La liste pèse plusieurs mégaoctets : eBay recommande de la demander compressée.
        requete.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

        using var reponse = await http.SendAsync(requete, HttpCompletionOption.ResponseHeadersRead, annulation);
        if (!reponse.IsSuccessStatusCode)
        {
            journal.LogWarning("eBay a refusé la liste des catégories : HTTP {Statut}", (int)reponse.StatusCode);
            throw new EbayException((int)reponse.StatusCode is 401 or 403
                ? "eBay a refusé de donner ses catégories : vérifiez les clés de l'application dans les Réglages, rubrique « Compte eBay »."
                : $"eBay n'a pas pu donner ses catégories (erreur {(int)reponse.StatusCode}).");
        }

        List<CategorieTrouvee> categories;
        try
        {
            await using var flux = await reponse.Content.ReadAsStreamAsync(annulation);
            await using Stream clair = reponse.Content.Headers.ContentEncoding.Contains("gzip") ? new GZipStream(flux, CompressionMode.Decompress) : flux;
            using var lecteur = new StreamReader(clair, Encoding.UTF8);
            categories = LireArbre(await lecteur.ReadToEndAsync(annulation));
        }
        catch (Exception erreur) when (erreur is JsonException or InvalidDataException)
        {
            throw new EbayException("La réponse d'eBay est illisible.", erreur);
        }

        if (categories.Count == 0)
        {
            throw new EbayException("eBay n'a renvoyé aucune catégorie.");
        }

        Directory.CreateDirectory(dossierCache);
        await File.WriteAllTextAsync(Fichier, JsonSerializer.Serialize(categories), annulation);
        journal.LogInformation("Catégories eBay téléchargées : {Nombre}", categories.Count);
        return _categories = categories;
    }

    /// <summary>
    /// Catégories finales de l'arbre (celles où l'on peut déposer une annonce), avec leur chemin
    /// depuis le premier niveau.
    /// </summary>
    public static List<CategorieTrouvee> LireArbre(string json)
    {
        var categories = new List<CategorieTrouvee>();
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 128 });
        if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.Objet("rootCategoryNode") is { } racine)
        {
            // La racine n'est pas une catégorie : seuls ses descendants comptent.
            foreach (var enfant in Enfants(racine))
            {
                Parcourir(enfant, "", categories);
            }
        }

        return categories;
    }

    /// <summary>
    /// Catégories dont le chemin contient tous les mots cherchés (sans tenir compte des accents ni de
    /// la casse), ou dont l'identifiant est le nombre saisi. Celles dont le nom même contient les
    /// mots viennent d'abord, puis les chemins les plus courts.
    /// </summary>
    public static List<CategorieTrouvee> Filtrer(IEnumerable<CategorieTrouvee> categories, string recherche, int maximum = 40)
    {
        var mots = Normaliser(recherche).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (mots.Length == 0)
        {
            return [];
        }

        return
        [
            .. categories
                .Select(c => (Categorie: c, Chemin: Normaliser(c.Chemin)))
                .Where(c => c.Categorie.Identifiant == recherche.Trim() || mots.All(c.Chemin.Contains))
                .OrderBy(c => mots.All(c.Chemin[(c.Chemin.LastIndexOf('>') + 1)..].Contains) ? 0 : 1)
                .ThenBy(c => c.Chemin.Length)
                .Take(maximum)
                .Select(c => c.Categorie),
        ];
    }

    private static void Parcourir(JsonElement noeud, string cheminParent, List<CategorieTrouvee> categories)
    {
        if (noeud.Objet("category") is not { } categorie || categorie.Texte("categoryId") is not { Length: > 0 } identifiant)
        {
            return;
        }

        var nom = categorie.Texte("categoryName") ?? identifiant;
        var chemin = cheminParent.Length == 0 ? nom : $"{cheminParent} > {nom}";
        var enfants = Enfants(noeud).ToList();
        if (enfants.Count == 0)
        {
            categories.Add(new CategorieTrouvee(identifiant, chemin));
            return;
        }

        foreach (var enfant in enfants)
        {
            Parcourir(enfant, chemin, categories);
        }
    }

    private static IEnumerable<JsonElement> Enfants(JsonElement noeud) =>
        noeud.TryGetProperty("childCategoryTreeNodes", out var enfants) && enfants.ValueKind == JsonValueKind.Array
            ? enfants.EnumerateArray()
            : [];

    private static string Normaliser(string texte) =>
        new string(texte.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray())
            .ToLowerInvariant().Trim();
}
