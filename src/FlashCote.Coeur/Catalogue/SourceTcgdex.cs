using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Catalogue;

/// <summary>
/// Cartes Pokémon et leurs cotes, via l'API TCGdex : catalogue français par défaut (cotes Cardmarket
/// et TCGplayer), catalogue japonais pour les cartes japonaises (séries, images et cote Cardmarket
/// propres à l'édition japonaise).
/// </summary>
public sealed class SourceTcgdex(HttpClient http) : ISourceCatalogue
{
    private const string RacineApi = "https://api.tcgdex.net/v2/";
    private const int ResultatsMax = 40;

    /// <summary>Marque, dans l'identifiant d'une carte, qu'elle vient du catalogue japonais.</summary>
    public const string PrefixeJaponais = "ja:";

    public Jeu Jeu => Jeu.Pokemon;

    public string AideRecherche =>
        "Nom de la carte, avec ou sans son numéro. Exemples : « Pikachu 025 », « Dracaufeu ex ». Pour une carte japonaise, choisissez d'abord la langue Japonais à l'étape 3, puis cherchez par son numéro complet, par exemple « 025/165 ».";

    public async Task<IReadOnlyList<ResultatRecherche>> RechercherAsync(string texte, string? langue, CancellationToken annulation)
    {
        var (nom, numero, total) = AnalyseTcgdex.AnalyserRecherche(texte);
        if (nom is null && numero is null)
        {
            return [];
        }

        var japonais = langue == "Japonais" || AnalyseTcgdex.EstEnJaponais(texte);
        var catalogue = japonais ? "ja" : "fr";
        var prefixe = japonais ? PrefixeJaponais : "";

        // Un nom en alphabet latin ne se retrouve pas dans le catalogue japonais : seul le numéro y sert.
        if (japonais && nom is not null && !AnalyseTcgdex.EstEnJaponais(nom))
        {
            nom = null;
            if (numero is null)
            {
                return [];
            }
        }

        // « 225/214 » désigne presque à lui seul la carte : numéro et taille de l'extension. Cette
        // recherche ne dépend pas de la graphie du nom, qui ne sert plus qu'à départager.
        if (numero is not null && total is not null)
        {
            var parNumero = await InterrogerAsync(catalogue, prefixe, null, numero, total, annulation);
            if (parNumero.Count > 0)
            {
                var memeNom = nom is null ? [] : parNumero.Where(r => AnalyseTcgdex.PartagentUnMot(r.Nom, nom)).ToList();
                return memeNom.Count > 0 ? memeNom : parNumero;
            }
        }

        // Le catalogue compare les noms caractère par caractère : il écrit « d’Alola » avec une
        // apostrophe typographique là où l'on tape une apostrophe droite. On essaie donc les
        // graphies du nom, puis son mot le plus long, moins sujet à ces écarts.
        foreach (var variante in AnalyseTcgdex.VariantesDuNom(nom))
        {
            var trouves = await InterrogerAsync(catalogue, prefixe, variante, numero, null, annulation);
            if (trouves.Count > 0)
            {
                return trouves;
            }
        }

        return [];
    }

    private async Task<IReadOnlyList<ResultatRecherche>> InterrogerAsync(
        string catalogue, string prefixe, string? nom, string? numero, string? total, CancellationToken annulation)
    {
        var parametres = new List<string>();
        if (nom is not null)
        {
            parametres.Add("name=" + Uri.EscapeDataString(nom));
        }

        if (numero is not null)
        {
            parametres.Add("localId=" + Uri.EscapeDataString(numero));
        }

        if (total is not null)
        {
            parametres.Add("set.cardCount.official=" + Uri.EscapeDataString(total));
        }

        parametres.Add("pagination:itemsPerPage=" + ResultatsMax.ToString(CultureInfo.InvariantCulture));
        var json = await http.GetStringAsync($"{RacineApi}{catalogue}/cards?{string.Join('&', parametres)}", annulation);
        return AnalyseTcgdex.LireResultats(json, numero, prefixe);
    }

