using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FlashCote.Bureau.ViewModels;

/// <summary>Une cote affichée, avec sa case à cocher « retenue ».</summary>
public partial class CoteViewModel : ViewModelBase
{
    private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");
    private readonly Action _surChangement;

    public CoteViewModel(Cote cote, Action surChangement)
    {
        Cote = cote;
        _surChangement = surChangement;
        Retenue = cote.Retenue;
    }

    public Cote Cote { get; }

    [ObservableProperty]
    public partial bool Retenue { get; set; }

    public string Source => Cote.Source.Nom();
    public string Libelle => Cote.Libelle;
    public string PrixMarche => Formater(Cote.PrixMarche);
    public string PrixBas => Formater(Cote.PrixBas);
    public string MiseAJour => Cote.MiseAJourUtc?.ToLocalTime().ToString("dd/MM/yyyy", Francais) ?? "—";

    partial void OnRetenueChanged(bool value)
    {
        if (Cote.Retenue != value)
        {
            Cote.Retenue = value;
            _surChangement();
        }
    }

    private string Formater(decimal? prix) =>
        prix is { } montant ? montant.ToString("0.00", Francais) + (Cote.Devise == "USD" ? " $" : " €") : "—";
}

/// <summary>Une illustration de la carte parmi celles qui portent le même numéro.</summary>
public partial class VersionViewModel(string cle, string libelle, string? urlImage, string? extension, string prix) : ViewModelBase
{
    public string Cle => cle;
    public string Libelle => libelle;
    public string? UrlImage => urlImage;

    /// <summary>Série dans laquelle cette version est parue.</summary>
    public string? Extension => extension;

    /// <summary>Prix de marché de cette version dans chaque source, pour situer l'enjeu du choix.</summary>
    public string Prix => prix;

    [ObservableProperty]
    public partial Avalonia.Media.Imaging.Bitmap? Image { get; set; }
}

/// <summary>Carte en cours de préparation : valeurs éditées à l'écran, recopiées dans l'article à l'enregistrement.</summary>
public partial class ArticleViewModel : ViewModelBase
{
    private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");
    private readonly Reglages _reglages;
    private readonly Func<decimal> _tauxUsdEur;
    private string _dernierTitreGenere = "";
    private string _derniereDescriptionGeneree = "";
    private bool _chargement = true;
    private bool _majVersions;

    public ArticleViewModel(Article article, Reglages reglages, Func<decimal> tauxUsdEur)
    {
        Article = article;
        _reglages = reglages;
        _tauxUsdEur = tauxUsdEur;

        Jeu = article.Jeu;
        EstScelle = article.Nature == NatureArticle.ProduitScelle;
        Quantite = Math.Max(article.Quantite, 1);
        DossierId = article.DossierId;
        Nom = article.Nom;
        Numero = article.Numero;
        Extension = article.Extension;
        Numerotation = article.Numerotation;
        // Une carte enregistrée avant la case « 1ère édition » la reprend de la cote cochée : la case
        // montre ainsi ce qui fait réellement le prix.
        PremiereEdition = article.PremiereEdition
            || article.Cotes.Any(c => c.Retenue && c.Source == SourceCote.Tcgplayer && Editions.EstPremiereEdition(c.Libelle));
        Langue = article.Langue;
        Etat = article.Etat;
        SocieteGradation = article.SocieteGradation;
        NoteGradation = article.NoteGradation;
        NumeroCertification = article.NumeroCertification;
        AccueillirSocieteInconnue();
        PrixRetenu = article.PrixRetenu;
        PrixConseille = article.PrixConseille;
        AVerifier = article.AVerifier;
        Remarque = article.Remarque;
        Titre = article.Titre;
        Description = article.Description;
        CategorieEbay = article.CategorieEbay;
        CategorieEbayNom = article.CategorieEbayNom;
        Statut = article.Statut;
        Photos = new ObservableCollection<string>(article.Photos);
        Cotes = new ObservableCollection<CoteViewModel>(article.Cotes.Select(c => new CoteViewModel(c, Recalculer)));
        Version = article.Version;
        ReconstruireVersions(article.Version, appliquer: false);

        // Les textes générés sont mémorisés pour ne pas écraser ensuite une retouche manuelle.
        _dernierTitreGenere = GenerateurAnnonce.Titre(VersArticle());
        _derniereDescriptionGeneree = GenerateurAnnonce.Description(Article);
        Recalculer();
        _chargement = false;
        EstModifie = false;
    }

