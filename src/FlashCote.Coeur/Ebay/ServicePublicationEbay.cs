using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Ebay;

/// <summary>Règles de vente du compte eBay, par nature.</summary>
public sealed record ReglesVenteEbay(
    IReadOnlyList<RegleVenteEbay> Livraison, IReadOnlyList<RegleVenteEbay> Retours, IReadOnlyList<RegleVenteEbay> Paiement);

/// <summary>Réponse d'eBay à une annonce acceptée.</summary>
/// <param name="NumeroAnnonce">Numéro de l'annonce en ligne ; vide pour une simple vérification.</param>
/// <param name="Frais">Frais de mise en vente annoncés par eBay.</param>
/// <param name="Avertissements">Remarques d'eBay qui n'empêchent pas la mise en vente.</param>
public sealed record ResultatPublication(string NumeroAnnonce, decimal Frais, IReadOnlyList<string> Avertissements);

/// <summary>
/// Met une annonce en vente sur eBay au nom du vendeur connecté : photos envoyées par l'API Media,
/// annonce créée par l'API Trading (<c>AddFixedPriceItem</c>), qui laisse l'annonce modifiable
/// ensuite dans eBay. La livraison, les retours et le paiement viennent des règles de vente du
/// compte, choisies dans les Réglages.
/// </summary>
public sealed class ServicePublicationEbay(HttpClient http, Reglages reglages, ServiceCompteEbay compte, ILogger<ServicePublicationEbay> journal)
{
    /// <summary>Nombre maximal de photos d'une annonce eBay.</summary>
    public const int PhotosMax = 24;

    private string HoteMedia => compte.EstBacASable ? "apim.sandbox.ebay.com" : "apim.ebay.com";

    /// <summary>Lit les règles de vente (livraison, retours, paiement) du compte connecté.</summary>
    public async Task<ReglesVenteEbay> ListerReglesAsync(CancellationToken annulation)
    {
        var jeton = await compte.ObtenirJetonAccesAsync(annulation);
        return new ReglesVenteEbay(
            await ListerAsync("fulfillment_policy", "fulfillmentPolicies", "fulfillmentPolicyId", jeton, annulation),
            await ListerAsync("return_policy", "returnPolicies", "returnPolicyId", jeton, annulation),
            await ListerAsync("payment_policy", "paymentPolicies", "paymentPolicyId", jeton, annulation));
    }

    /// <summary>Soumet l'annonce à eBay sans la mettre en vente : eBay dit ce qu'il refuserait, et ses frais.</summary>
    public Task<ResultatPublication> VerifierAsync(Article article, CancellationToken annulation) =>
        EnvoyerAsync(article, "VerifyAddFixedPriceItem", annulation);

    /// <summary>Met l'annonce en vente.</summary>
    public Task<ResultatPublication> PublierAsync(Article article, CancellationToken annulation) =>
        EnvoyerAsync(article, "AddFixedPriceItem", annulation);