    public async Task<FicheCarte?> ObtenirFicheAsync(string identifiant, CancellationToken annulation)
    {
        var japonais = identifiant.StartsWith(PrefixeJaponais, StringComparison.Ordinal);
        var catalogue = japonais ? "ja" : "fr";
        var cle = japonais ? identifiant[PrefixeJaponais.Length..] : identifiant;

        using var reponse = await http.GetAsync($"{RacineApi}{catalogue}/cards/{Uri.EscapeDataString(cle)}", annulation);
        if (reponse.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        reponse.EnsureSuccessStatusCode();
        var json = await reponse.Content.ReadAsStringAsync(annulation);
        var fiche = AnalyseTcgdex.LireFiche(json, japonais ? PrefixeJaponais : "", avecCodeDeSerie: japonais);
        if (fiche is null || !japonais)
        {
            return fiche;
        }

        // Une annonce en français a besoin d'un nom lisible : celui du Pokémon en français, retrouvé
        // par son numéro de Pokédex, suivi du nom imprimé sur la carte.
        var nomFrancais = await ChercherNomFrancaisAsync(AnalyseTcgdex.LireNumeroPokedex(json), annulation);
        return nomFrancais is null ? fiche : fiche with { Nom = $"{nomFrancais} {fiche.Nom}" };
    }

    private async Task<string?> ChercherNomFrancaisAsync(int? numeroPokedex, CancellationToken annulation)
    {
        if (numeroPokedex is null)
        {
            return null;
        }

        try
        {
            var json = await http.GetStringAsync(
                // « eq: » impose l'égalité : sans lui le filtre est une recherche « contient », et 25 ramène aussi 252.
                $"{RacineApi}fr/cards?dexId=eq:{numeroPokedex.Value.ToString(CultureInfo.InvariantCulture)}&category=Pok%C3%A9mon&pagination:itemsPerPage=20", annulation);
            return AnalyseTcgdex.NomLePlusCourt(json);
        }
        catch (Exception erreur) when (erreur is HttpRequestException or JsonException)
        {
            // Le nom français n'est qu'un confort : la fiche japonaise reste utilisable sans lui.
            return null;
        }
    }
}
/// <summary>Lecture des réponses TCGdex, séparée des appels réseau pour être testée sur des exemples.</summary>
public static partial class AnalyseTcgdex
{
    [GeneratedRegex(@"^(?<numero>[A-Za-z]{0,3}\d{1,3})(/(?<total>\d{1,3}))?$")]
    private static partial Regex ModeleNumero();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex ModeleMot();

    /// <summary>Sépare le nom et le numéro dans une saisie comme « Pikachu 025/165 ».</summary>
    public static (string? Nom, string? Numero) DecouperRecherche(string texte)
    {
        var (nom, numero, _) = AnalyserRecherche(texte);
        return (nom, numero);
    }

    /// <summary>
    /// Graphies à essayer pour un nom, de la plus fidèle à la plus tolérante : tel quel, avec
    /// l'autre forme d'apostrophe, puis son mot le plus long seul.
    /// </summary>
    public static IReadOnlyList<string?> VariantesDuNom(string? nom)
    {
        if (nom is null)
        {
            return [null];
        }

        var variantes = new List<string?> { nom };
        if (nom.Contains('\''))
        {
            variantes.Add(nom.Replace('\'', '’'));
        }
        else if (nom.Contains('’'))
        {
            variantes.Add(nom.Replace('’', '\''));
        }

        var plusLong = ModeleMot().Matches(nom).Select(m => m.Value).OrderByDescending(m => m.Length).FirstOrDefault();
        if (plusLong is { Length: >= 4 } && !string.Equals(plusLong, nom, StringComparison.OrdinalIgnoreCase))
        {
            variantes.Add(plusLong);
        }

        return variantes;
    }

