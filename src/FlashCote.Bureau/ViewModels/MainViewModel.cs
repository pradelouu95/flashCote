using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FlashCote.Bureau.Services;
using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Compte;
using FlashCote.Coeur.Donnees;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FlashCote.Bureau.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    // Assez long pour couvrir une lecture de photos par l'IA suivie d'une recherche.
    private static readonly TimeSpan DelaiOperation = TimeSpan.FromMinutes(4);

    private readonly ServiceArticles _articles;
    private readonly Dictionary<Jeu, ISourceCatalogue> _sources;
    private readonly ServiceTauxChange _tauxChange;
    private readonly IIdentificateurCarte _identificateur;
    private readonly ServiceCompteClaudeCode _compte;
    private readonly ServiceCompteEbay _compteEbay;
    private readonly ServiceCotesEbay _cotesEbay;
    private readonly ServicePublicationEbay _publicationEbay;
    private readonly ServiceCategoriesEbay _categoriesEbay;
    private readonly ServiceCompteUtilisateur _compteUtilisateur;
    private readonly CatalogueScelle _scelles;
    private readonly Reglages _reglages;
    private readonly HttpClient _http;
    private readonly DossiersApplication _dossiers;
    private readonly ILogger<MainViewModel> _journal;
    private readonly Dictionary<string, Bitmap> _vignettes = [];
    private decimal _tauxUsdEur;
    private int _versionImage;
    private ArticleViewModel? _articleLuParIa;
    private string? _nomLatinLuParIa;

    public MainViewModel(
        ServiceArticles articles,
        IEnumerable<ISourceCatalogue> sources,
        ServiceTauxChange tauxChange,
        IIdentificateurCarte identificateur,
        ServiceCompteClaudeCode compte,
        ServiceCompteEbay compteEbay,
        ServiceCotesEbay cotesEbay,
        ServicePublicationEbay publicationEbay,
        ServiceCategoriesEbay categoriesEbay,
        ServiceCompteUtilisateur compteUtilisateur,
        CatalogueScelle scelles,
        Reglages reglages,
        HttpClient http,
        DossiersApplication dossiers,
        ILogger<MainViewModel> journal)
    {
        _articles = articles;
        _sources = sources.ToDictionary(s => s.Jeu);
        _tauxChange = tauxChange;
        _identificateur = identificateur;
        _compte = compte;
        _compteEbay = compteEbay;
        _cotesEbay = cotesEbay;
        _publicationEbay = publicationEbay;
        _categoriesEbay = categoriesEbay;
        _compteUtilisateur = compteUtilisateur;
        _scelles = scelles;
        _reglages = reglages;
        _http = http;
        _dossiers = dossiers;
        _journal = journal;
        _tauxUsdEur = reglages.TauxUsdEurSecours;
        RectoVerso = reglages.Lot.PhotosParCarte == 2;
    }

    /// <summary>Fourni par la fenêtre : sélecteurs de fichiers et presse-papiers.</summary>
    public IInteractions? Interactions { get; set; }

    public ObservableCollection<ArticleViewModel> Articles { get; } = [];
    public ObservableCollection<ResultatRecherche> Resultats { get; } = [];

    public Jeu[] Jeux { get; } = Enum.GetValues<Jeu>();
    public EtatCarte[] Etats { get; } = Enum.GetValues<EtatCarte>();
    public string[] Langues { get; } = ["Français", "Anglais", "Japonais", "Allemand", "Italien", "Espagnol"];

    [ObservableProperty]
    public partial ArticleViewModel? Selection { get; set; }

    [ObservableProperty]
    public partial string TexteRecherche { get; set; } = "";

    [ObservableProperty]
    public partial ResultatRecherche? ResultatChoisi { get; set; }

    [ObservableProperty]
    public partial string AideRecherche { get; set; } = "";

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [ObservableProperty]
    public partial bool EstOccupe { get; set; }

    [ObservableProperty]
    public partial Bitmap? ImageReference { get; set; }

    /// <summary>Écran de réglages ouvert, ou null quand le détail de la carte est affiché.</summary>
    [ObservableProperty]
    public partial ReglagesViewModel? PanneauReglages { get; set; }

    [RelayCommand]
    private Task ChargerAsync() => ExecuterAsync("Chargement", async annulation =>
    {
        await _articles.PreparerBaseAsync(annulation);
        _tauxUsdEur = await _tauxChange.ObtenirUsdEurAsync(annulation);
        _dossiersConnus.AddRange(await _articles.ListerDossiersAsync(annulation));
        foreach (var article in await _articles.ListerAsync(annulation))
        {
            _toutes.Add(Creer(article));
        }

        // À l'ouverture : la section de la carte modifiée le plus récemment.
        _majRangement = true;
        JeuCourant = _toutes.OrderByDescending(a => a.Article.ModifieLeUtc).FirstOrDefault()?.Jeu ?? Jeu.Pokemon;
        _majRangement = false;
        ReconstruireDossiers(idASelectionner: null);
        Message = _toutes.Count == 0
            ? "Aucune carte pour l'instant : choisissez un type de carte en haut, puis « Nouvelle carte »."
            : $"{_toutes.Count} carte(s) chargée(s). Taux du jour : 1 $ = {_tauxUsdEur:0.0000} €.";
        await VerifierCompteUtilisateurAsync(annulation);
    });

    [RelayCommand]
    private void OuvrirReglages()
    {
        PanneauReglages = new ReglagesViewModel(
            _reglages,
            _dossiers.Reglages,
            _dossiers.CompteClaude,
            _compte,
            new CompteEbayViewModel(
                _reglages,
                _compteEbay,
                _publicationEbay,
                () => MagasinReglages.Enregistrer(_dossiers.Reglages, _reglages),
                lien => Interactions?.OuvrirLienAsync(lien) ?? Task.FromResult(false)),
            _categoriesEbay,
            surEnregistrement: () =>
            {
                // Les poids et coefficients ont pu changer : tous les prix conseillés sont recalculés.
                foreach (var article in _toutes.Where(a => a.Cotes.Count > 0))
                {
                    article.Recalculer();
                }

                Message = "Réglages enregistrés. Les prix conseillés ont été recalculés.";
                _journal.LogInformation("Réglages modifiés");
            },
            surFermeture: () => PanneauReglages = null);
        _ = PanneauReglages.VerifierCompteCommand.ExecuteAsync(null);
    }

    [RelayCommand]
    private void NouvelleCarte()
    {
        PanneauReglages = null;
        // La carte naît dans la section affichée, et dans le dossier affiché si c'en est un.
        var dossier = DossierCourant is { Type: TypeDossier.Reel } courant ? courant : null;
        var nouvelle = Creer(new Article { Jeu = JeuCourant, DossierId = dossier?.Id });
        _toutes.Insert(0, nouvelle);
        MettreAJourCompteurs();
        FiltrerCartes();
        Selection = nouvelle;
        var rangement = dossier is null ? "" : $" dans « {dossier.Nom} »";
        Message = JeuCourant.EstPiece()
            ? $"Nouvelle pièce{rangement} : renseignez-la, ou ajoutez des photos (avers et revers) et laissez l'IA la lire."
            : _sources[JeuCourant].AvecCatalogue
            ? $"Nouvelle carte {JeuCourant.Nom()}{rangement} : cherchez-la par son nom ou son numéro."
            : $"Nouvelle carte {JeuCourant.Nom()}{rangement} : renseignez son nom, ou ajoutez des photos et laissez l'IA la lire.";
    }

    /// <summary>Crée un produit neuf scellé (booster, display, ETB…) dans la section et le dossier affichés.</summary>
    [RelayCommand]
    private void NouveauProduitScelle()
    {
        NouvelleCarte();
        if (Selection is { } produit)
        {
            produit.EstScelle = true;
            produit.EstModifie = false;
            Message = CatalogueScelle.Couvre(produit.Jeu)
                ? $"Nouveau produit scellé {produit.Jeu.Nom()} : cherchez-le par son nom, puis indiquez la quantité."
                : $"Nouveau produit scellé {produit.Jeu.Nom()} : pas de catalogue, renseignez son nom et son prix.";
        }
    }

    /// <summary>
    /// Fait lire les photos par l'IA. Si elle voit une pièce dans une section de cartes, ou l'inverse,
    /// elle relit avec la consigne qui convient : les champs n'y ont pas le même sens (le numéro d'une
    /// pièce est son année, l'extension son pays).
    /// </summary>
    private async Task<PropositionIdentification?> IdentifierAsync(ArticleViewModel article, CancellationToken annulation)
    {
        var proposition = await _identificateur.IdentifierAsync(article.Jeu, [.. article.Photos], annulation);
        if (proposition?.JeuLu is { } jeu && jeu.EstPiece() != article.Jeu.EstPiece())
        {
            proposition = await _identificateur.IdentifierAsync(jeu, [.. article.Photos], annulation) ?? proposition;
        }

        // Sans nom, la lecture n'a servi qu'à dire le genre de l'objet : rien n'a été reconnu.
        return proposition is { Nom.Length: > 0 } ? proposition : null;
    }

    /// <summary>« C'est une carte One Piece » ou « C'est une pièce de monnaie ».</summary>
    private static string Genre(ArticleViewModel article) =>
        article.EstPiece ? "une pièce de monnaie" : $"une carte {article.Jeu.Nom()}";

    /// <summary>Vrai si la carte ou le produit peut être cherché dans un catalogue.</summary>
    private bool AvecCatalogue(ArticleViewModel article) =>
        article.EstScelle ? CatalogueScelle.Couvre(article.Jeu) : _sources[article.Jeu].AvecCatalogue;

    private string AideDe(ArticleViewModel article) =>
        article.EstScelle
            ? CatalogueScelle.Couvre(article.Jeu) ? CatalogueScelle.AideRecherche : "Pas de catalogue de produits scellés pour ce jeu : renseignez le nom et le prix."
            : _sources[article.Jeu].AideRecherche;

    /// <summary>Fiche d'une carte ou d'un produit scellé, selon son identifiant.</summary>
    private Task<FicheCarte?> ObtenirFicheAsync(Jeu jeu, string identifiant, CancellationToken annulation) =>
        identifiant.StartsWith(CatalogueScelle.Prefixe, StringComparison.Ordinal)
            ? _scelles.ObtenirFicheAsync(jeu, identifiant, annulation)
            : _sources[jeu].ObtenirFicheAsync(identifiant, annulation);

    /// <summary>Supprime la carte sélectionnée.</summary>
    [RelayCommand]
    private Task SupprimerAsync() => SupprimerCarteAsync(Selection);

    /// <summary>Supprime la carte donnée, sélectionnée ou non : c'est le bouton porté par chaque ligne de la liste.</summary>
    [RelayCommand]
    private Task SupprimerCarteAsync(ArticleViewModel? carte) => ExecuterAsync("Suppression", async annulation =>
    {
        if (carte is not { } article || !_toutes.Contains(article))
        {
            return;
        }

        // Un enregistrement différé encore en attente recréerait la carte après sa suppression.
        AnnulerEnregistrementPrevu(article);
        await _verrouEnregistrement.WaitAsync(annulation);
        try
        {
            if (article.Article.Id != 0)
            {
                await _articles.SupprimerAsync(article.Article.Id, annulation);
            }

            article.EstModifie = false;
            _toutes.Remove(article);
        }
        finally
        {
            _verrouEnregistrement.Release();
        }

        // Seules les copies faites par l'application sont supprimées, jamais les photos d'origine.
        foreach (var photo in article.Photos.Where(p => p.StartsWith(_dossiers.Photos, StringComparison.OrdinalIgnoreCase)))
        {
            File.Delete(photo);
        }

        var position = Articles.IndexOf(article);
        var etaitSelectionnee = ReferenceEquals(Selection, article);
        Articles.Remove(article);
        if (etaitSelectionnee || Selection is null)
        {
            Selection = Articles.Count == 0 ? null : Articles[Math.Clamp(position, 0, Articles.Count - 1)];
        }

        MettreAJourCompteurs();
        if (_enregistrementsPrevus.Count == 0)
        {
            EtatEnregistrement = "Enregistré";
        }

        Message = article.EstIdentifiee ? $"Carte « {article.Resume} » supprimée." : "Carte supprimée.";
    });

    [RelayCommand]
    private Task RechercherAsync() => ExecuterAsync("Recherche", async annulation =>
    {
        if (Selection is not { } article || string.IsNullOrWhiteSpace(TexteRecherche))
        {
            Message = "Saisissez un nom ou un numéro de carte.";
            return;
        }

        if (article.EstScelle)
        {
            AfficherResultats(article.Jeu, await _scelles.RechercherAsync(article.Jeu, TexteRecherche, annulation));
            Message = Resultats.Count == 0
                ? "Aucun produit trouvé : essayez moins de mots, en anglais (par exemple « 151 Elite Trainer Box »)."
                : $"{Resultats.Count} produit(s) trouvé(s) : choisissez le bon, puis « Utiliser ce produit ».";
            return;
        }

        await ChercherAsync(article.Jeu, TexteRecherche, article.Langue, annulation);
        Message = Resultats.Count switch
        {
            0 when article is { Jeu: Jeu.Pokemon, Langue: "Japonais" } =>
                "Aucune carte trouvée dans le catalogue japonais : cherchez par le numéro complet imprimé sur la carte, par exemple « 025/165 ».",
            0 => "Aucune carte trouvée : vérifiez l'orthographe ou essayez le numéro seul.",
            1 => "1 carte trouvée : cliquez sur « Utiliser cette carte ».",
            _ => $"{Resultats.Count} cartes trouvées : choisissez la bonne, puis « Utiliser cette carte ».",
        };
    });

    /// <summary>
    /// Fait lire les photos par l'IA, puis cherche la carte lue dans le catalogue. L'IA propose,
    /// l'utilisateur confirme : rien n'est appliqué à la carte sans « Utiliser cette carte ».
    /// </summary>
    [RelayCommand]
    private Task ReconnaitreAsync() => ExecuterAsync("Reconnaissance par IA", async annulation =>
    {
        if (Selection is not { } article)
        {
            return;
        }

        Message = "Lecture des photos par l'IA en cours…";
        var proposition = await IdentifierAsync(article, annulation);
        if (proposition is null)
        {
            Message = article.EstPiece
                ? "L'IA n'a pas reconnu de pièce sur ces photos : renseignez-la à la main."
                : article.EstScelle
                ? "L'IA n'a pas reconnu de produit sur ces photos : cherchez-le par son nom."
                : "L'IA n'a pas reconnu de carte sur ces photos : cherchez-la à la main.";
            return;
        }

        // L'IA dit si c'est une carte ou un produit scellé : la fiche suit, comme pour le jeu.
        if (proposition.ProduitScelle is { } scelle && scelle != article.EstScelle)
        {
            article.EstScelle = scelle;
        }

        if (article.EstScelle)
        {
            await ReconnaitreProduitAsync(article, proposition, annulation);
            return;
        }

        _articleLuParIa = article;
        _nomLatinLuParIa = proposition.NomLatin;
        var deplacee = ChangerDeJeuSiBesoin(article, proposition.JeuLu) ? $" C'est {Genre(article)} : elle passe dans la section {article.Jeu.Nom()}." : "";
        if (deplacee.Length > 0)
        {
            JeuCourant = article.Jeu;
        }
        if (proposition.Langue is { } langue && Langues.Contains(langue))
        {
            article.Langue = langue;
        }

        article.AppliquerGradation(proposition.Gradation);
        if (proposition.PremiereEdition is { } premiereEdition)
        {
            article.PremiereEdition = premiereEdition;
        }
        var paralleleLu = article.AppliquerTirage(proposition.Numerotation, proposition.Parallele, _sources[article.Jeu].AvecCatalogue);
        var tirageLu = (proposition.Numerotation is null ? "" : $" Numérotation lue : {proposition.Numerotation}.")
            + (paralleleLu is null ? "" : article.EstPiece
                ? $" Qualité de frappe lue : « {paralleleLu} », à vérifier."
                : $" Parallèle proposé d'après les couleurs : « {paralleleLu} », à vérifier.");
        var gradeeLue = tirageLu + deplacee + (proposition.Gradation is null ? "" : $" {(article.EstPiece ? "Pièce" : "Carte")} gradée {article.LibelleGradation} lue sur l'étiquette : relevez les prix eBay pour cette note.");

        var hesitation = proposition.Confiance < _reglages.Ia.ConfianceMinimale ? "L'IA hésite. " : "";
        if (!_sources[article.Jeu].AvecCatalogue)
        {
            // Aucun catalogue pour confirmer : la lecture remplit la fiche, à relire par l'utilisateur.
            // Pour une carte dont le nom n'est pas en alphabet latin, c'est le nom latin qui sert à l'annonce.
            article.Nom = proposition.NomLatin ?? proposition.Nom;
            article.Numero = proposition.Numero ?? "";
            article.Extension = proposition.Extension ?? "";
            await EnregistrerAsync(article, annulation);
            Message = article.EstPiece
                ? $"{hesitation}L'IA a rempli la fiche (confiance {proposition.Confiance:P0}) : relisez la pièce, l'année, le pays et la qualité, choisissez l'état, puis relevez les prix eBay ou saisissez le prix.{gradeeLue}"
                : $"{hesitation}L'IA a rempli la fiche (confiance {proposition.Confiance:P0}) : relisez le nom, le numéro et la collection, puis saisissez le prix.{gradeeLue}";
            return;
        }

        var (texte, trouves) = await ChercherLectureAsync(article.Jeu, proposition, article.Langue, annulation);
        TexteRecherche = texte;
        AfficherResultats(article.Jeu, trouves);

        var nomLu = proposition.NomLatin is null ? proposition.Nom : $"{proposition.NomLatin} ({proposition.Nom})";
        var lecture = $"{nomLu} {proposition.Numero}".Trim();
        var doute = proposition.Confiance < _reglages.Ia.ConfianceMinimale ? "L'IA hésite. " : "";
        Message = Resultats.Count == 0
            ? $"{doute}L'IA a lu « {lecture} » (confiance {proposition.Confiance:P0}), mais le catalogue ne la trouve pas : corrigez la recherche."
            : $"{doute}L'IA a lu « {lecture} » (confiance {proposition.Confiance:P0}). Comparez avec l'image, puis « Utiliser cette carte ».{gradeeLue}";
    });

    /// <summary>Suite de la lecture par l'IA pour un produit scellé : recherche dans le catalogue des produits.</summary>
    private async Task ReconnaitreProduitAsync(ArticleViewModel article, PropositionIdentification proposition, CancellationToken annulation)
    {
        if (ChangerDeJeuSiBesoin(article, proposition.JeuLu))
        {
            JeuCourant = article.Jeu;
        }

        if (proposition.Langue is { } langue && Langues.Contains(langue))
        {
            article.Langue = langue;
        }

        var doute = proposition.Confiance < _reglages.Ia.ConfianceMinimale ? "L'IA hésite. " : "";
        if (!CatalogueScelle.Couvre(article.Jeu))
        {
            article.Nom = proposition.Nom;
            article.Extension = proposition.Extension ?? "";
            await EnregistrerAsync(article, annulation);
            Message = $"{doute}L'IA a lu le produit « {proposition.Nom} » (confiance {proposition.Confiance:P0}) : pas de catalogue pour ce jeu, relisez la fiche et saisissez le prix.";
            return;
        }

        TexteRecherche = proposition.Nom;
        AfficherResultats(article.Jeu, await _scelles.RechercherAsync(article.Jeu, proposition.Nom, annulation));
        Message = Resultats.Count == 0
            ? $"{doute}L'IA a lu le produit « {proposition.Nom} » (confiance {proposition.Confiance:P0}), mais le catalogue ne le trouve pas : corrigez la recherche."
            : $"{doute}L'IA a lu le produit « {proposition.Nom} » (confiance {proposition.Confiance:P0}). Vérifiez le produit et sa langue, puis « Utiliser ce produit ».";
    }

    /// <summary>
    /// Cherche dans le catalogue la carte lue par l'IA, de la recherche la plus précise à la plus
    /// large. Renvoie aussi le texte de la dernière recherche tentée.
    /// </summary>
    private async Task<(string Texte, IReadOnlyList<ResultatRecherche> Trouves)> ChercherLectureAsync(
        Jeu jeu, PropositionIdentification proposition, string? langue, CancellationToken annulation)
    {
        // One Piece se cherche par numéro. Pokémon par nom et numéro complet : « 225/214 » dit aussi
        // la taille de l'extension, ce qui désigne la carte même si le nom est écrit autrement.
        var numero = proposition.Numero?.Split('/')[0];
        var texte = jeu == Jeu.OnePiece && numero is not null ? numero : $"{proposition.Nom} {proposition.Numero}".Trim();
        var trouves = await _sources[jeu].RechercherAsync(texte, langue, annulation);
        if (trouves.Count == 0 && texte != proposition.Nom)
        {
            texte = proposition.Nom;
            trouves = await _sources[jeu].RechercherAsync(texte, langue, annulation);
        }

        // Carte japonaise absente du catalogue japonais : dernier essai dans le catalogue français,
        // avec le nom latin, pour au moins retrouver la carte équivalente.
        if (trouves.Count == 0 && proposition.NomLatin is { } nomLatin)
        {
            texte = $"{nomLatin} {proposition.Numero}".Trim();
            trouves = await _sources[jeu].RechercherAsync(texte, "Français", annulation);
        }

        return (texte, trouves);
    }

    /// <summary>
    /// Range la carte dans le jeu reconnu par l'IA s'il diffère du sien. Les dossiers étant propres à
    /// un jeu, la carte quitte alors son dossier. Vrai si la carte a changé de jeu.
    /// </summary>
    private static bool ChangerDeJeuSiBesoin(ArticleViewModel carte, Jeu? jeuLu)
    {
        if (jeuLu is not { } jeu || jeu == carte.Jeu)
        {
            return false;
        }

        carte.Jeu = jeu;
        carte.DossierId = null;
        return true;
    }

    private async Task ChercherAsync(Jeu jeu, string texte, string? langue, CancellationToken annulation) =>
        AfficherResultats(jeu, await _sources[jeu].RechercherAsync(texte, langue, annulation));

    private void AfficherResultats(Jeu jeu, IReadOnlyList<ResultatRecherche> trouves)
    {
        Resultats.Clear();
        foreach (var resultat in trouves)
        {
            Resultats.Add(resultat);
        }

        ResultatChoisi = Resultats.FirstOrDefault();
        _journal.LogInformation("Recherche {Jeu} : {Nombre} résultat(s)", jeu, Resultats.Count);
    }

    [RelayCommand]
    private Task UtiliserCarteAsync() => ExecuterAsync("Identification", async annulation =>
    {
        if (Selection is not { } article || ResultatChoisi is not { } resultat)
        {
            Message = "Choisissez d'abord une carte dans les résultats.";
            return;
        }

        var fiche = await ObtenirFicheAsync(resultat.Jeu, resultat.Identifiant, annulation);
        if (fiche is null)
        {
            Message = "Cette carte n'existe plus dans le catalogue.";
            return;
        }

        AppliquerFicheLue(article, fiche, ReferenceEquals(_articleLuParIa, article) ? _nomLatinLuParIa : null);
        await EnregistrerAsync(article, annulation);
        _ = ChargerImageAsync(article.Article.UrlImage);
        _ = ChargerImagesVersionsAsync(article);
        Message = article.EstScelle
            ? fiche.Cotes.Count == 0
                ? "Produit identifié, mais Cardmarket ne donne pas de prix pour lui : saisissez le prix à la main."
                : "Produit identifié, cote Cardmarket relevée. Indiquez la quantité à vendre."
            : fiche.Cotes.Count == 0
            ? "Carte identifiée, mais aucune cote disponible : saisissez le prix à la main."
            : article.APlusieursVersions
                ? $"Carte identifiée. Elle existe en {article.Versions.Count} versions : la plus chère est présélectionnée, vérifiez que c'est bien la vôtre."
                : $"Carte identifiée, {fiche.Cotes.Count} cote(s) relevée(s). Cochez celles qui correspondent à votre version.";

        // La carte a été lue sur photo : l'IA enchaîne sur le choix de la version, à confirmer ensuite.
        if (article.APlusieursVersions && ReferenceEquals(_articleLuParIa, article) && article.Photos.Count > 0)
        {
            await ComparerVersionsAsync(article, annulation);
        }
    });

    /// <summary>Applique une fiche du catalogue à la carte, avec ce que l'IA a pu lire en plus sur la photo.</summary>
    private static void AppliquerFicheLue(ArticleViewModel article, FicheCarte fiche, string? nomLatin)
    {
        article.AppliquerFiche(fiche);

        // Fiche du catalogue japonais : la carte est japonaise, même si la langue n'avait pas été choisie.
        if (fiche.Identifiant.StartsWith(SourceTcgdex.PrefixeJaponais, StringComparison.Ordinal))
        {
            article.Langue = "Japonais";
        }

        // Nom resté entièrement en japonais (catalogue sans équivalent français) : l'annonce a besoin
        // d'un nom lisible, et l'IA l'a donné en lisant la photo.
        if (nomLatin is not null && AnalyseTcgdex.EstEnJaponais(article.Nom) && !article.Nom.Any(char.IsAsciiLetter))
        {
            article.Nom = $"{nomLatin} {article.Nom}";
        }
    }

    [RelayCommand]
    private Task TrouverVersionAsync() => ExecuterAsync("Choix de version par IA", async annulation =>
    {
        if (Selection is { APlusieursVersions: true } article)
        {
            await ComparerVersionsAsync(article, annulation);
        }
    });

    /// <summary>
    /// Fait comparer les photos aux images de référence des versions, et présélectionne la plus proche.
    /// Renvoie la confiance de l'IA dans son choix ; null si elle n'a reconnu aucune version.
    /// </summary>
    private async Task<double?> ComparerVersionsAsync(ArticleViewModel article, CancellationToken annulation)
    {
        Message = "Comparaison de votre photo avec les versions de la carte…";
        var dossier = Path.Combine(_dossiers.Cache, "versions");
        Directory.CreateDirectory(dossier);
        var candidates = new List<ImageVersion>();
        foreach (var version in article.Versions.Where(v => v.UrlImage is not null))
        {
            var chemin = Path.Combine(dossier, version.Cle + ".jpg");
            if (!File.Exists(chemin))
            {
                // Image en grande taille : la comparaison se joue sur des détails d'illustration.
                var octets = await _http.GetByteArrayAsync(version.UrlImage!.Replace("_400w.", "_in_1000x1000."), annulation);
                await File.WriteAllBytesAsync(chemin, octets, annulation);
            }

            candidates.Add(new ImageVersion(version.Cle, version.Libelle, chemin));
        }

        var choix = await _identificateur.ChoisirVersionAsync([.. article.Photos], candidates, annulation);
        var trouvee = choix is null ? null : article.Versions.FirstOrDefault(v => v.Cle == choix.Cle);
        if (trouvee is null || choix is null)
        {
            Message = "L'IA n'a reconnu aucune des versions : choisissez la vôtre à la main.";
            return null;
        }

        article.VersionChoisie = trouvee;
        await EnregistrerAsync(article, annulation);
        var doute = choix.Confiance < _reglages.Ia.ConfianceMinimale ? "L'IA hésite. " : "";
        Message = $"{doute}Version reconnue par l'IA : « {trouvee.Libelle} » (confiance {choix.Confiance:P0}). Vérifiez avec l'image : le prix en dépend.";
        return choix.Confiance;
    }

    /// <summary>Charge les vignettes des versions ; chaque image n'est téléchargée qu'une fois par session.</summary>
    private async Task ChargerImagesVersionsAsync(ArticleViewModel article)
    {
        foreach (var version in article.Versions.Where(v => v.Image is null && v.UrlImage is not null).ToList())
        {
            try
            {
                if (!_vignettes.TryGetValue(version.UrlImage!, out var image))
                {
                    using var flux = new MemoryStream(await _http.GetByteArrayAsync(version.UrlImage));
                    image = new Bitmap(flux);
                    _vignettes[version.UrlImage!] = image;
                }

                version.Image = image;
            }
            catch (Exception erreur) when (erreur is HttpRequestException or OperationCanceledException or ArgumentException or InvalidOperationException)
            {
                _journal.LogDebug(erreur, "Vignette de version indisponible");
            }
        }
    }

    [RelayCommand]
    private Task ActualiserCotesAsync() => ExecuterAsync("Actualisation des cotes", async annulation =>
    {
        if (Selection is { } sansCatalogue && !AvecCatalogue(sansCatalogue))
        {
            Message = "Ce type de carte n'a pas de cote de catalogue : utilisez « Relever les prix eBay ».";
            return;
        }

        if (Selection is not { } article || string.IsNullOrEmpty(article.Article.IdentifiantCarte))
        {
            Message = "Identifiez d'abord la carte.";
            return;
        }

        var fiche = await ObtenirFicheAsync(article.Jeu, article.Article.IdentifiantCarte, annulation);
        if (fiche is null)
        {
            Message = "Cette carte n'existe plus dans le catalogue.";
            return;
        }

        article.RemplacerCotes(fiche, conserverChoix: true);
        await EnregistrerAsync(article, annulation);
        _ = ChargerImageAsync(article.Article.UrlImage);
        _ = ChargerImagesVersionsAsync(article);
        Message = article.APlusieursVersions
            ? $"Cotes actualisées. Cette carte existe en {article.Versions.Count} versions : vérifiez la vôtre."
            : "Cotes actualisées.";
    });

    /// <summary>Relève les annonces en cours sur eBay pour la carte affichée et en fait une cote.</summary>
    [RelayCommand]
    private Task ReleverEbayAsync() => ExecuterAsync("Relevé des prix eBay", async annulation =>
    {
        if (Selection is not { } article)
        {
            return;
        }

        var releve = await _cotesEbay.ReleverAsync(article.VersArticle(), annulation);
        article.DefinirCoteEbay(releve.Cote);
        CotesVisibles = true;
        if (article.Article.Id != 0 || article.EstIdentifiee)
        {
            await EnregistrerAsync(article, annulation);
        }

        var essai = releve.BacASable ? " Attention : bac à sable, ces prix sont fictifs." : "";
        Message = releve.Cote is null
            ? $"eBay : {releve.AnnoncesTrouvees} annonce(s) pour « {releve.Recherche} », aucune ne correspond à cette carte à l'unité.{essai}"
            : $"eBay : {releve.AnnoncesRetenues} annonce(s) retenue(s) sur {releve.AnnoncesTrouvees} pour « {releve.Recherche} ». Ce sont des prix demandés, pas des prix de vente.{essai}";
    });

    [RelayCommand]
    private Task AjouterPhotosAsync() => ExecuterAsync("Ajout de photos", async annulation =>
    {
        if (Selection is not { } article || Interactions is null)
        {
            return;
        }

        var choisies = await Interactions.ChoisirPhotosAsync();
        foreach (var origine in choisies)
        {
            // Copie dans le dossier de l'application : l'annonce reste complète si l'original est déplacé.
            var copie = Path.Combine(_dossiers.Photos, Guid.NewGuid().ToString("N") + Path.GetExtension(origine));
            await using (var source = File.OpenRead(origine))
            await using (var destination = File.Create(copie))
            {
                await source.CopyToAsync(destination, annulation);
            }

            article.Photos.Add(copie);
        }

        if (choisies.Count > 0)
        {
            article.EstModifie = true;
            await EnregistrerAsync(article, annulation);
            Message = $"{choisies.Count} photo(s) ajoutée(s).";
        }
    });

    /// <summary>
    /// Retire une photo de la carte affichée. Seule la copie faite par l'application est supprimée :
    /// la photo d'origine, là où l'utilisateur l'avait prise, n'est jamais touchée.
    /// </summary>
    [RelayCommand]
    private Task RetirerPhotoAsync(string? chemin) => ExecuterAsync("Retrait d'une photo", async annulation =>
    {
        if (Selection is not { } article || chemin is null || !article.Photos.Remove(chemin))
        {
            return;
        }

        if (chemin.StartsWith(_dossiers.Photos, StringComparison.OrdinalIgnoreCase) && File.Exists(chemin))
        {
            File.Delete(chemin);
        }

        await EnregistrerAsync(article, annulation);
        Message = article.Photos.Count == 0
            ? "Photo retirée. La carte n'a plus de photo : ajoutez-en une avant de publier."
            : $"Photo retirée. Il en reste {article.Photos.Count}.";
    });

    [RelayCommand]
    private void ReprendrePrixConseille()
    {
        if (Selection is { PrixConseille: { } prix } article)
        {
            article.PrixRetenu = prix;
        }
    }

    [RelayCommand]
    private void RegenererAnnonce() => Selection?.RegenererAnnonce(forcer: true);

    /// <summary>
    /// Montre dans le navigateur la description de la carte affichée telle qu'elle partira vers eBay,
    /// modèle HTML des Réglages appliqué.
    /// </summary>
    [RelayCommand]
    private Task ApercuEbayAsync() => ExecuterAsync("Aperçu eBay", async annulation =>
    {
        if (Selection is not { } article || Interactions is null)
        {
            return;
        }

        var contenu = article.VersArticle();
        var chemin = Path.Combine(_dossiers.Cache, "apercu-ebay.html");
        var page = $"""
            <!DOCTYPE html>
            <html lang="fr"><head><meta charset="utf-8"><title>Aperçu eBay</title></head>
            <body style="margin:24px">{ExportEbay.DescriptionEbay(contenu, _reglages.AnnonceEbay.ModeleDescription)}</body></html>
            """;
        await File.WriteAllTextAsync(chemin, page, new UTF8Encoding(false), annulation);
        Message = await Interactions.OuvrirLienAsync(new Uri(chemin))
            ? "Aperçu de la description eBay ouvert dans le navigateur. Le modèle se modifie dans les Réglages."
            : $"Le navigateur ne s'est pas ouvert ; l'aperçu est dans {chemin}.";
    });

    [RelayCommand]
    private Task PreparerVintedAsync() => ExecuterAsync("Préparation pour Vinted", async annulation =>
    {
        if (Selection is not { } article || Interactions is null)
        {
            return;
        }

        var contenu = article.VersArticle();
        if (!ExportEbay.EstExportable(contenu))
        {
            Message = "Pour préparer l'annonce Vinted, il faut un titre et un prix.";
            return;
        }

        await EnregistrerAsync(article, annulation);

        // Un dossier ne contenant que les photos de cette carte, sous des noms lisibles et dans
        // l'ordre : c'est lui que l'utilisateur fait glisser dans le formulaire. Il est refait à
        // chaque préparation, donc jamais plus d'une carte à la fois sur le disque.
        var dossier = Path.Combine(_dossiers.Vinted, $"carte-{contenu.Id}");
        if (Directory.Exists(_dossiers.Vinted))
        {
            Directory.Delete(_dossiers.Vinted, recursive: true);
        }

        Directory.CreateDirectory(dossier);
        var rang = 0;
        foreach (var photo in contenu.Photos.Where(File.Exists))
        {
            rang++;
            File.Copy(photo, Path.Combine(dossier, $"photo-{rang:00}{Path.GetExtension(photo)}"));
        }

        Interactions.AfficherAssistantVinted(new AssistantVintedViewModel(
            article.Resume,
            GenerateurAnnonce.ChampsVinted(contenu),
            GenerateurAnnonce.FicheVinted(contenu),
            dossier,
            rang,
            Interactions));
        Message = "Panneau Vinted ouvert : suivez ses étapes à côté de la page de vente.";
    });

    [RelayCommand]
    private Task ExporterEbayAsync() => ExecuterAsync("Export eBay", async annulation =>
    {
        if (Interactions is null)
        {
            return;
        }

        // Toutes les cartes complètes (titre et prix) pas encore exportées, toutes sections et tous
        // dossiers confondus. Elles sont ensuite marquées « exportée » : un second export ne recrée
        // pas les mêmes brouillons sur eBay.
        var completes = _toutes.Where(a => !a.EstExportee && ExportEbay.EstExportable(a.VersArticle())).ToList();
        // Pas d'export sans catégorie eBay : une pièce sans catégorie dans sa fiche n'en a aucune, la
        // catégorie par défaut étant celle des cartes.
        var sansCategorie = completes.Where(a => _reglages.CategoriePour(a.VersArticle()).Length == 0).ToList();
        var piecesEcartees = sansCategorie.Count;
        var aExporter = completes.Except(sansCategorie).ToList();
        var avisPieces = piecesEcartees == 0
            ? ""
            : $" {piecesEcartees} pièce(s) non exportée(s) : choisissez d'abord leur catégorie eBay dans leur fiche.";

        // Cartes identifiées mais laissées de côté faute de prix ou de titre : les nommer, sinon
        // l'utilisateur croit qu'elles sont parties, ou qu'elles sont déjà exportées.
        var incompletes = _toutes.Where(a => a is { EstExportee: false, EstIdentifiee: true } && !ExportEbay.EstExportable(a.VersArticle())).ToList();
        var avisIncompletes = incompletes.Count == 0
            ? ""
            : $" {incompletes.Count} carte(s) sans prix ou sans titre, non exportée(s) : {string.Join(", ", incompletes.Take(3).Select(a => $"« {a.Resume} »"))}{(incompletes.Count > 3 ? "…" : "")}.";
        if (aExporter.Count == 0)
        {
            if (piecesEcartees > 0)
            {
                Message = avisPieces.Trim();
                return;
            }

            Message = incompletes.Count > 0
                ? $"Rien à exporter.{avisIncompletes} Saisissez leur prix retenu pour les exporter."
                : _toutes.Any(a => a.EstExportee)
                    ? "Rien de nouveau à exporter : les cartes complètes l'ont déjà été. Pour en remettre une, décochez « Déjà exportée vers eBay » dans sa fiche."
                    : "Aucune carte à exporter : il faut un titre et un prix.";
            return;
        }

        // L'heure dans le nom : un export ne remplace pas celui du matin, qu'on importerait alors à sa place.
        var chemin = await Interactions.ChoisirFichierCsvAsync($"ebay-brouillons-{DateTime.Now:yyyy-MM-dd-HH'h'mm}.csv");
        if (chemin is null)
        {
            return;
        }

        try
        {
            await File.WriteAllTextAsync(chemin, ExportEbay.Generer(aExporter.Select(a => a.Article), _reglages.CategoriePour, _reglages.AnnonceEbay), new UTF8Encoding(false), annulation);
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
        {
            // Cas vécu : l'ancien export, resté ouvert dans un tableur, n'a pas pu être remplacé, et
            // c'est lui qui a été importé dans eBay. Le dire sans détour, et ne rien marquer exporté.
            Message = $"RIEN N'A ÉTÉ EXPORTÉ : « {Path.GetFileName(chemin)} » n'a pas pu être écrit. S'il existe déjà, il est sans doute ouvert dans un autre programme (Excel…) : fermez-le, ou exportez sous un autre nom. N'importez pas l'ancien fichier dans eBay.";
            _journal.LogWarning(erreur, "Export eBay : fichier impossible à écrire");
            return;
        }

        foreach (var article in aExporter)
        {
            article.EstExportee = true;
            await EnregistrerAsync(article, annulation);
        }

        Message = $"{aExporter.Count} brouillon(s) exporté(s) vers {chemin}.{avisPieces}{avisIncompletes}";
        _journal.LogInformation("Export eBay : {Nombre} article(s)", aExporter.Count);
    });

    partial void OnSelectionChanged(ArticleViewModel? oldValue, ArticleViewModel? newValue)
    {
        // On quitte une carte : ce qui restait à enregistrer part tout de suite, sans attendre le délai.
        if (oldValue is { EstModifie: true, AContenu: true } precedent && _toutes.Contains(precedent))
        {
            AnnulerEnregistrementPrevu(precedent);
            _ = EnregistrerEnArriereAsync(precedent);
        }

        if (newValue is not null)
        {
            PanneauReglages = null;
        }

        Resultats.Clear();
        ResultatChoisi = null;
        TexteRecherche = "";
        AideRecherche = newValue is null ? "" : AideDe(newValue);
        RechercheDisponible = newValue is null || AvecCatalogue(newValue);
        CotesVisibles = RechercheDisponible || newValue is { Cotes.Count: > 0 };
        SynchroniserDossierDeLaCarte();
        if (newValue is not null)
        {
            newValue.PropertyChanged -= SurChangementArticle;
            newValue.PropertyChanged += SurChangementArticle;
        }

        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= SurChangementArticle;
        }

        _ = ChargerImageAsync(newValue?.Article.UrlImage);
        if (newValue is not null)
        {
            _ = ChargerImagesVersionsAsync(newValue);
        }
    }

    partial void OnResultatChoisiChanged(ResultatRecherche? value)
    {
        // Aperçu de la carte du catalogue, pour la comparer à la sienne avant de la choisir.
        if (value?.UrlImage is { } url)
        {
            _ = ChargerImageAsync(url);
        }
    }

    private void SurChangementArticle(object? expediteur, System.ComponentModel.PropertyChangedEventArgs e)
    {
        // Changer de version change l'image de référence affichée.
        if (e.PropertyName == nameof(ArticleViewModel.VersionChoisie) && expediteur is ArticleViewModel versionnee)
        {
            _ = ChargerImageAsync(versionnee.Article.UrlImage);
        }

        if (e.PropertyName is nameof(ArticleViewModel.Jeu) or nameof(ArticleViewModel.EstScelle) && expediteur is ArticleViewModel article)
        {
            Resultats.Clear();
            ResultatChoisi = null;
            AideRecherche = AideDe(article);
            RechercheDisponible = AvecCatalogue(article);
            CotesVisibles = RechercheDisponible || article.Cotes.Count > 0;
        }
    }


    private async Task ChargerImageAsync(string? url)
    {
        // Une réponse tardive ne doit pas remplacer l'image demandée ensuite.
        var version = ++_versionImage;
        ImageReference = null;
        if (string.IsNullOrEmpty(url))
        {
            return;
        }

        try
        {
            var octets = await _http.GetByteArrayAsync(url);
            if (version == _versionImage)
            {
                using var flux = new MemoryStream(octets);
                ImageReference = new Bitmap(flux);
            }
        }
        catch (Exception erreur) when (erreur is HttpRequestException or OperationCanceledException or ArgumentException or InvalidOperationException)
        {
            _journal.LogDebug(erreur, "Image de référence indisponible");
        }
    }

    /// <summary>Exécute une opération utilisateur : une seule à la fois, bornée dans le temps, journalisée.</summary>
    /// <param name="delai">Durée maximale ; par défaut <see cref="DelaiOperation"/>.</param>
    private async Task ExecuterAsync(string operation, Func<CancellationToken, Task> action, TimeSpan? delai = null)
    {
        if (EstOccupe)
        {
            return;
        }

        EstOccupe = true;
        var chrono = Stopwatch.StartNew();
        using var portee = _journal.BeginScope(new Dictionary<string, object>
        {
            ["IdOperation"] = Guid.NewGuid().ToString("N"),
            ["Operation"] = operation,
        });
        try
        {
            using var annulation = new CancellationTokenSource(delai ?? DelaiOperation);
            await action(annulation.Token);
            _journal.LogInformation("Opération réussie en {DureeMs} ms", chrono.ElapsedMilliseconds);
        }
        catch (IdentificationException erreur)
        {
            Message = erreur.Message;
            _journal.LogWarning(erreur, "Identification par IA échouée après {DureeMs} ms", chrono.ElapsedMilliseconds);
        }
        catch (EbayException erreur)
        {
            // Le message est écrit pour l'utilisateur et ne contient ni clé ni jeton.
            Message = erreur.Message;
            _journal.LogWarning("Opération eBay échouée après {DureeMs} ms", chrono.ElapsedMilliseconds);
        }
        catch (Exception erreur) when (erreur is HttpRequestException or OperationCanceledException or JsonException)
        {
            Message = "La source de données ne répond pas ou a renvoyé une réponse inattendue. Réessayez dans un instant.";
            _journal.LogWarning(erreur, "Opération échouée (source externe) après {DureeMs} ms", chrono.ElapsedMilliseconds);
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException or DbUpdateException or System.Data.Common.DbException)
        {
            Message = "Lecture ou écriture impossible : " + erreur.Message;
            _journal.LogError(erreur, "Opération échouée (stockage local) après {DureeMs} ms", chrono.ElapsedMilliseconds);
        }
        finally
        {
            EstOccupe = false;
        }
    }
}
