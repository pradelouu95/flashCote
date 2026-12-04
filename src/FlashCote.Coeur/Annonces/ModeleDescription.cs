using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Annonces;

/// <summary>
/// Modèle HTML de la description d'une annonce eBay : une mise en page écrite une fois par le
/// vendeur, où des champs entre accolades sont remplacés par les valeurs de chaque article. La zone
/// <c>{description}</c> reçoit le texte de description de la fiche, mis en forme.
/// </summary>
public static partial class ModeleDescription
{
    /// <summary>Modèle proposé au départ : le titre, puis la description de l'objet.</summary>
    public const string ParDefaut = """
        <div style="font-family:Arial,Helvetica,sans-serif;max-width:760px;margin:0 auto;color:#222222;font-size:15px;line-height:1.5">
          <h2 style="font-size:22px;border-bottom:2px solid #1f6feb;padding-bottom:8px">{titre}</h2>
          {description}
        </div>
        """;

    /// <summary>Champs utilisables dans un modèle, avec ce qu'ils deviennent.</summary>
    public static readonly IReadOnlyList<(string Champ, string Role)> Champs =
    [
        ("{description}", "la description de la fiche, mise en forme : c'est la zone réservée à l'objet"),
        ("{titre}", "le titre de l'annonce"),
        ("{jeu}", "Pokémon, One Piece, Topps…"),
        ("{nom}", "le nom de la carte ou de l'objet"),
        ("{numero}", "le numéro de la carte, ou l'année d'une pièce"),
        ("{extension}", "la série ou la collection, ou le pays d'une pièce"),
        ("{version}", "la version (art alternatif, parallèle…), vide pour la version normale"),
        ("{langue}", "la langue de la carte"),
        ("{etat}", "l'état, ou la note d'un article gradé"),
        ("{quantite}", "le nombre d'exemplaires"),
        ("{prix}", "le prix, par exemple 12,50 €"),
    ];

    private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>
    /// Remplit le modèle pour cet article. Les valeurs sont protégées pour le HTML ; un champ inconnu
    /// est laissé tel quel, pour qu'une faute de frappe se voie dans l'aperçu.
    /// </summary>
    public static string Appliquer(string modele, Article article)
    {
        var prix = article.PrixRetenu ?? article.PrixConseille;
        var valeurs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["description"] = DescriptionHtml(article.Description),
            ["titre"] = Proteger(article.Titre),
            ["jeu"] = Proteger(article.Jeu.Nom()),
            ["nom"] = Proteger(article.Nom),
            ["numero"] = Proteger(article.Numero),
            ["extension"] = Proteger(article.Extension),
            ["version"] = Proteger(article.Version == "Normale" ? "" : article.Version),
            ["langue"] = Proteger(article.Jeu.EstPiece() ? "" : article.Langue),
            ["etat"] = Proteger(Etat(article)),
            ["quantite"] = Math.Max(article.Quantite, 1).ToString(CultureInfo.InvariantCulture),
            ["prix"] = prix is { } montant ? Proteger(montant.ToString("0.00", Francais) + " €") : "",
        };
        return Champ().Replace(modele, champ => valeurs.TryGetValue(champ.Groups[1].Value, out var valeur) ? valeur : champ.Value);
    }

    /// <summary>
    /// Met en forme le texte de description : les lignes « Libellé : valeur » qui se suivent
    /// deviennent un tableau, les autres des paragraphes. Le texte reste celui de la fiche, retouches
    /// de l'utilisateur comprises.
    /// </summary>
    public static string DescriptionHtml(string texte)
    {
        var html = new StringBuilder();
        var paragraphe = new List<string>();
        var tableau = new List<(string Libelle, string Valeur)>();

        void FermerParagraphe()
        {
            if (paragraphe.Count > 0)
            {
                html.Append("<p style=\"margin:0 0 12px 0\">").Append(string.Join("<br>", paragraphe)).Append("</p>");
                paragraphe.Clear();
            }
        }

        void FermerTableau()
        {

            if (tableau.Count > 0)
            {
                html.Append("<table style=\"border-collapse:collapse;margin:0 0 12px 0\">");
                foreach (var (libelle, valeur) in tableau)
                {
                    html.Append("<tr><td style=\"padding:4px 16px 4px 0;font-weight:bold;vertical-align:top\">").Append(libelle)
                        .Append("</td><td style=\"padding:4px 0\">").Append(valeur).Append("</td></tr>");
                }

                html.Append("</table>");
                tableau.Clear();
            }
        }

        // Une ligne isolée avec deux-points est une phrase (« Carte Pokémon à l'unité : Dracaufeu »),
        // pas un champ : il en faut au moins deux de suite pour faire un tableau.
        var lignes = texte.ReplaceLineEndings("\n").Split('\n').Select(l => l.Trim()).ToList();
        var champs = lignes.Select(l => LigneDeChamp().Match(l)).ToList();
        for (var rang = 0; rang < lignes.Count; rang++)
        {
            var voisin = (rang > 0 && champs[rang - 1].Success) || (rang + 1 < lignes.Count && champs[rang + 1].Success);
            if (lignes[rang].Length == 0)
            {
                FermerParagraphe();
                FermerTableau();
            }
            else if (champs[rang].Success && voisin)
            {
                FermerParagraphe();
                tableau.Add((Proteger(champs[rang].Groups[1].Value), Proteger(champs[rang].Groups[2].Value)));
            }
            else
            {
                FermerTableau();
                paragraphe.Add(Proteger(lignes[rang]));
            }
        }

        FermerParagraphe();
        FermerTableau();
        return html.ToString();
    }

    private static string Etat(Article article) =>
        article.EstGradee() ? article.LibelleGradation()
        : article.Nature == NatureArticle.ProduitScelle ? "Neuf, scellé"
        : article.Jeu.EstPiece() ? article.Etat.NomPiece()
        : article.Etat.Nom();

    /// <summary>
    /// Neutralise les seuls caractères qui ont un sens en HTML. Les lettres accentuées restent
    /// telles quelles : le fichier d'export est en UTF-8.
    /// </summary>
    private static string Proteger(string valeur) => valeur.Trim()
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;")
        .Replace("'", "&#39;");

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Champ();

    /// <summary>« Extension : Écarlate et Violet 151 » : un libellé court, deux-points, une valeur.</summary>
    [GeneratedRegex(@"^([^:]{1,40}) : (.+)$")]
    private static partial Regex LigneDeChamp();
}
