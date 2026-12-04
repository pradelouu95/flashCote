using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using FlashCote.Coeur.Modele;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace FlashCote.Bureau.ViewModels;

public enum TypeDossier
{
    /// <summary>Toutes les cartes de la section.</summary>
    Toutes,

    /// <summary>Les cartes qui ne sont rangées dans aucun dossier.</summary>
    SansDossier,

    /// <summary>Dossier créé par l'utilisateur.</summary>
    Reel,
}

/// <summary>Entrée de la liste des dossiers d'une section, avec son nombre de cartes.</summary>
public partial class DossierViewModel(TypeDossier type, int? id, string nom) : ViewModelBase
{
    public TypeDossier Type => type;
    public int? Id => id;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Affichage))]
    public partial string Nom { get; set; } = nom;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Affichage))]
    public partial int Nombre { get; set; }

    public string Affichage => $"{Nom} ({Nombre})";

    public bool Contient(ArticleViewModel article) => Type switch
    {
        TypeDossier.Toutes => true,
        TypeDossier.SansDossier => article.DossierId is null,
        _ => article.DossierId == Id,
    };
}

/// <summary>Sections par type de carte et dossiers de rangement.</summary>
public partial class MainViewModel
{
    /// <summary>Toutes les cartes, toutes sections confondues ; <see cref="Articles"/> n'en montre qu'une partie.</summary>
    private readonly List<ArticleViewModel> _toutes = [];
    private readonly List<Dossier> _dossiersConnus = [];
    private bool _majRangement;

    /// <summary>Dossiers de la section affichée, précédés de « Toutes les cartes » et « Sans dossier ».</summary>
    public ObservableCollection<DossierViewModel> Dossiers { get; } = [];

    /// <summary>Choix proposés pour ranger la carte sélectionnée : « Sans dossier » puis les dossiers créés.</summary>
    public ObservableCollection<DossierViewModel> DossiersDeRangement { get; } = [];

    /// <summary>Section affichée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SectionPieces), nameof(TitreListe), nameof(BoutonNouveau), nameof(BoutonSupprimer), nameof(TexteRectoVerso))]
    public partial Jeu JeuCourant { get; set; }

    /// <summary>Vrai dans la section Numismatique : on y range des pièces, pas des cartes.</summary>
    public bool SectionPieces => JeuCourant.EstPiece();

    public string TitreListe => SectionPieces ? "Pièces" : "Cartes";

    public string BoutonNouveau => SectionPieces ? "Nouvelle pièce" : "Nouvelle carte";

    public string BoutonSupprimer => SectionPieces ? "Supprimer la pièce" : "Supprimer la carte";

