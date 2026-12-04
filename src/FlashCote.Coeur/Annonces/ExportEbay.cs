using System.Globalization;
using System.Text;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;

namespace FlashCote.Coeur.Annonces;

/// <summary>
/// Fichier CSV de brouillons d'annonces pour eBay (Seller Hub, onglet Rapports, « Importer »).
/// Les brouillons sont créés sans photo : les photos locales s'ajoutent ensuite dans eBay.
/// </summary>
public static class ExportEbay
{
    /// <summary>État eBay « non gradée » des cartes à collectionner.</summary>
    private const string EtatNonGradee = "4000";

    /// <summary>État eBay « gradée » ; la société et la note figurent dans le titre et la description.</summary>
    private const string EtatGradee = "2750";

    /// <summary>État eBay « neuf », pour un produit scellé.</summary>
    private const string EtatNeuf = "1000";

    private static readonly string[] Colonnes =
    [
        "Action(SiteID=France|Country=FR|Currency=EUR|Version=1193|CC=UTF-8)",
        "Custom label (SKU)",
        "Category ID",
        "Title",
        "UPC",
        "Price",
        "Quantity",
        "Item photo URL",
        "Condition ID",
        "Description",
        "Format",

        // Caractéristiques de l'objet et conditions de vente : colonnes acceptées par l'import de
        // brouillons, éprouvées sur le vrai eBay le 01/12/2026. « Jeu » est obligatoire pour publier.
        "C:Jeu",
        "C:Nom de la carte",
        "C:Numéro de carte",
        "C:Set",
        "C:Langue",
        "C:État de la carte",
        "C:Caractéristiques",
        "Location",
        "ReturnsAcceptedOption",
        "DispatchTimeMax",
    ];

    /// <summary>Génère le CSV des articles qui ont un titre et un prix ; les autres sont ignorés.</summary>
    /// <param name="categorie">Catégorie eBay des cartes et des produits scellés.</param>
    /// <param name="categoriePieces">Catégorie eBay des pièces ; vide, les pièces ne sont pas exportées.</param>
    /// <param name="vente">Lieu, retours et délai d'expédition du vendeur ; null pour les valeurs par défaut.</param>
    public static string Generer(IEnumerable<Article> articles, string categorie, string categoriePieces = "", ReglagesAnnonceEbay? vente = null) =>
        Generer(articles, a => a.Jeu.EstPiece() ? categoriePieces : categorie, vente);

    /// <summary>Génère le CSV des articles qui ont un titre, un prix et une catégorie ; les autres sont ignorés.</summary>
    /// <param name="categorie">Catégorie eBay de chaque article ; vide, l'article n'est pas exporté.</param>
    /// <param name="vente">Lieu, retours et délai d'expédition du vendeur ; null pour les valeurs par défaut.</param>
    public static string Generer(IEnumerable<Article> articles, Func<Article, string> categorie, ReglagesAnnonceEbay? vente = null)
    {
        // Sans réglages fournis : description en texte simple, sans modèle.
        vente ??= new ReglagesAnnonceEbay { ModeleDescription = "" };
        articles = articles.Where(a => categorie(a).Trim().Length > 0);
        var csv = new StringBuilder();
        csv.AppendLine(Ligne(["#INFO", "Version=0.0.2", "Template= eBay-draft-listings-template_FR"]));
        csv.AppendLine(Ligne(Colonnes));
        foreach (var article in articles.Where(EstExportable))
        {
            csv.AppendLine(Ligne(
            [
                "Draft",
                (article.Jeu.EstPiece() ? "PIECE-" : "CARTE-") + article.Id.ToString(CultureInfo.InvariantCulture),
                categorie(article).Trim(),
                article.Titre,
                "",
                (article.PrixRetenu ?? article.PrixConseille)!.Value.ToString("0.00", CultureInfo.InvariantCulture),
                Math.Max(article.Quantite, 1).ToString(CultureInfo.InvariantCulture),
                "",
                // Pièce : les états « gradée / non gradée » sont propres aux cartes ; l'état numismatique
                // (TTB, SUP…) est dans le titre et la description.
                article.Jeu.EstPiece() ? "" : article.Nature == NatureArticle.ProduitScelle ? EtatNeuf : article.EstGradee() ? EtatGradee : EtatNonGradee,
                DescriptionEbay(article, vente.ModeleDescription),
                "FixedPrice",
                JeuEbay(article.Jeu),
                EstCarteDeJeu(article) ? article.Nom : "",
                EstCarteDeJeu(article) ? article.Numero : "",
                JeuEbay(article.Jeu).Length > 0 ? article.Extension : "",
                JeuEbay(article.Jeu).Length > 0 ? LangueEbay(article.Langue) : "",
                EstCarteDeJeu(article) && !article.EstGradee() ? EtatCarteEbay(article.Etat) : "",
                EstCarteDeJeu(article) ? CaracteristiqueEbay(article) : "",
                vente.Lieu.Trim(),
                vente.RetoursAcceptes ? "ReturnsAccepted" : "ReturnsNotAccepted",
                Math.Max(vente.DelaiExpeditionJours, 0).ToString(CultureInfo.InvariantCulture),
            ]));
        }

        return csv.ToString();
    }

