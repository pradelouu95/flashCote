namespace FlashCote.Coeur.Modele;

public enum Jeu
{
    Pokemon = 0,
    OnePiece = 1,
    Topps = 2,

    /// <summary>Pièces de monnaie : pas des cartes, mais vendues de la même façon.</summary>
    Numismatique = 3,
}

/// <summary>
/// État de l'article. Pour une pièce, les mêmes valeurs suivent l'échelle numismatique française :
/// Neuf = FDC, Quasi neuf = SPL, Excellent = SUP, Bon = TTB, Joué = TB, Abîmé = B.
/// </summary>
public enum EtatCarte
{
    Neuf = 0,
    QuasiNeuf = 1,
    Excellent = 2,
    Bon = 3,
    Joue = 4,
    Abime = 5,
}

public enum SourceCote
{
    Cardmarket = 0,
    Tcgplayer = 1,
    Ebay = 2,
}

public enum NatureArticle
{
    /// <summary>Carte à l'unité.</summary>
    Carte = 0,

    /// <summary>Produit neuf sous emballage d'origine : booster, display, ETB, coffret, tin, deck…</summary>
    ProduitScelle = 1,
}

public enum StatutArticle
{
    Brouillon = 0,

    /// <summary>Ancienne étape de validation manuelle, supprimée : traitée comme un brouillon.</summary>
    Valide = 1,

    /// <summary>Déjà incluse dans un export eBay : elle n'y sera pas remise sans action de l'utilisateur.</summary>
    Exportee = 2,
}

/// <summary>Une carte à vendre, avec ses cotes, son prix et le texte de son annonce.</summary>
public sealed class Article
{
    public int Id { get; set; }
    public Jeu Jeu { get; set; }
    public NatureArticle Nature { get; set; }

    /// <summary>Nombre d'exemplaires identiques à vendre ; 1 le plus souvent.</summary>
    public int Quantite { get; set; } = 1;

    /// <summary>Dossier de rangement choisi par l'utilisateur ; null si la carte n'est pas rangée.</summary>
    public int? DossierId { get; set; }

    /// <summary>Identifiant de la carte dans le catalogue du jeu ; vide tant qu'elle n'est pas identifiée.</summary>
    public string IdentifiantCarte { get; set; } = "";

    public string Nom { get; set; } = "";
    public string Numero { get; set; } = "";
    public string Extension { get; set; } = "";

    /// <summary>
    /// Version possédée quand la carte en a plusieurs (art alternatif, manga…), ou parallèle d'une
    /// carte Topps (« Gold Refractor ») ; vide sinon.
    /// </summary>
    public string Version { get; set; } = "";

    /// <summary>Numérotation d'un tirage limité, telle qu'imprimée : « 040/100 », « 1/1 » ; vide sinon.</summary>
    public string Numerotation { get; set; } = "";

    /// <summary>Carte de première édition (tampon « Édition 1 » / « 1st Edition » des cartes Wizards).</summary>
    public bool PremiereEdition { get; set; }

    public string Langue { get; set; } = "Français";
    public EtatCarte Etat { get; set; } = EtatCarte.QuasiNeuf;

    /// <summary>Société qui a gradé la carte (PSA, BGS…) ; vide pour une carte non gradée.</summary>
    public string SocieteGradation { get; set; } = "";

    /// <summary>Note imprimée sur l'étiquette, telle quelle : « 10 », « 9.5 ».</summary>
    public string NoteGradation { get; set; } = "";

    /// <summary>Numéro de certificat de l'étiquette, qui permet à l'acheteur de vérifier la carte.</summary>
    public string NumeroCertification { get; set; } = "";
    public string? UrlImage { get; set; }

    /// <summary>Chemins locaux des photos prises par le vendeur.</summary>
    public List<string> Photos { get; set; } = [];

    public List<Cote> Cotes { get; set; } = [];
    public decimal? PrixConseille { get; set; }
    public decimal? PrixRetenu { get; set; }
    public bool AVerifier { get; set; }

    /// <summary>
    /// Ce qui reste à contrôler après une création automatique (lecture hésitante, version incertaine…) ;
    /// vide quand il n'y a rien à signaler ou que l'utilisateur a relu la carte.
    /// </summary>
    public string Remarque { get; set; } = "";