    public Article Article { get; }
    public ObservableCollection<string> Photos { get; }
    public ObservableCollection<CoteViewModel> Cotes { get; }

    /// <summary>Illustrations connues pour ce numéro de carte ; une seule entrée ou aucune pour la plupart des cartes.</summary>
    public ObservableCollection<VersionViewModel> Versions { get; } = [];

    [ObservableProperty]
    public partial VersionViewModel? VersionChoisie { get; set; }

    /// <summary>Nom de la version possédée, repris dans l'annonce.</summary>
    [ObservableProperty]
    public partial string Version { get; set; }

    public bool APlusieursVersions => Versions.Count > 1;

    [ObservableProperty]
    public partial Jeu Jeu { get; set; }

    /// <summary>Vrai pour un produit neuf scellé (booster, display, ETB…) ; faux pour une carte.</summary>
    [ObservableProperty]
    public partial bool EstScelle { get; set; }

    /// <summary>Nombre d'exemplaires identiques à vendre.</summary>
    [ObservableProperty]
    public partial int Quantite { get; set; }

    /// <summary>Vrai pour une pièce de monnaie : la fiche a d'autres champs que celle d'une carte.</summary>
    public bool EstPiece => Jeu.EstPiece();

    /// <summary>Libellés de la fiche, qui parle de carte, de produit ou de pièce selon l'article.</summary>
    public string TitreIdentification => EstPiece ? "1. Identifier la pièce" : EstScelle ? "1. Identifier le produit" : "1. Identifier la carte";

    public string TitrePhotos => EstPiece ? "2. Photos de votre pièce (avers et revers)" : EstScelle ? "2. Photos de votre produit" : "2. Photos de votre carte";

    public string LibelleNumero => EstPiece ? "Année" : "Numéro";

    public string LibelleExtension => EstPiece ? "Pays" : "Extension ou collection";

    public string LibelleParallele => EstPiece ? "Qualité de frappe" : "Parallèle (rareté)";

    public string IndicationParallele => EstPiece ? "ex. BE, BU" : "ex. Gold Refractor";

    public string TitreEtat => EstPiece ? "3. État et quantité" : "3. État, quantité et langue";

    public string IndicationNote => EstPiece ? "MS 65" : "10";

    /// <summary>Une pièce n'a pas de numérotation : sa qualité de frappe prend la première colonne.</summary>
    public int ColonneParallele => EstPiece ? 0 : 1;

    public string AidePhotos => EstPiece
        ? "Avec une photo de l'avers et une du revers, l'IA peut lire la pièce, son année, son pays et sa qualité de frappe à votre place. Vous vérifiez ensuite à l'étape 1."
        : "Avec au moins une photo, l'IA peut lire le nom et le numéro de la carte à votre place, et lancer la recherche quand un catalogue existe. Vous vérifiez ensuite à l'étape 1.";

    partial void OnJeuChanged(Jeu value)
    {
        if (!_chargement)
        {
            Recalculer();
        }

        foreach (var nom in new[] { nameof(EstPiece), nameof(AidePhotos), nameof(ColonneParallele), nameof(TitreIdentification), nameof(TitrePhotos), nameof(LibelleNumero), nameof(LibelleExtension), nameof(LibelleParallele), nameof(IndicationParallele), nameof(TitreEtat), nameof(IndicationNote) })
        {
            base.OnPropertyChanged(new PropertyChangedEventArgs(nom));
        }

        // Une pièce n'est ni un produit scellé ni une carte numérotée.
        if (value.EstPiece() && !_chargement)
        {
            EstScelle = false;
            Numerotation = "";
            PremiereEdition = false;
        }
    }

    public string BoutonUtiliser => EstScelle ? "Utiliser ce produit" : "Utiliser cette carte";

    public string IndicationRecherche => EstScelle ? "Nom du produit, par exemple « 151 Elite Trainer Box »" : "Nom ou numéro de la carte";

    partial void OnEstScelleChanged(bool value)
    {
        OnPropertyChanged(nameof(TitreIdentification));
        OnPropertyChanged(nameof(TitrePhotos));
        OnPropertyChanged(nameof(BoutonUtiliser));
        OnPropertyChanged(nameof(IndicationRecherche));
        // Un produit scellé n'a ni gradation ni numérotation : ce qui avait été saisi pour une carte est retiré.
        if (value && !_chargement)
        {
            SocieteGradation = "";
            NoteGradation = "";
            NumeroCertification = "";
            Numerotation = "";
        }
    }

