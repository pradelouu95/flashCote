using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FlashCote.Bureau.ViewModels;

/// <summary>Modèle proposé dans la liste, avec la valeur transmise à Claude Code.</summary>
public sealed record ChoixModele(string Libelle, string Valeur);

/// <summary>
/// Écran de réglages : les valeurs sont éditées sur une copie et ne s'appliquent qu'à
/// l'enregistrement, après contrôle.
/// </summary>
public partial class ReglagesViewModel : ViewModelBase
{
    private readonly Reglages _reglages;
    private readonly string _cheminReglages;
    private readonly string _dossierCompteDedie;
    private readonly ServiceCompteClaudeCode _compte;
    private readonly ServiceCategoriesEbay _categories;
    private readonly Action _surEnregistrement;
    private readonly Action _surFermeture;
    private int _versionEtat;

    public ReglagesViewModel(
        Reglages reglages,
        string cheminReglages,
        string dossierCompteDedie,
        ServiceCompteClaudeCode compte,
        CompteEbayViewModel ebay,
        ServiceCategoriesEbay categories,
        Action surEnregistrement,
        Action surFermeture)
    {
        Ebay = ebay;
        _categories = categories;
        _reglages = reglages;
        _cheminReglages = cheminReglages;
        _dossierCompteDedie = dossierCompteDedie;
        _compte = compte;
        _surEnregistrement = surEnregistrement;
        _surFermeture = surFermeture;

        Modeles =
        [
            new ChoixModele("Sonnet — rapide, économe en quota", "sonnet"),
            new ChoixModele("Opus — plus précis, plus coûteux en quota", "opus"),
            new ChoixModele("Haiku — le plus rapide", "haiku"),
            new ChoixModele("Modèle par défaut de Claude Code", ""),
        ];
        if (Modeles.All(m => m.Valeur != reglages.Ia.Modele))
        {
            Modeles.Add(new ChoixModele(reglages.Ia.Modele, reglages.Ia.Modele));
        }

        Remplir(reglages);
    }

    public List<ChoixModele> Modeles { get; }

    /// <summary>Section « Compte eBay », qui enregistre ses clés de son côté.</summary>
    public CompteEbayViewModel Ebay { get; }

    public string DossierCompteDedie => _dossierCompteDedie;

    [ObservableProperty]
    public partial bool CompteDedie { get; set; }

    [ObservableProperty]
    public partial string EtatCompte { get; set; } = "Vérification du compte…";

    [ObservableProperty]
    public partial bool CompteConnecte { get; set; }

    [ObservableProperty]
    public partial ChoixModele? Modele { get; set; }

    [ObservableProperty]
    public partial decimal? DelaiSecondes { get; set; }

    [ObservableProperty]
    public partial decimal? ConfianceMinimalePourcent { get; set; }

    [ObservableProperty]
    public partial decimal? PoidsCardmarket { get; set; }

    [ObservableProperty]
    public partial decimal? PoidsTcgplayer { get; set; }

    [ObservableProperty]
    public partial decimal? PoidsEbay { get; set; }

    [ObservableProperty]
    public partial decimal? EcartMaxPourcent { get; set; }

    [ObservableProperty]
    public partial decimal? PrixMinimum { get; set; }

    [ObservableProperty]
    public partial decimal? TauxUsdEurSecours { get; set; }

    [ObservableProperty]
    public partial decimal? CoefficientNeuf { get; set; }

    [ObservableProperty]
    public partial decimal? CoefficientQuasiNeuf { get; set; }

    [ObservableProperty]
    public partial decimal? CoefficientExcellent { get; set; }

    [ObservableProperty]
    public partial decimal? CoefficientBon { get; set; }

    [ObservableProperty]
    public partial decimal? CoefficientJoue { get; set; }

    [ObservableProperty]
    public partial decimal? CoefficientAbime { get; set; }

    /// <summary>Identifiant de la catégorie eBay par défaut, pour les fiches qui n'en désignent pas.</summary>
    [ObservableProperty]
    public partial string CategorieEbay { get; set; } = "";

    [ObservableProperty]
    public partial string RechercheCategorie { get; set; } = "";