    /// <summary>
    /// Valeur de la caractéristique « Jeu » d'eBay France pour les jeux de cartes à collectionner ;
    /// vide pour les autres articles (cartes de sport, pièces), dont la catégorie a d'autres caractéristiques.
    /// </summary>
    public static string JeuEbay(Jeu jeu) => jeu switch
    {
        Jeu.Pokemon => "Pokémon JCC",
        Jeu.OnePiece => "One Piece (JCC)",
        _ => "",
    };

    /// <summary>Langue telle qu'eBay France la nomme ; une langue inconnue est transmise telle quelle.</summary>
    public static string LangueEbay(string langue) => langue switch
    {
        "Italien" => "Italienne",
        "Espagnol" => "Espagnole",
        _ => langue,
    };

    /// <summary>État d'une carte non gradée dans l'échelle à cinq niveaux d'eBay France.</summary>
    public static string EtatCarteEbay(EtatCarte etat) => etat switch
    {
        EtatCarte.Neuf or EtatCarte.QuasiNeuf => "Presque Neuf",
        EtatCarte.Excellent => "Lightly Played/Excellent (légers défauts)",
        EtatCarte.Bon => "Moderately Played/Very Good (état moyen)",
        EtatCarte.Joue => "Heavily Played/Poor (très abîmée)",
        _ => "Endommagé",
    };

    /// <summary>
    /// Description telle qu'elle part vers eBay : le modèle HTML du vendeur rempli pour cet article,
    /// sur une seule ligne ; sans modèle, le texte de la fiche avec ses retours à la ligne.
    /// </summary>
    public static string DescriptionEbay(Article article, string modele) =>
        string.IsNullOrWhiteSpace(modele)
            ? article.Description.ReplaceLineEndings("<br>")
            : string.Join(' ', ModeleDescription.Appliquer(modele, article).ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>
    /// Caractéristiques de l'objet sous leur nom eBay France, dans l'ordre des colonnes « C: » du
    /// fichier ; une valeur vide signifie « sans objet » pour cet article. L'état de la carte n'y est
    /// pas : la mise en vente directe le transmet autrement.
    /// </summary>
    public static IReadOnlyList<(string Nom, string Valeur)> Caracteristiques(Article article) =>
    [
        ("Jeu", JeuEbay(article.Jeu)),
        ("Nom de la carte", EstCarteDeJeu(article) ? article.Nom : ""),
        ("Numéro de carte", EstCarteDeJeu(article) ? article.Numero : ""),
        ("Set", JeuEbay(article.Jeu).Length > 0 ? article.Extension : ""),
        ("Langue", JeuEbay(article.Jeu).Length > 0 ? LangueEbay(article.Langue) : ""),
        ("Caractéristiques", EstCarteDeJeu(article) ? CaracteristiqueEbay(article) : ""),
    ];

    /// <summary>Une seule valeur : la façon d'en écrire plusieurs dans un brouillon n'a pas été éprouvée.</summary>
    private static string CaracteristiqueEbay(Article article) =>
        article.PremiereEdition ? "Première édition" : article.Numerotation.Trim().Length > 0 ? "Numéro de série" : "";

    private static bool EstCarteDeJeu(Article article) =>
        JeuEbay(article.Jeu).Length > 0 && article.Nature == NatureArticle.Carte;

    public static bool EstExportable(Article article) =>
        !string.IsNullOrWhiteSpace(article.Titre) && (article.PrixRetenu ?? article.PrixConseille) is > 0;

    private static string Ligne(IEnumerable<string> valeurs) => string.Join(',', valeurs.Select(Echapper));

    private static string Echapper(string valeur) =>
        valeur.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? "\"" + valeur.Replace("\"", "\"\"") + "\"" : valeur;
}
