using System;
using System.Threading.Tasks;
using FlashCote.Bureau.Services;
using FlashCote.Coeur.Annonces;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FlashCote.Bureau.ViewModels;

/// <summary>
/// Aide à la saisie d'une annonce sur Vinted : l'application prépare et copie, l'utilisateur colle
/// et publie lui-même. Rien n'est fait sur le site à sa place.
/// </summary>
public partial class AssistantVintedViewModel(
    string nomCarte,
    ChampsVinted champs,
    string ficheComplete,
    string dossierPhotos,
    int nombrePhotos,
    IInteractions interactions) : ViewModelBase
{
    /// <summary>Page de dépôt d'une annonce sur Vinted France.</summary>
    public static readonly Uri PageDeVente = new("https://www.vinted.fr/items/new");

    public string NomCarte => nomCarte;
    public string Titre => champs.Titre;
    public string Description => champs.Description;
    public string Prix => champs.Prix;
    public string PrixAffiche => champs.Prix + " €";
    public string Etat => champs.Etat;
    public string Categorie => champs.Categorie;
    public bool APhotos => nombrePhotos > 0;

    public string ResumePhotos => nombrePhotos switch
    {
        0 => "Aucune photo n'est jointe à cette carte : ajoutez-en dans l'application avant de publier.",
        1 => "1 photo prête à glisser dans le formulaire.",
        _ => $"{nombrePhotos} photos prêtes à glisser dans le formulaire.",
    };

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [RelayCommand]
    private async Task OuvrirVintedAsync()
    {
        Message = await interactions.OuvrirLienAsync(PageDeVente)
            ? "Page de vente ouverte dans votre navigateur."
            : "Impossible d'ouvrir le navigateur : rendez-vous sur vinted.fr, bouton « Vendre ».";
    }

    [RelayCommand]
    private void OuvrirPhotos()
    {
        interactions.OuvrirDossier(dossierPhotos);
        Message = "Dossier ouvert : glissez les photos dans le formulaire Vinted.";
    }

    /// <param name="champ">« titre », « description », « prix » ou « tout ».</param>
    [RelayCommand]
    private async Task CopierAsync(string champ)
    {
        var (texte, nom) = champ switch
        {
            "titre" => (Titre, "Titre"),
            "description" => (Description, "Description"),
            "prix" => (Prix, "Prix"),
            _ => (ficheComplete, "Fiche complète"),
        };
        await interactions.CopierAsync(texte);
        Message = $"{nom} : copié. Collez dans Vinted avec Ctrl+V.";
    }
}