    /// <summary>Vrai si les deux noms ont un mot d'au moins quatre lettres en commun, sans tenir compte des accents ni de la casse.</summary>
    public static bool PartagentUnMot(string nom, string autre)
    {
        static HashSet<string> Mots(string texte)
        {
            var decompose = texte.Normalize(System.Text.NormalizationForm.FormD);
            var sansAccents = new string(decompose.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
            return ModeleMot().Matches(sansAccents.ToLowerInvariant()).Select(m => m.Value).Where(m => m.Length >= 4).ToHashSet();
        }

        return Mots(nom).Overlaps(Mots(autre));
    }

    /// <summary>Sépare le nom, le numéro et la taille de l'extension dans une saisie comme « Pikachu 025/165 ».</summary>
    public static (string? Nom, string? Numero, string? Total) AnalyserRecherche(string texte)
    {
        string? numero = null;
        string? total = null;
        var mots = new List<string>();
        foreach (var mot in texte.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var correspondance = ModeleNumero().Match(mot);
            if (numero is null && correspondance.Success)
            {
                // Les anciennes extensions numérotent « 25 » et les récentes « 025 » : la recherche se
                // fait sans les zéros de tête, le tri exact est fait ensuite sur les résultats.
                var brut = correspondance.Groups["numero"].Value;
                numero = brut.All(char.IsDigit) ? brut.TrimStart('0') : brut;
                if (numero.Length == 0)
                {
                    numero = "0";
                }

                if (correspondance.Groups["total"].Success)
                {
                    total = correspondance.Groups["total"].Value.TrimStart('0');
                    total = total.Length == 0 ? null : total;
                }
            }
            else
            {
                mots.Add(mot);
            }
        }

        return (mots.Count > 0 ? string.Join(' ', mots) : null, numero, total);
    }

    /// <summary>Vrai si le texte contient des caractères japonais (hiragana, katakana ou kanji).</summary>
    public static bool EstEnJaponais(string texte) =>
        texte.Any(c => c is (>= '぀' and <= 'ヿ') or (>= '一' and <= '鿿') or (>= 'ｦ' and <= 'ﾝ'));

    /// <summary>Premier numéro de Pokédex de la carte ; null pour un Dresseur ou une Énergie.</summary>
    public static int? LireNumeroPokedex(string jsonFiche)
    {
        using var document = JsonDocument.Parse(jsonFiche);
        return document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty("dexId", out var numeros)
            && numeros.ValueKind == JsonValueKind.Array
            && numeros.GetArrayLength() > 0
            && numeros[0].TryGetInt32(out var numero)
                ? numero
                : null;
    }

    /// <summary>
    /// Nom le plus court d'une liste de cartes d'un même Pokémon : « Pikachu » plutôt que
    /// « Pikachu-ex » ou « Pikachu de Surfeur ». Null si la liste est vide.
    /// </summary>
    public static string? NomLePlusCourt(string jsonCartes)
    {
        using var document = JsonDocument.Parse(jsonCartes);
        return document.RootElement.ValueKind != JsonValueKind.Array
            ? null
            : document.RootElement.EnumerateArray()
                .Select(carte => carte.Texte("name"))
                .Where(nom => !string.IsNullOrWhiteSpace(nom))
                .OrderBy(nom => nom!.Length)
                .FirstOrDefault();
    }

    /// <param name="prefixe">Ajouté devant chaque identifiant, pour marquer le catalogue d'origine.</param>
    public static IReadOnlyList<ResultatRecherche> LireResultats(string json, string? numeroCherche, string prefixe = "")
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var resultats = new List<ResultatRecherche>();
        foreach (var carte in document.RootElement.EnumerateArray())
        {
            if (carte.Texte("id") is not { } identifiant)
            {
                continue;
            }

            // Les cartes du jeu mobile « Pocket » sont numériques : elles ne se vendent pas.
            var image = carte.Texte("image");
            if (image is not null && image.Contains("/tcgp/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            resultats.Add(new ResultatRecherche(
                Jeu.Pokemon,
                prefixe + identifiant,
                carte.Texte("name") ?? identifiant,
                carte.Texte("localId") ?? "",
                image is null ? null : image + "/low.webp"));
        }

        // Le filtre de l'API est une recherche « contient » : « 25 » ramène aussi « 125 » et « 250 ».
        if (numeroCherche is not null)
        {
            var exacts = resultats.Where(r => MemeNumero(r.Numero, numeroCherche)).ToList();
            if (exacts.Count > 0)
            {
                return exacts;
            }
        }

        return resultats;
    }