    partial void OnQuantiteChanged(int value)
    {
        if (value < 1)
        {
            Quantite = 1;
        }
    }

    /// <summary>Dossier de rangement ; null si la carte n'est rangée nulle part.</summary>
    [ObservableProperty]
    public partial int? DossierId { get; set; }

    [ObservableProperty]
    public partial string Nom { get; set; }

    [ObservableProperty]
    public partial string Numero { get; set; }

    [ObservableProperty]
    public partial string Extension { get; set; }

    /// <summary>Numérotation d'un tirage limité : « 040/100 » ; vide sinon.</summary>
    [ObservableProperty]
    public partial string Numerotation { get; set; }

    /// <summary>Carte de première édition (tampon « Édition 1 »).</summary>
    [ObservableProperty]
    public partial bool PremiereEdition { get; set; }

    /// <summary>Vrai quand le catalogue cote séparément la première édition : la case est alors proposée.</summary>
    public bool ProposeEditions => !EstScelle && (PremiereEdition || Cotes.Any(c => Editions.EstPremiereEdition(c.Libelle)));

    /// <summary>
    /// Coche la cote TCGplayer de l'édition de la carte, à la place de l'autre : « Première édition
    /// holo » et « Édition illimitée holo » s'échangent, de même sans holo.
    /// </summary>
    private void AppliquerEdition()
    {
        var editions = Cotes.Where(c => Editions.EstPremiereEdition(c.Libelle) || Editions.EstIllimitee(c.Libelle)).ToList();
        if (editions.Count == 0)
        {
            return;
        }

        var cochee = editions.FirstOrDefault(c => c.Retenue)?.Libelle ?? editions[0].Libelle;
        var voulue = Editions.Equivalent(cochee, PremiereEdition);
        var cible = editions.FirstOrDefault(c => c.Libelle == voulue)
            ?? editions.FirstOrDefault(c => Editions.EstPremiereEdition(c.Libelle) == PremiereEdition);
        if (cible is null)
        {
            return;
        }

        foreach (var cote in editions)
        {
            cote.Retenue = ReferenceEquals(cote, cible);
        }
    }

    /// <summary>Reporte la numérotation et, pour une carte sans catalogue, le parallèle lus par l'IA.</summary>
    /// <returns>Le parallèle repris, à faire vérifier par l'utilisateur ; null si aucun.</returns>
    public string? AppliquerTirage(string? numerotation, string? parallele, bool avecCatalogue)
    {
        if (numerotation is not null)
        {
            Numerotation = numerotation;
        }

        // Avec un catalogue, la version vient de ses fiches, pas d'une supposition sur les couleurs.
        if (avecCatalogue || parallele is null)
        {
            return null;
        }

        Version = parallele;
        return parallele;
    }

    [ObservableProperty]
    public partial string Langue { get; set; }

    [ObservableProperty]
    public partial EtatCarte Etat { get; set; }

    /// <summary>Société de gradation (PSA, BGS…) ; vide pour une carte non gradée.</summary>
    [ObservableProperty]
    public partial string SocieteGradation { get; set; }

    /// <summary>Note imprimée sur l'étiquette : « 10 », « 9.5 ».</summary>
    [ObservableProperty]
    public partial string NoteGradation { get; set; }

    [ObservableProperty]
    public partial string NumeroCertification { get; set; }

    public const string NonGradee = "Non gradée";

    public bool EstGradee => !string.IsNullOrWhiteSpace(SocieteGradation);

    /// <summary>« PSA 10 » ; vide pour une carte non gradée.</summary>
    public string LibelleGradation => EstGradee ? $"{SocieteGradation.Trim()} {NoteGradation.Trim()}".Trim() : "";

    /// <summary>
    /// Choix de la liste « Gradation » : « Non gradée », puis les sociétés connues. La liste ne change
    /// que pour accueillir une société inconnue lue par l'IA : une liste remplacée remettrait sa
    /// sélection à vide, ce qui effacerait la gradation.
    /// </summary>
    public string[] ChoixGradations { get; private set; } = [NonGradee, .. Gradation.Societes];