    public string Titre { get; set; } = "";
    public string Description { get; set; } = "";

    /// <summary>Identifiant de la catégorie eBay choisie pour cet article ; vide pour la catégorie par défaut des Réglages.</summary>
    public string CategorieEbay { get; set; } = "";

    /// <summary>Chemin de cette catégorie, pour l'afficher : « Monnaies > Pièces euro > France ».</summary>
    public string CategorieEbayNom { get; set; } = "";

    public StatutArticle Statut { get; set; }
    public DateTime CreeLeUtc { get; set; }
    public DateTime ModifieLeUtc { get; set; }
}

/// <summary>Dossier créé par l'utilisateur pour ranger ses cartes, propre à un type de carte.</summary>
public sealed class Dossier
{
    public int Id { get; set; }
    public Jeu Jeu { get; set; }
    public string Nom { get; set; } = "";
    public DateTime CreeLeUtc { get; set; }
}

/// <summary>Prix relevé sur une place de marché pour une variante de la carte.</summary>
public sealed class Cote
{
    public int Id { get; set; }
    public int ArticleId { get; set; }
    public SourceCote Source { get; set; }

    /// <summary>Variante concernée, telle que la source la décrit.</summary>
    public string Libelle { get; set; } = "";

    /// <summary>Code ISO de la devise : EUR ou USD.</summary>
    public string Devise { get; set; } = "EUR";

    /// <summary>Prix de marché : tendance Cardmarket ou « market price » TCGplayer.</summary>
    public decimal? PrixMarche { get; set; }

    public decimal? PrixBas { get; set; }
    public DateTime? MiseAJourUtc { get; set; }

    /// <summary>Vrai si cette cote correspond à la carte possédée et entre dans le calcul du prix.</summary>
    public bool Retenue { get; set; }

    /// <summary>
    /// Version de la carte à laquelle cette cote se rapporte, quand la carte existe sous plusieurs
    /// illustrations pour un même numéro. Null si la source ne permet pas de le savoir.
    /// </summary>
    public string? CleVersion { get; set; }

    public string? LibelleVersion { get; set; }

    /// <summary>Image de la version, pour la comparer à la carte possédée.</summary>
    public string? UrlImageVersion { get; set; }

    /// <summary>Série dans laquelle cette version est parue, quand elle diffère d'une version à l'autre.</summary>
    public string? ExtensionVersion { get; set; }
}

/// <summary>Cartes gradées : sociétés connues et libellés.</summary>
public static class Gradation
{
    /// <summary>Sociétés proposées à la saisie ; une autre lue par l'IA est gardée telle quelle.</summary>
    public static readonly string[] Societes = ["PSA", "BGS", "CGC", "PCA", "SGC", "Collect Aura", "PCGS", "NGC"];

    public static bool EstGradee(this Article article) => !string.IsNullOrWhiteSpace(article.SocieteGradation);

    /// <summary>« PSA 10 » ; vide pour une carte non gradée.</summary>
    public static string LibelleGradation(this Article article) =>
        article.EstGradee() ? $"{article.SocieteGradation.Trim()} {article.NoteGradation.Trim()}".Trim() : "";

    /// <summary>Ramène un nom de société lu sur une étiquette à son nom usuel : « Beckett » devient « BGS ».</summary>
    public static string NormaliserSociete(string? lue)
    {
        var texte = (lue ?? "").Trim();
        var minuscules = texte.ToLowerInvariant();
        return minuscules switch
        {
            "" => "",
            _ when minuscules.Contains("pcgs") => "PCGS",
            _ when minuscules.Contains("ngc") => "NGC",
            _ when minuscules.Contains("psa") => "PSA",
            _ when minuscules.Contains("beckett") || minuscules.Contains("bgs") => "BGS",
            _ when minuscules.Contains("cgc") => "CGC",
            _ when minuscules.Contains("pca") => "PCA",
            _ when minuscules.Contains("sgc") => "SGC",
            _ when minuscules.Contains("aura") => "Collect Aura",
            _ => texte,
        };
    }
}