    private async Task<ResultatPublication> EnvoyerAsync(Article article, string appel, CancellationToken annulation)
    {
        if (AnnonceTrading.Controler(article, reglages) is { } manque)
        {
            throw new EbayException(manque);
        }

        var jeton = await compte.ObtenirJetonAccesAsync(annulation);
        var photos = new List<string>();
        foreach (var chemin in article.Photos.Where(File.Exists).Take(PhotosMax))
        {
            photos.Add(await EnvoyerPhotoAsync(chemin, jeton, annulation));
        }

        using var requete = new HttpRequestMessage(HttpMethod.Post, $"https://{compte.HoteApi}/ws/api.dll")
        {
            Content = new StringContent(AnnonceTrading.Construire(appel, article, reglages, photos), Encoding.UTF8, "text/xml"),
        };
        requete.Headers.Add("X-EBAY-API-CALL-NAME", appel);
        requete.Headers.Add("X-EBAY-API-SITEID", AnnonceTrading.SiteFrance);
        requete.Headers.Add("X-EBAY-API-COMPATIBILITY-LEVEL", AnnonceTrading.NiveauCompatibilite);
        requete.Headers.Add("X-EBAY-API-IAF-TOKEN", jeton);

        using var reponse = await http.SendAsync(requete, annulation);
        var contenu = await reponse.Content.ReadAsStringAsync(annulation);
        if (!reponse.IsSuccessStatusCode)
        {
            journal.LogWarning("eBay a refusé l'appel {Appel} : HTTP {Statut}", appel, (int)reponse.StatusCode);
            throw new EbayException($"eBay n'a pas pu traiter l'annonce (erreur {(int)reponse.StatusCode}).");
        }

        var lecture = AnnonceTrading.LireReponse(contenu);
        if (lecture.Erreurs.Count > 0)
        {
            // Les codes suffisent au journal : les messages reprennent le contenu de l'annonce.
            journal.LogWarning("eBay a refusé l'annonce ({Appel}) : codes {Codes}", appel, string.Join(",", lecture.Codes));
            throw new EbayException("eBay refuse cette annonce : " + string.Join(" ", lecture.Erreurs));
        }

        journal.LogInformation("Annonce eBay acceptée ({Appel}) : {Photos} photo(s), annonce {Numero}", appel, photos.Count, lecture.Resultat.NumeroAnnonce);
        return lecture.Resultat;
    }

