using System.Text.Json;
using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Prix;

/// <summary>Réglages modifiables par l'utilisateur dans <c>reglages.json</c>.</summary>
public sealed class Reglages
{
    /// <summary>Poids de chaque source dans la moyenne. Cardmarket domine : c'est le marché européen.</summary>
    public Dictionary<SourceCote, decimal> PoidsSources { get; set; } = new()
    {
        [SourceCote.Cardmarket] = 0.7m,
        [SourceCote.Tcgplayer] = 0.3m,

        // Prix demandés et non prix de vente : poids modéré.
        [SourceCote.Ebay] = 0.2m,
    };

    /// <summary>Part de la cote conservée selon l'état ; les cotes sont données pour du quasi neuf.</summary>
    public Dictionary<EtatCarte, decimal> CoefficientsEtat { get; set; } = new()
    {
        [EtatCarte.Neuf] = 1.0m,
        [EtatCarte.QuasiNeuf] = 1.0m,
        [EtatCarte.Excellent] = 0.8m,
        [EtatCarte.Bon] = 0.65m,
        [EtatCarte.Joue] = 0.5m,
        [EtatCarte.Abime] = 0.3m,
    };

    /// <summary>Au-delà de cet écart entre sources, la carte est marquée « à vérifier ».</summary>
    public decimal EcartMaxPourcent { get; set; } = 40m;

    /// <summary>Taux utilisé si le taux du jour ne peut pas être récupéré.</summary>
    public decimal TauxUsdEurSecours { get; set; } = 0.92m;

    public decimal PrixMinimum { get; set; } = 1.00m;

    /// <summary>
    /// Identifiant de la catégorie eBay par défaut, celle des cartes à l'unité : elle sert aux cartes
    /// et aux produits scellés dont la fiche ne désigne pas de catégorie.
    /// </summary>
    public string CategorieEbay { get; set; } = "183454";

    /// <summary>
    /// Catégorie eBay d'un article : celle de sa fiche, sinon la catégorie par défaut. Une pièce n'a
    /// pas de défaut, celui-ci étant une catégorie de cartes : vide tant que sa fiche n'en désigne pas.
    /// </summary>
    public string CategoriePour(Article article) =>
        article.CategorieEbay.Trim() is { Length: > 0 } propre ? propre
        : article.Jeu.EstPiece() ? "" : CategorieEbay.Trim();

    public ReglagesAnnonceEbay AnnonceEbay { get; set; } = new();

    public ReglagesIa Ia { get; set; } = new();

    public ReglagesEbay Ebay { get; set; } = new();

    public ReglagesLot Lot { get; set; } = new();

    public ReglagesCompte Compte { get; set; } = new();
}

/// <summary>Ce qui est commun à toutes les annonces eBay du vendeur, recopié dans chaque brouillon.</summary>
public sealed class ReglagesAnnonceEbay
{
    /// <summary>Lieu où se trouve l'objet, tel qu'eBay l'affiche : « Lyon, France ». Vide : à remplir dans eBay.</summary>
    public string Lieu { get; set; } = "";

    public bool RetoursAcceptes { get; set; }

    /// <summary>Nombre de jours ouvrés pour expédier après le paiement.</summary>
    public int DelaiExpeditionJours { get; set; } = 3;

    /// <summary>
    /// Modèle HTML de la description, avec ses champs entre accolades (voir <see cref="Annonces.ModeleDescription"/>).
    /// Vide : la description part en texte simple.
    /// </summary>
    public string ModeleDescription { get; set; } = Annonces.ModeleDescription.ParDefaut;

    /// <summary>Règle de livraison du compte eBay appliquée aux annonces mises en vente directement ; null tant qu'elle n'est pas choisie.</summary>
    public RegleVenteEbay? RegleLivraison { get; set; }

    public RegleVenteEbay? RegleRetours { get; set; }

    public RegleVenteEbay? ReglePaiement { get; set; }
}