    /// <summary>Catégories d'eBay qui répondent à la recherche.</summary>
    public ObservableCollection<CategorieTrouvee> CategoriesTrouvees { get; } = [];

    /// <summary>Proposition cliquée : elle devient la catégorie par défaut.</summary>
    [ObservableProperty]
    public partial CategorieTrouvee? CategorieChoisie { get; set; }

    [ObservableProperty]
    public partial bool RechercheCategorieEnCours { get; set; }

    [ObservableProperty]
    public partial string MessageCategories { get; set; } = "";

    partial void OnCategorieChoisieChanged(CategorieTrouvee? value)
    {
        if (value is not null)
        {
            CategorieEbay = value.Identifiant;
            MessageCategories = $"Catégorie par défaut : {value.Affichage}. Cliquez sur « Enregistrer » pour l'appliquer.";
        }
    }

    /// <summary>Cherche parmi toutes les catégories d'eBay France, téléchargées au premier usage.</summary>
    [RelayCommand]
    private Task ChercherCategorieAsync() => AvecCategoriesAsync(async annulation =>
    {
        if (RechercheCategorie.Trim().Length == 0)
        {
            MessageCategories = "Saisissez quelques mots : « cartes à l'unité », « pièces euro »…";
            return;
        }

        var trouvees = ServiceCategoriesEbay.Filtrer(await _categories.ObtenirAsync(annulation), RechercheCategorie);
        CategoriesTrouvees.Clear();
        foreach (var categorie in trouvees)
        {
            CategoriesTrouvees.Add(categorie);
        }

        MessageCategories = trouvees.Count == 0
            ? "Aucune catégorie eBay ne contient ces mots : essayez d'autres mots, ou moins de mots."
            : "Cliquez sur une proposition pour en faire la catégorie par défaut.";
    });

    /// <summary>Télécharge de nouveau la liste des catégories, qu'eBay fait évoluer de temps en temps.</summary>
    [RelayCommand]
    private Task MettreAJourCategoriesAsync() => AvecCategoriesAsync(async annulation =>
    {
        var toutes = await _categories.TelechargerAsync(annulation);
        MessageCategories = $"Liste des catégories mise à jour : {toutes.Count} catégories d'eBay France.";
    });

