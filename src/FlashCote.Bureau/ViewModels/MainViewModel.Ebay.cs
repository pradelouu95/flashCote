using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FlashCote.Coeur.Ebay;
using Microsoft.Extensions.Logging;

namespace FlashCote.Bureau.ViewModels;

/// <summary>Mise en vente directe sur eBay de la carte affichée, sans passer par le fichier CSV.</summary>
public partial class MainViewModel
{
    // L'envoi de plusieurs photos peut être long sur une connexion lente.
    private static readonly TimeSpan DelaiPublication = TimeSpan.FromMinutes(5);

    /// <summary>Soumet l'annonce à eBay sans la mettre en vente : eBay dit ce qu'il refuserait, et ses frais.</summary>
    [RelayCommand]
    private Task VerifierEbayAsync() => ExecuterAsync("Vérification eBay", async annulation =>
    {
        if (Selection is not { } article)
        {
            return;
        }

        await EnregistrerAsync(article, annulation);
        Message = "Envoi des photos et vérification par eBay…";
        var resultat = await _publicationEbay.VerifierAsync(article.VersArticle(), annulation);
        Message = $"eBay accepte cette annonce ; rien n'a été mis en vente. {Frais(resultat.Frais)}{Avertissements(resultat)}";
    }, DelaiPublication);

    [RelayCommand]
    private Task PublierEbayAsync() => ExecuterAsync("Mise en vente eBay", async annulation =>
    {
        if (Selection is not { } article)
        {
            return;
        }

        if (article.EstExportee)
        {
            Message = "Cette carte est déjà marquée « exportée vers eBay » : la remettre en vente créerait un doublon. Décochez la case si c'est bien voulu.";
            return;
        }

        await EnregistrerAsync(article, annulation);
        Message = "Envoi des photos et mise en vente sur eBay…";
        var resultat = await _publicationEbay.PublierAsync(article.VersArticle(), annulation);

        // En vente : la carte ne doit plus repartir, ni par ce bouton ni par le fichier CSV.
        article.EstExportee = true;
        await EnregistrerAsync(article, annulation);
        var lieu = _compteEbay.EstBacASable
            ? $"Annonce de test n° {resultat.NumeroAnnonce} créée dans le bac à sable d'eBay."
            : $"Annonce en vente : https://www.ebay.fr/itm/{resultat.NumeroAnnonce}";
        Message = $"{lieu} {Frais(resultat.Frais)}{Avertissements(resultat)}";
        _journal.LogInformation("Mise en vente eBay : annonce {Numero}", resultat.NumeroAnnonce);
    }, DelaiPublication);

    /// <summary>Mots cherchés parmi les catégories d'eBay, pour la fiche affichée.</summary>
    [ObservableProperty]
    public partial string RechercheCategorie { get; set; } = "";

    /// <summary>Catégories d'eBay qui répondent à la recherche ; un clic sur l'une d'elles la donne à la fiche.</summary>
    public ObservableCollection<CategorieTrouvee> CategoriesProposees { get; } = [];

    /// <summary>
    /// Cherche dans toutes les catégories d'eBay France. La liste est téléchargée au premier usage,
    /// puis gardée sur le poste.
    /// </summary>
    [RelayCommand]
    private Task ChercherCategorieAsync() => ExecuterAsync("Recherche de catégorie eBay", async annulation =>
    {
        if (RechercheCategorie.Trim().Length == 0)
        {
            Message = "Saisissez quelques mots pour chercher une catégorie eBay : « pièces euro France », « booster Pokémon »…";
            return;
        }

        Message = "Lecture des catégories d'eBay…";
        var toutes = await _categoriesEbay.ObtenirAsync(annulation);
        var trouvees = ServiceCategoriesEbay.Filtrer(toutes, RechercheCategorie);
        CategoriesProposees.Clear();
        foreach (var categorie in trouvees)
        {
            CategoriesProposees.Add(categorie);
        }

        Message = trouvees.Count == 0
            ? $"Aucune catégorie eBay ne contient « {RechercheCategorie.Trim()} » : essayez d'autres mots, ou moins de mots."
            : $"{trouvees.Count} catégorie(s) proposée(s) : cliquez sur celle de cet article.";
    });

    /// <summary>Donne à la fiche affichée la catégorie cliquée dans les propositions.</summary>
    [RelayCommand]
    private void ChoisirCategorie(CategorieTrouvee categorie)
    {
        if (Selection is not { } article)
        {
            return;
        }

        article.CategorieEbay = categorie.Identifiant;
        article.CategorieEbayNom = categorie.Chemin;
        Message = $"Catégorie eBay de cet article : {categorie.Affichage}.";
    }

    /// <summary>Remet la fiche affichée sur la catégorie par défaut des Réglages.</summary>
    [RelayCommand]
    private void RetirerCategorie()
    {
        if (Selection is not { } article)
        {
            return;
        }

        article.CategorieEbay = "";
        article.CategorieEbayNom = "";
    }

    private static string Frais(decimal frais) =>
        frais > 0 ? $"Frais de mise en vente annoncés par eBay : {frais.ToString("0.00", CultureInfo.GetCultureInfo("fr-FR"))} €." : "Aucun frais de mise en vente annoncé par eBay.";

    private static string Avertissements(Coeur.Ebay.ResultatPublication resultat) =>
        resultat.Avertissements.Count == 0 ? "" : " Remarques d'eBay : " + string.Join(" ", resultat.Avertissements.Take(3));
}