    public string ChoixGradation
    {
        get => EstGradee ? SocieteGradation : NonGradee;
        set
        {
            // Null : la liste se vide ou se recharge, ce n'est pas un choix de l'utilisateur.
            if (value is not null)
            {
                SocieteGradation = value == NonGradee ? "" : value;
            }
        }
    }

    private void AccueillirSocieteInconnue()
    {
        if (EstGradee && !ChoixGradations.Contains(SocieteGradation))
        {
            ChoixGradations = [.. ChoixGradations, SocieteGradation];
            base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(ChoixGradations)));
        }
    }

    /// <summary>Reporte ce que l'IA a lu sur l'étiquette d'un boîtier de gradation.</summary>
    public void AppliquerGradation(Coeur.Identification.GradationLue? lue)
    {
        if (lue is null)
        {
            return;
        }

        SocieteGradation = lue.Societe;
        NoteGradation = lue.Note ?? "";
        NumeroCertification = lue.Certificat ?? "";
    }

    [ObservableProperty]
    public partial decimal? PrixRetenu { get; set; }

    [ObservableProperty]
    public partial decimal? PrixConseille { get; set; }

    [ObservableProperty]
    public partial bool AVerifier { get; set; }

    /// <summary>Ce qui reste à contrôler après une création automatique ; vide s'il n'y a rien à signaler.</summary>
    [ObservableProperty]
    public partial string Remarque { get; set; }

    /// <summary>Vrai si la carte demande un coup d'œil : écart entre les cotes, ou remarque du traitement par lot.</summary>
    public bool EstASurveiller => AVerifier || Remarque.Length > 0;

    [ObservableProperty]
    public partial string Explication { get; set; } = "";

    [ObservableProperty]
    public partial string Titre { get; set; }

    [ObservableProperty]
    public partial string Description { get; set; }

    /// <summary>Identifiant de la catégorie eBay propre à cet article ; vide pour la catégorie par défaut des Réglages.</summary>
    [ObservableProperty]
    public partial string CategorieEbay { get; set; }

    [ObservableProperty]
    public partial string CategorieEbayNom { get; set; }

    /// <summary>La catégorie eBay de la fiche, ou ce qui en tient lieu.</summary>
    public string CategorieEbayAffichee =>
        CategorieEbay.Length == 0
            ? EstPiece ? "À choisir : la catégorie par défaut est celle des cartes." : "Catégorie par défaut des Réglages"
            : CategorieEbayNom.Length == 0 ? CategorieEbay : $"{CategorieEbay} — {CategorieEbayNom}";

    /// <summary>Vrai si la fiche désigne sa propre catégorie eBay.</summary>
    public bool ACategorieEbay => CategorieEbay.Length > 0;

    [ObservableProperty]
    public partial StatutArticle Statut { get; set; }

    [ObservableProperty]
    public partial bool EstModifie { get; set; }

    public bool EstIdentifiee => !string.IsNullOrWhiteSpace(Nom);
    /// <summary>Vrai si la carte a déjà été mise dans un export eBay ; décocher la remet dans le prochain.</summary>
    /// <summary>
    /// Pourquoi la carte ne partirait pas dans l'export eBay alors qu'elle n'a pas encore été
    /// exportée ; vide si elle est prête ou déjà exportée.
    /// </summary>
    public string AvisExport => EstExportee || !EstIdentifiee
        ? ""
        : string.IsNullOrWhiteSpace(Titre)
            ? "Cette carte ne partira pas dans l'export eBay : il lui manque un titre."
            : (PrixRetenu ?? PrixConseille) is > 0
                ? ""
                : "Cette carte ne partira pas dans l'export eBay : il lui manque un prix. Saisissez un prix retenu.";

    public bool EstExportee
    {
        get => Statut == StatutArticle.Exportee;
        set => Statut = value ? StatutArticle.Exportee : StatutArticle.Brouillon;
    }

    /// <summary>
    /// Mise en garde quand la langue de la carte n'est pas celle des cotes affichées ; vide sinon.
    /// </summary>
    public string AvertissementLangue
    {
        get
        {
            if (Langue != "Japonais" || Cotes.Count == 0)
            {
                return "";
            }

            return Jeu switch
            {
                Jeu.OnePiece => "Carte japonaise : les cotes TCGplayer sont celles de l'édition anglaise, et Cardmarket ne dit pas quelle ligne est japonaise. Le prix réel peut être différent : vérifiez sur des annonces en cours.",
                Jeu.Pokemon when !Article.IdentifiantCarte.StartsWith(SourceTcgdex.PrefixeJaponais, StringComparison.Ordinal) =>
                    "Carte japonaise, mais fiche et cotes de l'édition française. Relancez la recherche avec son numéro complet (par exemple « 025/165 ») : avec la langue Japonais, elle se fait dans le catalogue japonais.",
                _ => "",
            };
        }
    }

    /// <summary>Vrai dès que la carte porte quelque chose qui mérite d'être gardé.</summary>
    public bool AContenu => Article.Id != 0 || EstIdentifiee || Photos.Count > 0;
    public string Resume => EstIdentifiee ? $"{Nom} {Numero}".Trim() : EstPiece ? "Pièce à identifier" : EstScelle ? "Produit à identifier" : "Carte à identifier";
    public string SousTitre => string.Join(" · ", new[]
    {
        Jeu.Nom(),
        EstScelle ? "Scellé" : "",
        Quantite > 1 ? $"× {Quantite}" : "",
        LibelleGradation,
        EstIdentifiee && Version != "Normale" ? Version : "",
        Numerotation,
        EstIdentifiee ? Extension : "",
    }.Where(partie => !string.IsNullOrWhiteSpace(partie)));
    /// <summary>Prix conseillé à afficher ; vide quand il n'y en a pas (un tiret seul ressemblait à une barre à l'écran).</summary>
    public string PrixConseilleAffiche => PrixConseille is { } prix ? prix.ToString("0.00", Francais) + " €" : "";
    public string PrixAffiche => (PrixRetenu ?? PrixConseille) is { } prix ? prix.ToString("0.00", Francais) + " €" : "";
    public string LongueurTitre => $"{Titre.Length} / {GenerateurAnnonce.LongueurMaxTitre} caractères";

    /// <summary>Remplace l'identification et les cotes par celles de la fiche choisie dans le catalogue.</summary>
    public void AppliquerFiche(FicheCarte fiche)
    {
        var memeCarte = Article.IdentifiantCarte == fiche.Identifiant;
        Article.IdentifiantCarte = fiche.Identifiant;
        Article.UrlImage = fiche.UrlImage;
        Jeu = fiche.Jeu;
        Nom = fiche.Nom;
        Numero = fiche.Numero;
        Extension = fiche.Extension;
        RemplacerCotes(fiche, conserverChoix: memeCarte);
        Statut = StatutArticle.Brouillon;
        RegenererAnnonce(forcer: false);
    }

    /// <summary>
    /// Remplace les cotes par celles de la fiche. Pour la même carte, les cases déjà cochées sont
    /// conservées ; sinon ce sont les choix par défaut de la source qui s'appliquent.
    /// </summary>
    public void RemplacerCotes(FicheCarte fiche, bool conserverChoix)
    {
        var dejaCochees = Cotes.Where(c => c.Retenue).Select(c => (c.Cote.Source, c.Libelle)).ToHashSet();
        var memeCarte = conserverChoix && dejaCochees.Count > 0;

        // Le relevé eBay ne vient pas du catalogue : pour la même carte, il est conservé tel quel.
        var relevesEbay = conserverChoix ? Cotes.Where(c => c.Cote.Source == SourceCote.Ebay).ToList() : [];
        Cotes.Clear();
        foreach (var cote in fiche.Cotes)
        {
            if (memeCarte)
            {
                cote.Retenue = dejaCochees.Contains((cote.Source, cote.Libelle));
            }

            Cotes.Add(new CoteViewModel(cote, Recalculer));
        }

        foreach (var releve in relevesEbay)
        {
            Cotes.Add(releve);
        }

        ReconstruireVersions(conserverChoix ? Version : null, appliquer: true);

        // L'édition est une caractéristique de la carte : elle choisit la cote, même pour une nouvelle fiche.
        AppliquerEdition();
        base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(ProposeEditions)));
        Recalculer();
    }

    /// <summary>Remplace le relevé eBay de la carte par celui-ci ; null retire le précédent.</summary>
    public void DefinirCoteEbay(Cote? cote)
    {
        foreach (var ancienne in Cotes.Where(c => c.Cote.Source == SourceCote.Ebay).ToList())
        {
            Cotes.Remove(ancienne);
        }

        if (cote is not null)
        {
            Cotes.Add(new CoteViewModel(cote, Recalculer));
        }

        Recalculer();
    }

    /// <summary>
    /// Recense les versions d'après les cotes, de la plus chère à la moins chère. La version voulue
    /// est reprise si elle existe encore ; sinon c'est celle dont une cote est déjà cochée (la plus
    /// chère pour une nouvelle carte).
    /// </summary>
    private void ReconstruireVersions(string? libelleVoulu, bool appliquer)
    {
        _majVersions = true;
        Versions.Clear();
        foreach (var groupe in Cotes.Select(c => c.Cote).Where(c => c.CleVersion is not null).GroupBy(c => c.CleVersion!))
        {
            var prix = string.Join(" · ", groupe
                .Where(c => c.PrixMarche is not null)
                .OrderBy(c => c.Source)
                .Select(c => c.PrixMarche!.Value.ToString("0.00", Francais) + (c.Devise == "USD" ? " $" : " €")));
            Versions.Add(new VersionViewModel(
                groupe.Key,
                groupe.Select(c => c.LibelleVersion).FirstOrDefault(l => l is not null) ?? "Version",
                groupe.Select(c => c.UrlImageVersion).FirstOrDefault(u => u is not null),
                groupe.Select(c => c.ExtensionVersion).FirstOrDefault(e => !string.IsNullOrWhiteSpace(e)),
                prix));
        }

        // À défaut de choix connu : la version dont une cote est cochée, sinon la plus chère (la première).
        VersionChoisie = Versions.FirstOrDefault(v => !string.IsNullOrEmpty(libelleVoulu) && v.Libelle == libelleVoulu)
            ?? Versions.FirstOrDefault(v => Cotes.Any(c => c.Retenue && c.Cote.CleVersion == v.Cle))
            ?? (appliquer ? Versions.FirstOrDefault() : null);
        _majVersions = false;
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(APlusieursVersions)));

        if (appliquer)
        {
            if (VersionChoisie is { } version)
            {
                AppliquerVersion(version);
            }
            else
            {
                Version = "";
            }
        }
    }

    /// <summary>Retient les cotes de cette version, prend son image comme référence et la nomme dans l'annonce.</summary>
    private void AppliquerVersion(VersionViewModel version)
    {
        foreach (var cote in Cotes.Where(c => c.Cote.CleVersion is not null))
        {
            cote.Retenue = cote.Cote.CleVersion == version.Cle;
        }

        // Source qui liste plusieurs prix sans dire à quelle version ils correspondent (Cardmarket
        // quand l'appariement est impossible) : on ne garde son prix le plus haut que pour la version
        // la plus chère, la première de la liste. Pour une autre version, mieux vaut aucune cote
        // qu'une cote d'une autre carte : l'utilisateur coche lui-même la bonne ligne.
        var plusChere = ReferenceEquals(Versions.FirstOrDefault(), version);
        foreach (var source in Cotes.Where(c => c.Cote.CleVersion is null && c.Cote.Source != SourceCote.Ebay).GroupBy(c => c.Cote.Source))
        {
            var lignes = source.OrderByDescending(c => c.Cote.PrixMarche).ToList();
            if (lignes.Count < 2)
            {
                continue;
            }

            for (var rang = 0; rang < lignes.Count; rang++)
            {
                lignes[rang].Retenue = plusChere && rang == 0;
            }
        }

        Version = version.Libelle;
        if (!string.IsNullOrWhiteSpace(version.Extension))
        {
            Extension = version.Extension;
        }

        Article.UrlImage = version.UrlImage ?? Article.UrlImage;
        RegenererAnnonce(forcer: false);
        Recalculer();
    }

    partial void OnVersionChoisieChanged(VersionViewModel? value)
    {
        if (!_majVersions && value is not null)
        {
            AppliquerVersion(value);
        }
    }

    public void Recalculer()
    {
        // Un produit scellé est neuf par définition, et ne se grade pas.
        var resultat = EstScelle
            ? CalculateurPrix.Calculer(Cotes.Select(c => c.Cote), EtatCarte.Neuf, _reglages, _tauxUsdEur())
            : CalculateurPrix.Calculer(Cotes.Select(c => c.Cote), Etat, _reglages, _tauxUsdEur(), LibelleGradation);
        PrixConseille = resultat.PrixConseille;
        AVerifier = resultat.AVerifier;
        Explication = EstPiece && Cotes.Count == 0
            ? "Pas encore de cote pour cette pièce : relevez les prix eBay, ou saisissez le prix à la main."
            : resultat.Explication;

        // Les cotes ou la fiche ont pu changer : la mise en garde sur la langue aussi.
        base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(AvertissementLangue)));
        if (!_chargement)
        {
            EstModifie = true;
        }
    }

    /// <summary>Réécrit le titre et la description ; sans forcer, seulement s'ils n'ont pas été retouchés.</summary>
    public void RegenererAnnonce(bool forcer)
    {
        var article = VersArticle();
        var titre = GenerateurAnnonce.Titre(article);
        var description = GenerateurAnnonce.Description(article);
        if (forcer || string.IsNullOrWhiteSpace(Titre) || Titre == _dernierTitreGenere)
        {
            Titre = titre;
        }

        if (forcer || string.IsNullOrWhiteSpace(Description) || Description == _derniereDescriptionGeneree)
        {
            Description = description;
        }

        _dernierTitreGenere = titre;
        _derniereDescriptionGeneree = description;
    }

    /// <summary>Recopie les valeurs de l'écran dans l'article et le renvoie.</summary>
    public Article VersArticle()
    {
        Article.Jeu = Jeu;
        Article.Nature = EstScelle ? NatureArticle.ProduitScelle : NatureArticle.Carte;
        Article.Quantite = Math.Max(Quantite, 1);
        Article.DossierId = DossierId;
        Article.Nom = Nom.Trim();
        Article.Numero = Numero.Trim();
        Article.Extension = Extension.Trim();
        Article.Numerotation = Numerotation.Trim();
        Article.PremiereEdition = PremiereEdition;
        Article.Version = Version;
        Article.Langue = Langue;
        Article.Etat = Etat;
        Article.SocieteGradation = SocieteGradation.Trim();
        Article.NoteGradation = NoteGradation.Trim().Replace(',', '.');
        Article.NumeroCertification = NumeroCertification.Trim();
        Article.PrixRetenu = PrixRetenu;
        Article.PrixConseille = PrixConseille;
        Article.AVerifier = AVerifier;
        Article.Remarque = Remarque;
        Article.Titre = Titre.Trim();
        Article.Description = Description;
        Article.CategorieEbay = CategorieEbay;
        Article.CategorieEbayNom = CategorieEbayNom;
        Article.Statut = Statut;
        Article.Photos = [.. Photos];
        Article.Cotes = [.. Cotes.Select(c => c.Cote)];
        return Article;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_chargement || e.PropertyName is nameof(EstModifie))
        {
            return;
        }

        EstModifie = true;
        switch (e.PropertyName)
        {
            case nameof(EstScelle) or nameof(Quantite):
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(SousTitre)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Resume)));
                Recalculer();
                RegenererAnnonce(forcer: false);
                break;
            case nameof(PremiereEdition):
                AppliquerEdition();
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(ProposeEditions)));
                Recalculer();
                RegenererAnnonce(forcer: false);
                break;
            case nameof(Nom) or nameof(Numero) or nameof(Extension) or nameof(Jeu) or nameof(Version) or nameof(Numerotation):
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Resume)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(SousTitre)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(EstIdentifiee)));

                // Une carte décrite à la main (sans catalogue) obtient son annonce au fil de la saisie.
                if (e.PropertyName is not nameof(Jeu))
                {
                    RegenererAnnonce(forcer: false);
                }

                break;
            case nameof(Etat):
                Recalculer();
                RegenererAnnonce(forcer: false);
                break;
            case nameof(SocieteGradation) or nameof(NoteGradation) or nameof(NumeroCertification):
                AccueillirSocieteInconnue();
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(EstGradee)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(LibelleGradation)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(ChoixGradation)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(SousTitre)));
                Recalculer();
                RegenererAnnonce(forcer: false);
                break;
            case nameof(Langue):
                RegenererAnnonce(forcer: false);
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(AvertissementLangue)));
                break;
            case nameof(PrixConseille) or nameof(PrixRetenu):
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(PrixConseilleAffiche)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(PrixAffiche)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(AvisExport)));
                break;
            case nameof(Titre):
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(LongueurTitre)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(AvisExport)));
                break;
            case nameof(CategorieEbay) or nameof(CategorieEbayNom):
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(CategorieEbayAffichee)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(ACategorieEbay)));
                break;
            case nameof(AVerifier) or nameof(Remarque):
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(EstASurveiller)));
                break;
            case nameof(Statut):
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(EstExportee)));
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(AvisExport)));
                break;
        }
    }
}
