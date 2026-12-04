using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Annonces;

/// <summary>Valeurs à saisir dans le formulaire de vente Vinted.</summary>
/// <param name="Prix">Montant en euros sans symbole, ou vide si aucun prix n'est fixé.</param>
/// <param name="Etat">Libellé d'état à choisir dans la liste de Vinted.</param>
/// <param name="Categorie">Catégorie à chercher dans le formulaire.</param>
public sealed record ChampsVinted(string Titre, string Description, string Prix, string Etat, string Categorie);

/// <summary>Rédige le titre et la description d'une annonce à partir de la carte identifiée.</summary>
public static class GenerateurAnnonce
{
    /// <summary>Longueur maximale d'un titre d'annonce eBay.</summary>
    public const int LongueurMaxTitre = 80;

    private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

    public static string Titre(Article article)
    {
        if (string.IsNullOrWhiteSpace(article.Nom))
        {
            return "";
        }

        if (article.Nature == NatureArticle.ProduitScelle)
        {
            return TitreScelle(article);
        }

        if (article.Jeu.EstPiece())
        {
            return TitrePiece(article);
        }

        var parties = new List<string> { $"Carte {article.Jeu.Nom()} {article.Nom}".Trim() };
        if (!string.IsNullOrWhiteSpace(article.Numero))
        {
            parties.Add(article.Numero);
        }

        // Une première édition vaut souvent plusieurs fois l'édition illimitée : elle se dit tout de suite.
        if (article.PremiereEdition)
        {
            parties.Add("1ère édition");
        }

        // La note d'une carte gradée est ce que l'acheteur cherche en premier : elle n'est jamais retirée.
        var gradation = article.LibelleGradation();
        if (gradation.Length > 0)
        {
            parties.Add(gradation);
        }

        // La version (art alternatif, manga…) change fortement le prix : elle passe avant l'extension.
        if (VersionNotable(article) is { } version)
        {
            // Les précisions entre parenthèses (« motif Iron Man ») restent dans la description : dans
            // le titre, elles prendraient la place de la collection.
            parties.Add(VersionCourte(version));
        }

        // Un tirage limité est un critère de recherche majeur : « /100 », comme l'écrivent les annonces.
        var tirage = Tirage.TailleTirage(article.Numerotation);
        if (tirage.Length > 0)
        {
            parties.Add($"{article.Numerotation.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(article.Extension))
        {
            parties.Add(article.Extension);
        }

        parties.Add(article.Langue);

        // Carte gradée : la note tient lieu d'état.
        if (gradation.Length == 0)
        {
            parties.Add(EtatCourt(article.Etat));
        }

        // Les éléments les moins utiles à la recherche sont retirés en premier si le titre est trop long.
        var gardes = gradation.Length > 0 ? 3 : 1;
        var titre = string.Join(" - ", parties);

        // « Carte Topps » fait doublon avec une collection qui porte déjà ce nom (« Topps Chrome Marvel
        // 2025 ») : au moment où la collection serait la prochaine retirée, on retire plutôt ce doublon.
        var collection = string.IsNullOrWhiteSpace(article.Extension) ? -1 : parties.IndexOf(article.Extension);
        var doublon = collection > 0 && article.Extension.Contains(article.Jeu.Nom(), StringComparison.OrdinalIgnoreCase);
        while (titre.Length > LongueurMaxTitre && parties.Count > gardes)
        {
            if (doublon && parties.Count - 1 == collection)
            {
                parties[0] = article.Nom.Trim();
                doublon = false;
            }
            else
            {
                parties.RemoveAt(parties.Count - 1);
            }

            titre = string.Join(" - ", parties);
        }

        if (titre.Length <= LongueurMaxTitre)
        {
            return titre;
        }

        // Encore trop long : on coupe le nom, jamais la note d'une carte gradée.
        if (gradation.Length > 0)
        {
            var fin = " - " + gradation;
            var debut = string.Join(" - ", parties.Where(p => p != gradation));
            return debut[..Math.Min(debut.Length, LongueurMaxTitre - fin.Length)].TrimEnd() + fin;
        }

        return titre[..LongueurMaxTitre].TrimEnd();
    }

    public static string Description(Article article)
    {
        if (string.IsNullOrWhiteSpace(article.Nom))
        {
            return "";
        }

        if (article.Nature == NatureArticle.ProduitScelle)
        {
            return DescriptionScelle(article);
        }

        if (article.Jeu.EstPiece())
        {
            return DescriptionPiece(article);
        }

        var texte = new StringBuilder();
        texte.AppendLine($"Carte {article.Jeu.Nom()} à l'unité : {article.Nom}");
        texte.AppendLine();
        if (!string.IsNullOrWhiteSpace(article.Extension))
        {
            texte.AppendLine($"Extension : {article.Extension}");
        }

        if (!string.IsNullOrWhiteSpace(article.Numero))
        {
            texte.AppendLine($"Numéro : {article.Numero}");
        }

        if (VersionNotable(article) is { } version)
        {
            texte.AppendLine($"Version : {version}");
        }

        if (article.PremiereEdition)
        {
            texte.AppendLine("Édition : première édition (tampon « Édition 1 »)");
        }

        if (!string.IsNullOrWhiteSpace(article.Numerotation))
        {
            var taille = Tirage.TailleTirage(article.Numerotation);
            texte.AppendLine(taille.Length > 0
                ? $"Numérotation : {article.Numerotation.Trim()} (tirage limité à {taille} exemplaires)"
                : $"Numérotation : {article.Numerotation.Trim()}");
        }

        texte.AppendLine($"Langue : {article.Langue}");
        if (article.Quantite > 1)
        {
            texte.AppendLine($"Quantité disponible : {article.Quantite} exemplaires identiques");
        }

        if (article.EstGradee())
        {
            texte.AppendLine($"Carte gradée : {article.LibelleGradation()}");
            if (!string.IsNullOrWhiteSpace(article.NumeroCertification))
            {
                texte.AppendLine($"Numéro de certificat : {article.NumeroCertification.Trim()} (vérifiable sur le site de {article.SocieteGradation.Trim()})");
            }

            texte.AppendLine();
            texte.AppendLine("Les photos montrent la carte vendue, dans son boîtier scellé.");
            texte.Append("Envoi soigné, boîtier protégé contre les chocs.");
            return texte.ToString();
        }

        texte.AppendLine($"État : {article.Etat.Nom()}");
        texte.AppendLine();
        texte.AppendLine("Les photos montrent la carte vendue : merci de les consulter pour juger de son état.");
        texte.Append("Envoi soigné sous pochette et protection rigide.");
        return texte.ToString();
    }

    /// <summary>Champs du formulaire de vente Vinted, un par zone de saisie.</summary>
    public static ChampsVinted ChampsVinted(Article article)
    {
        var prix = article.PrixRetenu ?? article.PrixConseille;
        return new ChampsVinted(
            article.Titre,
            article.Description,
            // Sans symbole : le champ de prix de Vinted n'attend que le montant.
            prix is { } montant ? montant.ToString("0.00", Francais) : "",
            article.Nature == NatureArticle.ProduitScelle ? "Neuf avec étiquette" : EtatVinted(article.Etat),
            article.Jeu.EstPiece() ? "Pièces de monnaie" : "Cartes à collectionner");
    }

    /// <summary>Fiche Vinted complète en un seul texte, pour la garder ou la coller ailleurs.</summary>
    public static string FicheVinted(Article article)
    {
        var champs = ChampsVinted(article);
        var texte = new StringBuilder();
        texte.AppendLine("TITRE");
        texte.AppendLine(champs.Titre);
        texte.AppendLine();
        texte.AppendLine("DESCRIPTION");
        texte.AppendLine(champs.Description);
        texte.AppendLine();
        texte.AppendLine("CATÉGORIE");
        texte.AppendLine(champs.Categorie);
        texte.AppendLine();
        texte.AppendLine("ÉTAT");
        texte.AppendLine(champs.Etat);
        texte.AppendLine();
        texte.AppendLine("PRIX");
        texte.Append(champs.Prix.Length > 0 ? champs.Prix + " €" : "à définir");
        return texte.ToString();
    }

    /// <summary>« Pokémon 151 Elite Trainer Box - Anglais - Neuf scellé » : le jeu d'abord, souvent absent du nom Cardmarket.</summary>
    private static string TitreScelle(Article article)
    {
        var nom = article.Nom.Trim();
        var debut = nom.Contains(article.Jeu.Nom(), StringComparison.OrdinalIgnoreCase) ? nom : $"{article.Jeu.Nom()} {nom}";
        var parties = new List<string> { debut, article.Langue, "Neuf scellé" };
        var titre = string.Join(" - ", parties);
        while (titre.Length > LongueurMaxTitre && parties.Count > 1)
        {
            parties.RemoveAt(1);
            titre = string.Join(" - ", parties);
        }

        return titre.Length > LongueurMaxTitre ? titre[..LongueurMaxTitre].TrimEnd() : titre;
    }

    private static string DescriptionScelle(Article article)
    {
        var texte = new StringBuilder();
        texte.AppendLine($"Produit {article.Jeu.Nom()} neuf et scellé : {article.Nom.Trim()}");
        texte.AppendLine();
        if (!string.IsNullOrWhiteSpace(article.Extension))
        {
            texte.AppendLine($"Type : {article.Extension.Trim()}");
        }

        texte.AppendLine($"Langue : {article.Langue}");
        texte.AppendLine("État : neuf, jamais ouvert, sous emballage d'origine");
        if (article.Quantite > 1)
        {
            texte.AppendLine($"Quantité disponible : {article.Quantite}");
        }

        texte.AppendLine();
        texte.AppendLine("Les photos montrent le produit vendu.");
        texte.Append("Envoi soigné, protégé contre les chocs.");
        return texte.ToString();
    }

    /// <summary>
    /// « Pièce 10 francs Génie de la Bastille - 1988 - BE - France - SUP ». Le nom et l'année ne sont
    /// jamais retirés, la note d'une pièce gradée non plus ; le pays puis l'état partent d'abord.
    /// </summary>
    private static string TitrePiece(Article article)
    {
        var nom = article.Nom.Trim();
        var parties = new List<string> { nom.StartsWith("Pièce", StringComparison.OrdinalIgnoreCase) ? nom : $"Pièce {nom}" };
        if (!string.IsNullOrWhiteSpace(article.Numero))
        {
            parties.Add(article.Numero.Trim());
        }

        var gradation = article.LibelleGradation();
        if (gradation.Length > 0)
        {
            parties.Add(gradation);
        }

        // Facultatifs, dans l'ordre d'affichage ; une pièce gradée a sa note pour état.
        var qualite = VersionNotable(article) is { } version ? VersionCourte(version) : "";
        var pays = article.Extension.Trim();
        var etat = gradation.Length == 0 ? article.Etat.AbregePiece() : "";
        string Assembler() => string.Join(" - ", parties.Concat(new[] { qualite, pays, etat }.Where(p => p.Length > 0)));

        // Trop long : le pays part d'abord (souvent déjà dit par le nom : « euros », « francs »), puis l'état, puis la qualité.
        var titre = Assembler();
        if (titre.Length > LongueurMaxTitre)
        {
            pays = "";
            titre = Assembler();
        }

        if (titre.Length > LongueurMaxTitre)
        {
            etat = "";
            titre = Assembler();
        }

        if (titre.Length > LongueurMaxTitre)
        {
            qualite = "";
            titre = Assembler();
        }

        if (titre.Length <= LongueurMaxTitre)
        {
            return titre;
        }

        // Encore trop long : on coupe le nom, jamais la note d'une pièce gradée.
        var fin = gradation.Length > 0 ? " - " + gradation : "";
        var debut = string.Join(" - ", parties.Where(p => p != gradation));
        return debut[..Math.Min(debut.Length, LongueurMaxTitre - fin.Length)].TrimEnd() + fin;
    }

    private static string DescriptionPiece(Article article)
    {
        var texte = new StringBuilder();
        texte.AppendLine($"Pièce de monnaie : {article.Nom.Trim()}");
        texte.AppendLine();
        if (!string.IsNullOrWhiteSpace(article.Extension))
        {
            texte.AppendLine($"Pays : {article.Extension.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(article.Numero))
        {
            texte.AppendLine($"Année : {article.Numero.Trim()}");
        }

        if (VersionNotable(article) is { } qualite)
        {
            texte.AppendLine($"Qualité de frappe : {qualite.Trim() switch
            {
                "BE" => "BE (belle épreuve)",
                "BU" => "BU (brillant universel)",
                var autre => autre,
            }}");
        }

        if (article.Quantite > 1)
        {
            texte.AppendLine($"Quantité disponible : {article.Quantite} exemplaires identiques");
        }

        if (article.EstGradee())
        {
            texte.AppendLine($"Pièce gradée : {article.LibelleGradation()}");
            if (!string.IsNullOrWhiteSpace(article.NumeroCertification))
            {
                texte.AppendLine($"Numéro de certificat : {article.NumeroCertification.Trim()} (vérifiable sur le site de {article.SocieteGradation.Trim()})");
            }

            texte.AppendLine();
            texte.AppendLine("Les photos montrent la pièce vendue, dans son boîtier scellé.");
            texte.Append("Envoi soigné, boîtier protégé contre les chocs.");
            return texte.ToString();
        }

        texte.AppendLine($"État : {article.Etat.NomPiece()}");
        texte.AppendLine();
        texte.AppendLine("Les photos montrent la pièce vendue, avers et revers : merci de les consulter pour juger de son état.");
        texte.Append("Envoi soigné, pièce protégée sous capsule ou étui.");
        return texte.ToString();
    }

    /// <summary>Version sans ses précisions entre parenthèses : « Red Refractor (motif Iron Man) » donne « Red Refractor ».</summary>
    public static string VersionCourte(string version) =>
        Regex.Replace(version, @"\s*\([^)]*\)", "").Trim() is { Length: > 0 } courte ? courte : version.Trim();

    /// <summary>Version à mentionner dans l'annonce ; rien pour la version normale.</summary>
    private static string? VersionNotable(Article article) =>
        string.IsNullOrWhiteSpace(article.Version) || article.Version == "Normale" ? null : article.Version;

    private static string EtatCourt(EtatCarte etat) => etat switch
    {
        EtatCarte.Neuf => "Mint",
        EtatCarte.QuasiNeuf => "Near Mint",
        EtatCarte.Excellent => "Excellent",
        EtatCarte.Bon => "Bon état",
        EtatCarte.Joue => "Joué",
        EtatCarte.Abime => "Abîmé",
        _ => etat.ToString(),
    };

    private static string EtatVinted(EtatCarte etat) => etat switch
    {
        EtatCarte.Neuf => "Neuf sans étiquette",
        EtatCarte.QuasiNeuf or EtatCarte.Excellent => "Très bon état",
        EtatCarte.Bon => "Bon état",
        _ => "Satisfaisant",
    };
}