    /// <summary>Envoie une photo à eBay et renvoie l'adresse sous laquelle il l'héberge.</summary>
    private async Task<string> EnvoyerPhotoAsync(string chemin, string jeton, CancellationToken annulation)
    {
        var nom = Path.GetFileName(chemin);
        var image = new ByteArrayContent(await File.ReadAllBytesAsync(chemin, annulation));
        image.Headers.ContentType = new MediaTypeHeaderValue(Path.GetExtension(chemin).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg",
        });
        using var corps = new MultipartFormDataContent { { image, "image", nom } };
        using var requete = new HttpRequestMessage(HttpMethod.Post, $"https://{HoteMedia}/commerce/media/v1_beta/image/create_image_from_file")
        {
            Content = corps,
        };
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);

        using var reponse = await http.SendAsync(requete, annulation);
        var contenu = await reponse.Content.ReadAsStringAsync(annulation);
        var code = LireCodeErreur(contenu);
        if (reponse.IsSuccessStatusCode)
        {
            try
            {
                using var document = JsonDocument.Parse(contenu);
                if (document.RootElement.Texte("imageUrl") is { Length: > 0 } adresse)
                {
                    return adresse;
                }
            }
            catch (JsonException)
            {
                // Traité ci-dessous comme une réponse inutilisable.
            }
        }

        journal.LogWarning("eBay a refusé une photo : HTTP {Statut}, erreur {Code}", (int)reponse.StatusCode, code);
        throw new EbayException(code switch
        {
            "190201" => $"eBay refuse la photo « {nom} » : le fichier est trop lourd.",
            "190202" => $"eBay refuse la photo « {nom} » : ses dimensions ne conviennent pas (500 pixels au moins sur le plus grand côté).",
            "190203" => $"eBay refuse la photo « {nom} » : format d'image non accepté.",
            _ when (int)reponse.StatusCode is 401 or 403 => "eBay a refusé l'envoi des photos : reconnectez le compte eBay dans les Réglages.",
            _ => $"eBay n'a pas accepté la photo « {nom} » (erreur {code ?? ((int)reponse.StatusCode).ToString(CultureInfo.InvariantCulture)}).",
        });
    }

    private async Task<List<RegleVenteEbay>> ListerAsync(string chemin, string tableau, string identifiant, string jeton, CancellationToken annulation)
    {
        var adresse = $"https://{compte.HoteApi}/sell/account/v1/{chemin}?marketplace_id={Uri.EscapeDataString(reglages.Ebay.PlaceDeMarche)}";
        using var requete = new HttpRequestMessage(HttpMethod.Get, adresse);
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        using var reponse = await http.SendAsync(requete, annulation);
        var contenu = await reponse.Content.ReadAsStringAsync(annulation);
        if (!reponse.IsSuccessStatusCode)
        {
            var code = LireCodeErreur(contenu);
            journal.LogWarning("eBay a refusé la lecture des règles de vente : HTTP {Statut}, erreur {Code}", (int)reponse.StatusCode, code);
            throw new EbayException((int)reponse.StatusCode == 401
                ? "eBay a refusé la lecture des règles de vente : reconnectez le compte eBay."
                : $"eBay n'a pas donné vos règles de vente (erreur {code ?? ((int)reponse.StatusCode).ToString(CultureInfo.InvariantCulture)}). "
                  + "Si votre compte n'utilise pas encore les règles de vente (livraison, retours, paiement enregistrés une fois pour toutes), activez-les d'abord dans votre compte eBay.");
        }

        var regles = new List<RegleVenteEbay>();
        try
        {
            using var document = JsonDocument.Parse(contenu);
            if (document.RootElement.TryGetProperty(tableau, out var liste) && liste.ValueKind == JsonValueKind.Array)
            {
                foreach (var regle in liste.EnumerateArray())
                {
                    if (regle.Texte(identifiant) is { Length: > 0 } id)
                    {
                        regles.Add(new RegleVenteEbay(id, regle.Texte("name") ?? id));
                    }
                }
            }
        }
        catch (JsonException erreur)
        {
            throw new EbayException("La réponse d'eBay est illisible.", erreur);
        }

        return regles;
    }

    /// <summary>Premier identifiant d'erreur d'une réponse JSON d'eBay : <c>{"errors":[{"errorId":190201}]}</c>.</summary>
    private static string? LireCodeErreur(string contenu)
    {
        try
        {
            using var document = JsonDocument.Parse(contenu);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("errors", out var erreurs)
                && erreurs.ValueKind == JsonValueKind.Array
                && erreurs.GetArrayLength() > 0
                    ? erreurs[0].Nombre("errorId")?.ToString(CultureInfo.InvariantCulture)
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Ce qu'eBay a répondu à une annonce : le résultat, ou les erreurs qui l'empêchent.</summary>
public sealed record LectureTrading(ResultatPublication Resultat, IReadOnlyList<string> Erreurs, IReadOnlyList<string> Codes);

/// <summary>Écriture de l'annonce et lecture de la réponse au format de l'API Trading, séparées des appels réseau pour être testées.</summary>
public static class AnnonceTrading
{
    /// <summary>Identifiant numérique d'eBay France dans l'API Trading.</summary>
    public const string SiteFrance = "71";

    /// <summary>Version du schéma demandée ; les descripteurs d'état des cartes existent depuis bien avant.</summary>
    public const string NiveauCompatibilite = "1423";

    private static readonly XNamespace Espace = "urn:ebay:apis:eBLBaseComponents";

    /// <summary>Identifiants eBay des sociétés de gradation (descripteur 27501) ; les autres partent sous « Other ».</summary>
    private static readonly Dictionary<string, string> Societes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PSA"] = "275010", ["BGS"] = "275013", ["CGC"] = "275015", ["SGC"] = "275016", ["PCA"] = "2750111",
    };

    private const string AutreSociete = "2750123";

    /// <summary>Identifiants eBay des notes de gradation (descripteur 27502).</summary>
    private static readonly Dictionary<string, string> Notes = new()
    {
        ["10"] = "275020", ["9.5"] = "275021", ["9"] = "275022", ["8.5"] = "275023", ["8"] = "275024",
        ["7.5"] = "275025", ["7"] = "275026", ["6.5"] = "275027", ["6"] = "275028", ["5.5"] = "275029",
        ["5"] = "2750210", ["4.5"] = "2750211", ["4"] = "2750212", ["3.5"] = "2750213", ["3"] = "2750214",
        ["2.5"] = "2750215", ["2"] = "2750216", ["1.5"] = "2750217", ["1"] = "2750218",
    };

    /// <summary>Ce qui manque pour envoyer l'annonce, dit à l'utilisateur ; null si tout y est.</summary>
    public static string? Controler(Article article, Reglages reglages)
    {
        var vente = reglages.AnnonceEbay;
        if (reglages.Ebay.PlaceDeMarche != "EBAY_FR")
        {
            return "La mise en vente directe n'est prévue que pour eBay France.";
        }

        if (!ExportEbay.EstExportable(article))
        {
            return "Pour mettre en vente sur eBay, il faut un titre et un prix.";
        }

        if (article.Titre.Trim().Length > 80)
        {
            return "Le titre dépasse 80 caractères, le maximum d'eBay : raccourcissez-le.";
        }

        if (!article.Photos.Any(File.Exists))
        {
            return "eBay demande au moins une photo : ajoutez-en une à la fiche.";
        }

        if (reglages.CategoriePour(article).Length == 0)
        {
            return "Choisissez d'abord la catégorie eBay de cette pièce, dans sa fiche : la catégorie par défaut est celle des cartes.";
        }

        if (vente.RegleLivraison is null || vente.RegleRetours is null || vente.ReglePaiement is null)
        {
            return "Choisissez d'abord vos règles de livraison, de retours et de paiement : Réglages, section « Compte eBay », « Lire mes règles de vente ».";
        }

        if (string.IsNullOrWhiteSpace(vente.Lieu))
        {
            return "Saisissez d'abord le lieu de l'objet dans les Réglages, section « Annonces eBay ».";
        }

        if (EstCarteGradee(article) && !Notes.ContainsKey(NoteNormalisee(article)))
        {
            return $"eBay ne connaît pas la note de gradation « {article.NoteGradation} » : il attend une note de 1 à 10, par demi-point.";
        }

        return null;
    }

    /// <summary>Requête XML de l'appel <paramref name="appel"/> pour cet article, avec ses photos déjà hébergées par eBay.</summary>
    public static string Construire(string appel, Article article, Reglages reglages, IReadOnlyList<string> photos)
    {
        var vente = reglages.AnnonceEbay;
        var piece = article.Jeu.EstPiece();
        var objet = new XElement(Espace + "Item",
            Element("Title", article.Titre.Trim()),
            Element("Description", ExportEbay.DescriptionEbay(article, vente.ModeleDescription)),
            new XElement(Espace + "PrimaryCategory", Element("CategoryID", reglages.CategoriePour(article))),
            Element("StartPrice", (article.PrixRetenu ?? article.PrixConseille)!.Value.ToString("0.00", CultureInfo.InvariantCulture)),
            Element("Quantity", Math.Max(article.Quantite, 1).ToString(CultureInfo.InvariantCulture)),
            Element("Country", "FR"),
            Element("Currency", "EUR"),
            Element("Location", vente.Lieu.Trim()),
            Element("ListingDuration", "GTC"),
            Element("ListingType", "FixedPriceItem"),
            Element("SKU", (piece ? "PIECE-" : "CARTE-") + article.Id.ToString(CultureInfo.InvariantCulture)));

        // Pièce : les états « gradée / non gradée » sont propres aux cartes.
        if (article.Nature == NatureArticle.ProduitScelle)
        {
            objet.Add(Element("ConditionID", "1000"));
        }
        else if (EstCarteGradee(article))
        {
            objet.Add(Element("ConditionID", "2750"));
            var descripteurs = new XElement(Espace + "ConditionDescriptors",
                Descripteur("27501", Societes.GetValueOrDefault(article.SocieteGradation.Trim(), AutreSociete)),
                Descripteur("27502", Notes[NoteNormalisee(article)]));
            if (article.NumeroCertification.Trim() is { Length: > 0 } certificat)
            {
                descripteurs.Add(new XElement(Espace + "ConditionDescriptor",
                    Element("Name", "27503"), Element("AdditionalInfo", certificat.Length > 30 ? certificat[..30] : certificat)));
            }

            objet.Add(descripteurs);
        }
        else if (!piece)
        {
            objet.Add(Element("ConditionID", "4000"));
            objet.Add(new XElement(Espace + "ConditionDescriptors", Descripteur("40001", article.Etat switch
            {
                EtatCarte.Neuf or EtatCarte.QuasiNeuf => "400010",
                EtatCarte.Excellent => "400015",
                EtatCarte.Bon => "400016",
                _ => "400017",
            })));
        }

        var caracteristiques = ExportEbay.Caracteristiques(article).Where(c => c.Valeur.Trim().Length > 0).ToList();
        if (caracteristiques.Count > 0)
        {
            // eBay limite chaque valeur à 65 caractères.
            objet.Add(new XElement(Espace + "ItemSpecifics", caracteristiques.Select(c => new XElement(Espace + "NameValueList",
                Element("Name", c.Nom), Element("Value", c.Valeur.Trim().Length > 65 ? c.Valeur.Trim()[..65] : c.Valeur.Trim())))));
        }

        objet.Add(new XElement(Espace + "PictureDetails", photos.Select(p => Element("PictureURL", p))));
        objet.Add(new XElement(Espace + "SellerProfiles",
            new XElement(Espace + "SellerShippingProfile", Element("ShippingProfileID", vente.RegleLivraison!.Identifiant)),
            new XElement(Espace + "SellerReturnProfile", Element("ReturnProfileID", vente.RegleRetours!.Identifiant)),
            new XElement(Espace + "SellerPaymentProfile", Element("PaymentProfileID", vente.ReglePaiement!.Identifiant))));

        var requete = new XElement(Espace + appel + "Request", Element("ErrorLanguage", "fr_FR"), Element("WarningLevel", "High"), objet);
        return new XDeclaration("1.0", "utf-8", null) + requete.ToString(SaveOptions.DisableFormatting);
    }

    /// <summary>Lit la réponse d'eBay : numéro d'annonce et frais, ou les erreurs dans la langue demandée.</summary>
    public static LectureTrading LireReponse(string xml)
    {
        XElement racine;
        try
        {
            racine = XDocument.Parse(xml).Root ?? throw new XmlException("Document vide.");
        }
        catch (XmlException erreur)
        {
            throw new EbayException("La réponse d'eBay est illisible.", erreur);
        }

        var erreurs = new List<string>();
        var codes = new List<string>();
        var avertissements = new List<string>();
        foreach (var remarque in racine.Elements(Espace + "Errors"))
        {
            var message = (remarque.Element(Espace + "LongMessage") ?? remarque.Element(Espace + "ShortMessage"))?.Value.Trim() ?? "";
            var code = remarque.Element(Espace + "ErrorCode")?.Value ?? "";
            if (remarque.Element(Espace + "SeverityCode")?.Value == "Warning")
            {
                avertissements.Add(message);
            }
            else
            {
                erreurs.Add($"{message} (code {code})");
                codes.Add(code);
            }
        }

        if (racine.Element(Espace + "Ack")?.Value == "Failure" && erreurs.Count == 0)
        {
            erreurs.Add("eBay a refusé l'annonce sans dire pourquoi.");
        }

        // « ListingFee » est le total des frais de mise en vente.
        var frais = racine.Element(Espace + "Fees")?.Elements(Espace + "Fee")
            .Where(f => f.Element(Espace + "Name")?.Value == "ListingFee")
            .Select(f => decimal.TryParse(f.Element(Espace + "Fee")?.Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var montant) ? montant : 0m)
            .FirstOrDefault() ?? 0m;
        var numero = racine.Element(Espace + "ItemID")?.Value.Trim() ?? "";
        return new LectureTrading(new ResultatPublication(numero == "0" ? "" : numero, frais, avertissements), erreurs, codes);
    }

    private static bool EstCarteGradee(Article article) => article.EstGradee() && !article.Jeu.EstPiece() && article.Nature == NatureArticle.Carte;

    /// <summary>« 9,5 » et « 9.50 » deviennent « 9.5 » ; « 10.0 » devient « 10 ».</summary>
    private static string NoteNormalisee(Article article) =>
        decimal.TryParse(article.NoteGradation.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var note)
            ? note.ToString("0.#", CultureInfo.InvariantCulture)
            : article.NoteGradation.Trim();

    private static XElement Element(string nom, string valeur) => new(Espace + nom, valeur);

    private static XElement Descripteur(string nom, string valeur) =>
        new(Espace + "ConditionDescriptor", Element("Name", nom), Element("Value", valeur));
}