    /// <param name="prefixe">Ajouté devant l'identifiant, pour marquer le catalogue d'origine.</param>
    /// <param name="avecCodeDeSerie">Fait précéder le nom de la série de son code (« SV2a »), lisible quand le nom est en japonais.</param>
    public static FicheCarte? LireFiche(string json, string prefixe = "", bool avecCodeDeSerie = false)
    {
        using var document = JsonDocument.Parse(json);
        var carte = document.RootElement;
        if (carte.Texte("id") is not { } identifiant)
        {
            return null;
        }

        var numero = carte.Texte("localId") ?? "";
        var extension = "";
        if (carte.Objet("set") is { } serie)
        {
            extension = serie.Texte("name") ?? "";
            if (avecCodeDeSerie && serie.Texte("id") is { Length: > 0 } code)
            {
                extension = $"{code} {extension}".Trim();
            }

            if (serie.Objet("cardCount") is { } decompte
                && decompte.Nombre("official") is { } officiel and > 0
                && numero.All(char.IsDigit))
            {
                var total = ((int)officiel).ToString(CultureInfo.InvariantCulture).PadLeft(numero.Length, '0');
                numero = $"{numero}/{total}";
            }
        }

        var image = carte.Texte("image");
        return new FicheCarte(
            Jeu.Pokemon,
            prefixe + identifiant,
            carte.Texte("name") ?? identifiant,
            numero,
            extension,
            image is null ? null : image + "/high.webp",
            LireCotes(carte));
    }

    private static List<Cote> LireCotes(JsonElement carte)
    {
        var cotes = new List<Cote>();
        if (carte.Objet("pricing") is not { } prix)
        {
            return cotes;
        }

        if (prix.Objet("cardmarket") is { } cardmarket)
        {
            var date = cardmarket.DateUtc("updated");
            var devise = cardmarket.Texte("unit") ?? "EUR";
            if (cardmarket.Prix("trend") is { } tendance)
            {
                cotes.Add(new Cote
                {
                    Source = SourceCote.Cardmarket,
                    Libelle = "Version standard",
                    Devise = devise,
                    PrixMarche = tendance,
                    PrixBas = cardmarket.Prix("low"),
                    MiseAJourUtc = date,
                    Retenue = true,
                });
            }

            if (cardmarket.Prix("trend-holo") is { } tendanceHolo)
            {
                cotes.Add(new Cote
                {
                    Source = SourceCote.Cardmarket,
                    Libelle = "Version reverse / holo",
                    Devise = devise,
                    PrixMarche = tendanceHolo,
                    PrixBas = cardmarket.Prix("low-holo"),
                    MiseAJourUtc = date,
                    Retenue = cotes.Count == 0,
                });
            }
        }

        if (prix.Objet("tcgplayer") is { } tcgplayer)
        {
            var date = tcgplayer.DateUtc("updated");
            var devise = tcgplayer.Texte("unit") ?? "USD";
            var variantes = new List<Cote>();
            foreach (var propriete in tcgplayer.EnumerateObject())
            {
                if (propriete.Value.ValueKind != JsonValueKind.Object || propriete.Value.Prix("marketPrice") is not { } marche)
                {
                    continue;
                }

                variantes.Add(new Cote
                {
                    Source = SourceCote.Tcgplayer,
                    Libelle = LibelleVarianteTcgplayer(propriete.Name),
                    Devise = devise,
                    PrixMarche = marche,
                    PrixBas = propriete.Value.Prix("lowPrice"),
                    MiseAJourUtc = date,
                });
            }

            // Par défaut, la version la plus courante : non brillante, puis holo, puis édition
            // illimitée. Jamais la première édition quand une autre variante existe : elle se
            // reconnaît à son tampon, et vaut souvent plusieurs fois plus.
            var parDefaut = variantes.FirstOrDefault(v => v.Libelle == "Version normale")
                ?? variantes.FirstOrDefault(v => v.Libelle == "Version holo")
                ?? variantes.FirstOrDefault(v => v.Libelle == "Édition illimitée holo")
                ?? variantes.FirstOrDefault(v => v.Libelle == "Édition illimitée")
                ?? variantes.FirstOrDefault(v => !Editions.EstPremiereEdition(v.Libelle))
                ?? variantes.FirstOrDefault();
            parDefaut?.Retenue = true;
            cotes.AddRange(variantes);
        }

        return cotes;
    }

    private static string LibelleVarianteTcgplayer(string cle) => cle switch
    {
        "normal" => "Version normale",
        "holofoil" => "Version holo",
        "reverse-holofoil" => "Version reverse",
        "1st-edition" or "1st-edition-normal" => "Première édition",
        "1st-edition-holofoil" => "Première édition holo",
        "unlimited" => "Édition illimitée",
        "unlimited-holofoil" => "Édition illimitée holo",
        _ => cle,
    };

    private static bool MemeNumero(string numero, string cherche) =>
        string.Equals(numero.TrimStart('0'), cherche.TrimStart('0'), StringComparison.OrdinalIgnoreCase);
}