/// <summary>Éditions des cartes Pokémon anciennes, telles que les cotes TCGplayer les nomment.</summary>
public static class Editions
{
    public const string PremiereHolo = "Première édition holo";
    public const string Premiere = "Première édition";
    public const string IllimiteeHolo = "Édition illimitée holo";
    public const string Illimitee = "Édition illimitée";

    public static bool EstPremiereEdition(string libelle) => libelle.StartsWith(Premiere, StringComparison.Ordinal);

    public static bool EstIllimitee(string libelle) => libelle.StartsWith(Illimitee, StringComparison.Ordinal);

    /// <summary>La même variante dans l'autre édition : « Première édition holo » donne « Édition illimitée holo ».</summary>
    public static string? Equivalent(string libelle, bool premiereEdition) => libelle switch
    {
        PremiereHolo or IllimiteeHolo => premiereEdition ? PremiereHolo : IllimiteeHolo,
        Premiere or Illimitee => premiereEdition ? Premiere : Illimitee,
        _ => null,
    };
}

/// <summary>Tirages limités : « 040/100 ».</summary>
public static class Tirage
{
    /// <summary>Taille du tirage : « 100 » pour « 040/100 » ; vide si la numérotation n'en donne pas.</summary>
    public static string TailleTirage(string numerotation)
    {
        var parties = numerotation.Split('/');
        return parties.Length == 2 && parties[1].Trim().All(char.IsAsciiDigit) && parties[1].Trim().Length > 0
            ? parties[1].Trim().TrimStart('0') is { Length: > 0 } taille ? taille : "0"
            : "";
    }

    /// <summary>Ramène une numérotation lue à « 040/100 » : sans « # » ni espaces, « of » remplacé par « / ».</summary>
    public static string Normaliser(string? lue)
    {
        var texte = (lue ?? "").Trim().TrimStart('#').Replace(" of ", "/", StringComparison.OrdinalIgnoreCase).Replace(" ", "");
        return texte.Contains('/') ? texte : "";
    }
}

public static class Libelles
{
    public static string Nom(this Jeu jeu) => jeu switch
    {
        Jeu.Pokemon => "Pokémon",
        Jeu.OnePiece => "One Piece",
        Jeu.Topps => "Topps",
        Jeu.Numismatique => "Numismatique",
        _ => jeu.ToString(),
    };

    /// <summary>Vrai pour la section des pièces de monnaie, qui ne sont pas des cartes.</summary>
    public static bool EstPiece(this Jeu jeu) => jeu == Jeu.Numismatique;

    /// <summary>État d'une pièce dans l'échelle numismatique française : « TTB (très très beau) ».</summary>
    public static string NomPiece(this EtatCarte etat) => etat switch
    {
        EtatCarte.Neuf => "FDC (fleur de coin)",
        EtatCarte.QuasiNeuf => "SPL (splendide)",
        EtatCarte.Excellent => "SUP (superbe)",
        EtatCarte.Bon => "TTB (très très beau)",
        EtatCarte.Joue => "TB (très beau)",
        _ => "B (beau)",
    };

    /// <summary>Abréviation usuelle de l'état d'une pièce : FDC, SPL, SUP, TTB, TB, B.</summary>
    public static string AbregePiece(this EtatCarte etat) => etat switch
    {
        EtatCarte.Neuf => "FDC",
        EtatCarte.QuasiNeuf => "SPL",
        EtatCarte.Excellent => "SUP",
        EtatCarte.Bon => "TTB",
        EtatCarte.Joue => "TB",
        _ => "B",
    };

    public static string Nom(this EtatCarte etat) => etat switch
    {
        EtatCarte.Neuf => "Neuf (Mint)",
        EtatCarte.QuasiNeuf => "Quasi neuf (Near Mint)",
        EtatCarte.Excellent => "Excellent",
        EtatCarte.Bon => "Bon",
        EtatCarte.Joue => "Joué",
        EtatCarte.Abime => "Abîmé",
        _ => etat.ToString(),
    };

    public static string Nom(this SourceCote source) => source switch
    {
        SourceCote.Cardmarket => "Cardmarket",
        SourceCote.Tcgplayer => "TCGplayer",
        SourceCote.Ebay => "eBay",
        _ => source.ToString(),
    };
}