/// <summary>Règle de vente enregistrée dans le compte eBay du vendeur (« business policy ») : son identifiant et le nom qu'il lui a donné.</summary>
public sealed record RegleVenteEbay(string Identifiant, string Nom);

/// <summary>Compte de l'utilisateur auprès du serveur de l'application.</summary>
public sealed class ReglagesCompte
{
    /// <summary>
    /// Adresse du serveur de comptes, par exemple <c>http://localhost:5080</c>. Vide : aucune
    /// connexion n'est demandée à l'ouverture.
    /// </summary>
    public string AdresseServeur { get; set; } = "";
}

/// <summary>Traitement d'un dossier de photos en une fois.</summary>
public sealed class ReglagesLot
{
    /// <summary>1 : une carte par photo. 2 : une carte par paire recto-verso.</summary>
    public int PhotosParCarte { get; set; } = 1;

    /// <summary>Dernier dossier traité, proposé au prochain lot.</summary>
    public string DernierDossier { get; set; } = "";
}

/// <summary>
/// Connexion à eBay. Seuls les éléments non secrets sont ici : la clé secrète et les jetons sont
/// dans le coffre de l'appareil.
/// </summary>
public sealed class ReglagesEbay
{
    /// <summary>Vrai tant que l'on travaille sur l'environnement de test d'eBay, où rien n'est réellement mis en vente.</summary>
    public bool BacASable { get; set; } = true;

    /// <summary>Site eBay dont on relève les annonces : EBAY_FR, EBAY_DE, EBAY_GB…</summary>
    public string PlaceDeMarche { get; set; } = "EBAY_FR";

    public ClesEbay ClesBacASable { get; set; } = new();

    public ClesEbay ClesProduction { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public ClesEbay ClesActives => BacASable ? ClesBacASable : ClesProduction;
}

/// <summary>Identité de l'application auprès d'eBay, fournie par le portail développeur.</summary>
public sealed class ClesEbay
{
    /// <summary>« App ID » ou « Client ID ».</summary>
    public string IdentifiantApplication { get; set; } = "";

    /// <summary>« RuName » : nom de l'adresse de retour déclarée sur le portail développeur.</summary>
    public string NomRedirection { get; set; } = "";

    [System.Text.Json.Serialization.JsonIgnore]
    public bool SontRenseignees => !string.IsNullOrWhiteSpace(IdentifiantApplication) && !string.IsNullOrWhiteSpace(NomRedirection);
}

/// <summary>Reconnaissance des cartes sur photo par Claude Code.</summary>
public sealed class ReglagesIa
{
    /// <summary>Modèle demandé à Claude Code (alias ou nom complet) ; vide pour son modèle par défaut.</summary>
    public string Modele { get; set; } = "sonnet";

    public int DelaiSecondes { get; set; } = 120;

    /// <summary>En dessous de cette confiance, la proposition de l'IA est signalée comme douteuse.</summary>
    public double ConfianceMinimale { get; set; } = 0.8;

    /// <summary>
    /// Dossier de connexion Claude Code propre à cet outil, pour utiliser un autre compte que celui
    /// du poste. Vide : la connexion habituelle de Claude Code est utilisée.
    /// </summary>
    public string DossierConnexion { get; set; } = "";
}

/// <summary>Lecture et création du fichier de réglages.</summary>
public static class MagasinReglages
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>Charge les réglages ; crée le fichier avec les valeurs par défaut s'il n'existe pas.</summary>
    public static Reglages Charger(string chemin)
    {
        if (File.Exists(chemin))
        {
            return JsonSerializer.Deserialize<Reglages>(File.ReadAllText(chemin), Options) ?? new Reglages();
        }

        var reglages = new Reglages();
        Enregistrer(chemin, reglages);
        return reglages;
    }

    public static void Enregistrer(string chemin, Reglages reglages)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(chemin)!);
        File.WriteAllText(chemin, JsonSerializer.Serialize(reglages, Options));
    }
}