    private async Task AvecCategoriesAsync(Func<CancellationToken, Task> action)
    {
        RechercheCategorieEnCours = true;
        MessageCategories = "Lecture des catégories d'eBay…";
        try
        {
            using var annulation = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            await action(annulation.Token);
        }
        catch (EbayException erreur)
        {
            MessageCategories = erreur.Message;
        }
        catch (Exception erreur) when (erreur is System.Net.Http.HttpRequestException or OperationCanceledException)
        {
            MessageCategories = "eBay ne répond pas : vérifiez votre connexion et réessayez.";
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
        {
            MessageCategories = "La liste des catégories n'a pas pu être enregistrée sur ce poste : " + erreur.Message;
        }
        finally
        {
            RechercheCategorieEnCours = false;
        }
    }

    /// <summary>Lieu de l'objet recopié dans chaque brouillon eBay ; vide, il se remplit dans eBay.</summary>
    [ObservableProperty]
    public partial string LieuEbay { get; set; } = "";

    [ObservableProperty]
    public partial bool RetoursEbayAcceptes { get; set; }

    [ObservableProperty]
    public partial decimal? DelaiExpeditionEbay { get; set; }

    /// <summary>Modèle HTML de la description des annonces eBay ; vide, la description part en texte simple.</summary>
    [ObservableProperty]
    public partial string ModeleDescriptionEbay { get; set; } = "";

    /// <summary>Champs utilisables dans le modèle, un par ligne, pour l'aide affichée sous la zone de saisie.</summary>
    public string ChampsModeleEbay { get; } =
        string.Join(Environment.NewLine, ModeleDescription.Champs.Select(c => $"{c.Champ} : {c.Role}"));

    [RelayCommand]
    private void RemettreModeleEbayParDefaut() => ModeleDescriptionEbay = ModeleDescription.ParDefaut;

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    /// <summary>Dossier de connexion correspondant au choix affiché, enregistré ou non.</summary>
    private string DossierConnexion => CompteDedie ? _dossierCompteDedie : "";

    [RelayCommand]
    private async Task VerifierCompteAsync()
    {
        // Une réponse tardive ne doit pas remplacer l'état du compte choisi ensuite.
        var version = ++_versionEtat;
        EtatCompte = "Vérification du compte…";
        using var annulation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var etat = await _compte.ObtenirEtatAsync(DossierConnexion, annulation.Token);
        if (version == _versionEtat)
        {
            EtatCompte = etat.Affichage;
            CompteConnecte = etat.Connecte;
        }
    }

    [RelayCommand]
    private void SeConnecter()
    {
        Message = _compte.OuvrirConnexion(DossierConnexion)
            ? "Une fenêtre de terminal s'est ouverte : terminez la connexion dans votre navigateur, puis cliquez sur « Vérifier le compte »."
            : "Impossible d'ouvrir le terminal de connexion.";
    }

    [RelayCommand]
    private void RetablirDefauts()
    {
        var compteDedie = CompteDedie;
        Remplir(new Reglages());
        CompteDedie = compteDedie;
        Message = "Valeurs par défaut rétablies à l'écran : cliquez sur « Enregistrer » pour les appliquer.";
    }

    [RelayCommand]
    private void Enregistrer()
    {
        if (Controler() is { } erreur)
        {
            Message = erreur;
            return;
        }

        _reglages.Ia.DossierConnexion = DossierConnexion;
        _reglages.Ia.Modele = Modele!.Valeur;
        _reglages.Ia.DelaiSecondes = (int)DelaiSecondes!.Value;
        _reglages.Ia.ConfianceMinimale = (double)(ConfianceMinimalePourcent!.Value / 100m);
        _reglages.PoidsSources[SourceCote.Cardmarket] = PoidsCardmarket!.Value;
        _reglages.PoidsSources[SourceCote.Tcgplayer] = PoidsTcgplayer!.Value;
        _reglages.PoidsSources[SourceCote.Ebay] = PoidsEbay!.Value;
        _reglages.EcartMaxPourcent = EcartMaxPourcent!.Value;
        _reglages.PrixMinimum = PrixMinimum!.Value;
        _reglages.TauxUsdEurSecours = TauxUsdEurSecours!.Value;
        _reglages.CoefficientsEtat[EtatCarte.Neuf] = CoefficientNeuf!.Value;
        _reglages.CoefficientsEtat[EtatCarte.QuasiNeuf] = CoefficientQuasiNeuf!.Value;
        _reglages.CoefficientsEtat[EtatCarte.Excellent] = CoefficientExcellent!.Value;
        _reglages.CoefficientsEtat[EtatCarte.Bon] = CoefficientBon!.Value;
        _reglages.CoefficientsEtat[EtatCarte.Joue] = CoefficientJoue!.Value;
        _reglages.CoefficientsEtat[EtatCarte.Abime] = CoefficientAbime!.Value;
        _reglages.CategorieEbay = CategorieEbay.Trim();

        _reglages.AnnonceEbay.Lieu = LieuEbay.Trim();
        _reglages.AnnonceEbay.RetoursAcceptes = RetoursEbayAcceptes;
        _reglages.AnnonceEbay.DelaiExpeditionJours = (int)(DelaiExpeditionEbay ?? 3m);
        _reglages.AnnonceEbay.ModeleDescription = ModeleDescriptionEbay.Trim();

        try
        {
            MagasinReglages.Enregistrer(_cheminReglages, _reglages);
        }
        catch (Exception erreurEcriture) when (erreurEcriture is IOException or UnauthorizedAccessException)
        {
            Message = "Les réglages s'appliquent, mais n'ont pas pu être écrits sur le disque : " + erreurEcriture.Message;
            _surEnregistrement();
            return;
        }

        _surEnregistrement();
        _surFermeture();
    }

    [RelayCommand]
    private void Annuler() => _surFermeture();

    partial void OnCompteDedieChanged(bool value) => _ = VerifierCompteAsync();

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        // Un message d'erreur ne doit pas rester affiché une fois la saisie corrigée.
        if (e.PropertyName is not (nameof(Message) or nameof(EtatCompte) or nameof(CompteConnecte)) && Message.Length > 0)
        {
            Message = "";
        }
    }