    public string TexteRectoVerso => SectionPieces ? "2 photos par pièce (avers puis revers)" : "2 photos par carte (recto puis verso)";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DossierReelSelectionne))]
    public partial DossierViewModel? DossierCourant { get; set; }

    /// <summary>Dossier où est rangée la carte sélectionnée.</summary>
    [ObservableProperty]
    public partial DossierViewModel? DossierDeLaCarte { get; set; }

    /// <summary>Nom saisi pour créer ou renommer un dossier.</summary>
    [ObservableProperty]
    public partial string NomDossier { get; set; } = "";

    /// <summary>Faux pour les types de carte sans catalogue : la carte se décrit alors à la main.</summary>
    [ObservableProperty]
    public partial bool RechercheDisponible { get; set; } = true;

    /// <summary>Vrai si le tableau des cotes a lieu d'être : type de carte coté en ligne, ou relevé eBay présent.</summary>
    [ObservableProperty]
    public partial bool CotesVisibles { get; set; } = true;

    public bool DossierReelSelectionne => DossierCourant?.Type == TypeDossier.Reel;

    [RelayCommand]
    private Task CreerDossierAsync() => ExecuterAsync("Création de dossier", async annulation =>
    {
        if (ControlerNomDossier(idExclu: null) is { } probleme)
        {
            Message = probleme;
            return;
        }

        var dossier = await _articles.CreerDossierAsync(JeuCourant, NomDossier, annulation);
        _dossiersConnus.Add(dossier);
        ReconstruireDossiers(dossier.Id);
        Message = $"Dossier « {dossier.Nom} » créé dans {JeuCourant.Nom()}. Les nouvelles cartes y seront rangées tant qu'il est sélectionné.";
    });

    [RelayCommand]
    private Task RenommerDossierAsync() => ExecuterAsync("Renommage de dossier", async annulation =>
    {
        if (DossierCourant is not { Type: TypeDossier.Reel, Id: { } id })
        {
            Message = "Sélectionnez d'abord un de vos dossiers.";
            return;
        }

        if (ControlerNomDossier(idExclu: id) is { } probleme)
        {
            Message = probleme;
            return;
        }

        await _articles.RenommerDossierAsync(id, NomDossier, annulation);
        _dossiersConnus.Single(d => d.Id == id).Nom = NomDossier.Trim();
        ReconstruireDossiers(id);
        Message = "Dossier renommé.";
    });

    [RelayCommand]
    private Task SupprimerDossierAsync() => ExecuterAsync("Suppression de dossier", async annulation =>
    {
        if (DossierCourant is not { Type: TypeDossier.Reel, Id: { } id } dossier)
        {
            Message = "Sélectionnez d'abord un de vos dossiers.";
            return;
        }

        await _articles.SupprimerDossierAsync(id, annulation);
        _dossiersConnus.RemoveAll(d => d.Id == id);
        var liberees = _toutes.Where(a => a.DossierId == id).ToList();
        foreach (var article in liberees)
        {
            // Déjà fait en base : l'écran suit sans marquer la carte comme modifiée.
            var modifiee = article.EstModifie;
            article.DossierId = null;
            article.EstModifie = modifiee;
        }

        ReconstruireDossiers(idASelectionner: null);
        Message = liberees.Count == 0
            ? $"Dossier « {dossier.Nom} » supprimé."
            : $"Dossier « {dossier.Nom} » supprimé. Ses {liberees.Count} carte(s) sont conservées, sans dossier.";
    });

    partial void OnJeuCourantChanged(Jeu value)
    {
        if (!_majRangement)
        {
            PanneauReglages = null;
            ReconstruireDossiers(idASelectionner: null);
        }
    }

    partial void OnDossierCourantChanged(DossierViewModel? value)
    {
        if (_majRangement)
        {
            return;
        }

        NomDossier = value is { Type: TypeDossier.Reel } ? value.Nom : "";
        FiltrerCartes();
    }

    partial void OnDossierDeLaCarteChanged(DossierViewModel? value)
    {
        if (_majRangement || value is null || Selection is not { } article || article.DossierId == value.Id)
        {
            return;
        }

        DeplacerVersDossier([article], value);
    }

    /// <summary>
    /// Range des articles dans un dossier de la section, ou les en retire (« Sans dossier »). C'est ce
    /// que font le glisser-déposer sur la liste des dossiers et la liste « Rangée dans » de la fiche.
    /// « Toutes les cartes » n'est pas un rangement : rien ne se passe. Renvoie le nombre d'articles déplacés.
    /// </summary>
    public int DeplacerVersDossier(IReadOnlyList<ArticleViewModel> articles, DossierViewModel cible)
    {
        if (cible.Type == TypeDossier.Toutes)
        {
            return 0;
        }

        // Les dossiers sont propres à une section : seuls les articles de la section affichée y vont.
        var deplaces = articles
            .Where(a => _toutes.Contains(a) && a.Jeu == JeuCourant && a.DossierId != cible.Id)
            .Distinct()
            .ToList();
        if (deplaces.Count == 0)
        {
            return 0;
        }

        foreach (var article in deplaces)
        {
            article.DossierId = cible.Id;
            if (article.Article.Id != 0 || article.EstIdentifiee)
            {
                _ = EnregistrerEnArriereAsync(article);
            }
        }

        MettreAJourCompteurs();
        var quoi = deplaces.Count == 1 ? (deplaces[0].EstIdentifiee ? $"« {deplaces[0].Resume} »" : "Article") : $"{deplaces.Count} articles";
        Message = cible.Type == TypeDossier.Reel
            ? $"{quoi} rangé{(deplaces.Count > 1 ? "s" : "")} dans « {cible.Nom} »."
            : $"{quoi} retiré{(deplaces.Count > 1 ? "s" : "")} de {(deplaces.Count > 1 ? "leur" : "son")} dossier.";
        FiltrerCartes();
        SynchroniserDossierDeLaCarte();
        _journal.LogInformation("Rangement : {Nombre} article(s) déplacé(s)", deplaces.Count);
        return deplaces.Count;
    }

    /// <summary>Refait la liste des dossiers de la section, puis la liste des cartes.</summary>
    private void ReconstruireDossiers(int? idASelectionner)
    {
        _majRangement = true;
        var sansDossier = new DossierViewModel(TypeDossier.SansDossier, null, "Sans dossier");
        var reels = _dossiersConnus
            .Where(d => d.Jeu == JeuCourant)
            .OrderBy(d => d.Nom, StringComparer.CurrentCultureIgnoreCase)
            .Select(d => new DossierViewModel(TypeDossier.Reel, d.Id, d.Nom))
            .ToList();

        Dossiers.Clear();
        Dossiers.Add(new DossierViewModel(TypeDossier.Toutes, null, SectionPieces ? "Toutes les pièces" : "Toutes les cartes"));
        Dossiers.Add(sansDossier);
        DossiersDeRangement.Clear();
        DossiersDeRangement.Add(sansDossier);
        foreach (var dossier in reels)
        {
            Dossiers.Add(dossier);
            DossiersDeRangement.Add(dossier);
        }

        DossierCourant = Dossiers.FirstOrDefault(d => idASelectionner is not null && d.Id == idASelectionner) ?? Dossiers[0];
        NomDossier = DossierCourant.Type == TypeDossier.Reel ? DossierCourant.Nom : "";
        _majRangement = false;

        MettreAJourCompteurs();
        FiltrerCartes();
    }

    /// <summary>Aligne la liste affichée sur la section et le dossier choisis, en gardant la sélection si possible.</summary>
    private void FiltrerCartes()
    {
        var dossier = DossierCourant;
        var cible = _toutes.Where(a => a.Jeu == JeuCourant && (dossier?.Contient(a) ?? true)).ToList();
        var gardee = Selection;

        // Mise à jour par différence : vider la liste ferait perdre la sélection à l'écran.
        for (var rang = Articles.Count - 1; rang >= 0; rang--)
        {
            if (!cible.Contains(Articles[rang]))
            {
                Articles.RemoveAt(rang);
            }
        }

        for (var rang = 0; rang < cible.Count; rang++)
        {
            if (rang < Articles.Count && ReferenceEquals(Articles[rang], cible[rang]))
            {
                continue;
            }

            var actuel = Articles.IndexOf(cible[rang]);
            if (actuel >= 0)
            {
                Articles.Move(actuel, rang);
            }
            else
            {
                Articles.Insert(rang, cible[rang]);
            }
        }

        Selection = gardee is not null && cible.Contains(gardee) ? gardee : cible.FirstOrDefault();
        SynchroniserDossierDeLaCarte();
    }

    private void MettreAJourCompteurs()
    {
        var section = _toutes.Where(a => a.Jeu == JeuCourant).ToList();
        foreach (var dossier in Dossiers)
        {
            dossier.Nombre = section.Count(dossier.Contient);
        }
    }

    /// <summary>Affiche dans la fiche le dossier de la carte sélectionnée, sans que cela compte comme un rangement.</summary>
    private void SynchroniserDossierDeLaCarte()
    {
        _majRangement = true;
        DossierDeLaCarte = Selection is { } article
            ? DossiersDeRangement.FirstOrDefault(d => d.Id == article.DossierId) ?? DossiersDeRangement.FirstOrDefault()
            : null;
        _majRangement = false;
    }

    private string? ControlerNomDossier(int? idExclu)
    {
        var nom = NomDossier.Trim();
        if (nom.Length == 0)
        {
            return "Saisissez un nom de dossier.";
        }

        if (nom.Length > 100)
        {
            return "Le nom du dossier est trop long (100 caractères au plus).";
        }

        return _dossiersConnus.Any(d => d.Jeu == JeuCourant && d.Id != idExclu && string.Equals(d.Nom, nom, StringComparison.CurrentCultureIgnoreCase))
            ? $"Un dossier « {nom} » existe déjà dans {JeuCourant.Nom()}."
            : null;
    }
}