    /// <summary>Renvoie le premier problème de saisie, ou null si tout est valide.</summary>
    private string? Controler()
    {
        var obligatoires = new (string Nom, decimal? Valeur)[]
        {
            ("Délai", DelaiSecondes), ("Seuil de doute", ConfianceMinimalePourcent),
            ("Poids Cardmarket", PoidsCardmarket), ("Poids TCGplayer", PoidsTcgplayer), ("Poids eBay", PoidsEbay),
            ("Écart maximal", EcartMaxPourcent), ("Prix minimum", PrixMinimum), ("Taux de secours", TauxUsdEurSecours),
            ("Coefficient Neuf", CoefficientNeuf), ("Coefficient Quasi neuf", CoefficientQuasiNeuf),
            ("Coefficient Excellent", CoefficientExcellent), ("Coefficient Bon", CoefficientBon),
            ("Coefficient Joué", CoefficientJoue), ("Coefficient Abîmé", CoefficientAbime),
        };
        if (obligatoires.FirstOrDefault(o => o.Valeur is null) is { Nom: not null } manquant)
        {
            return $"« {manquant.Nom} » doit être renseigné.";
        }

        if (Modele is null)
        {
            return "Choisissez un modèle.";
        }

        if (PoidsCardmarket + PoidsTcgplayer + PoidsEbay <= 0)
        {
            return "Au moins une source doit avoir un poids supérieur à zéro.";
        }

        if (TauxUsdEurSecours <= 0)
        {
            return "Le taux de secours doit être supérieur à zéro.";
        }

        return CategorieEbay.Trim() is { Length: > 0 } categorie && categorie.All(char.IsAsciiDigit)
            ? null
            : "La catégorie eBay par défaut est un nombre, par exemple 183454 : cherchez-la ci-dessous ou saisissez son identifiant.";
    }

    private void Remplir(Reglages source)
    {
        CompteDedie = !string.IsNullOrWhiteSpace(source.Ia.DossierConnexion);
        Modele = Modeles.FirstOrDefault(m => m.Valeur == source.Ia.Modele) ?? Modeles[0];
        DelaiSecondes = source.Ia.DelaiSecondes;
        ConfianceMinimalePourcent = Math.Round((decimal)source.Ia.ConfianceMinimale * 100m);
        PoidsCardmarket = source.PoidsSources.GetValueOrDefault(SourceCote.Cardmarket);
        PoidsTcgplayer = source.PoidsSources.GetValueOrDefault(SourceCote.Tcgplayer);
        PoidsEbay = source.PoidsSources.GetValueOrDefault(SourceCote.Ebay);
        EcartMaxPourcent = source.EcartMaxPourcent;
        PrixMinimum = source.PrixMinimum;
        TauxUsdEurSecours = source.TauxUsdEurSecours;
        CoefficientNeuf = source.CoefficientsEtat.GetValueOrDefault(EtatCarte.Neuf, 1m);
        CoefficientQuasiNeuf = source.CoefficientsEtat.GetValueOrDefault(EtatCarte.QuasiNeuf, 1m);
        CoefficientExcellent = source.CoefficientsEtat.GetValueOrDefault(EtatCarte.Excellent, 1m);
        CoefficientBon = source.CoefficientsEtat.GetValueOrDefault(EtatCarte.Bon, 1m);
        CoefficientJoue = source.CoefficientsEtat.GetValueOrDefault(EtatCarte.Joue, 1m);
        CoefficientAbime = source.CoefficientsEtat.GetValueOrDefault(EtatCarte.Abime, 1m);
        CategorieEbay = source.CategorieEbay;
        LieuEbay = source.AnnonceEbay.Lieu;
        RetoursEbayAcceptes = source.AnnonceEbay.RetoursAcceptes;
        DelaiExpeditionEbay = source.AnnonceEbay.DelaiExpeditionJours;
        ModeleDescriptionEbay = source.AnnonceEbay.ModeleDescription;
    }
}
