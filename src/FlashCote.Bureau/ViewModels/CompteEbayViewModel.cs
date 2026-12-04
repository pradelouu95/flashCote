using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Prix;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FlashCote.Bureau.ViewModels;

/// <summary>
/// Section « Compte eBay » des réglages. Contrairement aux autres réglages, les clés sont
/// enregistrées dès qu'on les teste ou qu'on se connecte : eBay en a besoin pour répondre.
/// </summary>
public partial class CompteEbayViewModel : ViewModelBase
{
    private static readonly TimeSpan Delai = TimeSpan.FromSeconds(45);

    private readonly Reglages _reglages;
    private readonly ServiceCompteEbay _service;
    private readonly ServicePublicationEbay _publication;
    private readonly Action _enregistrerReglages;
    private readonly Func<Uri, Task<bool>> _ouvrirLien;
    private string? _etatDemande;
    private bool _chargement;

    public CompteEbayViewModel(Reglages reglages, ServiceCompteEbay service, ServicePublicationEbay publication, Action enregistrerReglages, Func<Uri, Task<bool>> ouvrirLien)
    {
        _reglages = reglages;
        _service = service;
        _publication = publication;
        _enregistrerReglages = enregistrerReglages;
        _ouvrirLien = ouvrirLien;
        BacASable = reglages.Ebay.BacASable;
        ChargerEnvironnement();
        ChargerRegles();
    }

    /// <summary>Règles de vente du compte eBay, lues à la demande ; avant lecture, seules celles déjà choisies.</summary>
    public ObservableCollection<RegleVenteEbay> ReglesLivraison { get; } = [];

    public ObservableCollection<RegleVenteEbay> ReglesRetours { get; } = [];

    public ObservableCollection<RegleVenteEbay> ReglesPaiement { get; } = [];

    [ObservableProperty]
    public partial RegleVenteEbay? RegleLivraison { get; set; }

    [ObservableProperty]
    public partial RegleVenteEbay? RegleRetours { get; set; }

    [ObservableProperty]
    public partial RegleVenteEbay? ReglePaiement { get; set; }

    [RelayCommand]
    private Task LireReglesAsync() => ExecuterAsync(async annulation =>
    {
        var regles = await _publication.ListerReglesAsync(annulation);
        _chargement = true;
        RegleLivraison = Remplir(ReglesLivraison, regles.Livraison, _reglages.AnnonceEbay.RegleLivraison);
        RegleRetours = Remplir(ReglesRetours, regles.Retours, _reglages.AnnonceEbay.RegleRetours);
        ReglePaiement = Remplir(ReglesPaiement, regles.Paiement, _reglages.AnnonceEbay.ReglePaiement);
        _chargement = false;
        EnregistrerRegles();
        Message = ReglesLivraison.Count == 0 || ReglesRetours.Count == 0 || ReglesPaiement.Count == 0
            ? "Votre compte eBay n'a pas de règle de vente dans chaque rubrique (livraison, retours, paiement) : créez-les d'abord dans eBay, puis relisez-les."
            : "Règles de vente lues. Vérifiez le choix dans chaque liste : il s'appliquera aux annonces mises en vente depuis l'application.";
    });

    partial void OnRegleLivraisonChanged(RegleVenteEbay? value) => EnregistrerRegles();

    partial void OnRegleRetoursChanged(RegleVenteEbay? value) => EnregistrerRegles();

    partial void OnReglePaiementChanged(RegleVenteEbay? value) => EnregistrerRegles();

    /// <summary>Remplace le contenu d'une liste et renvoie le choix à afficher : l'ancien s'il existe encore, sinon la seule règle disponible.</summary>
    private static RegleVenteEbay? Remplir(ObservableCollection<RegleVenteEbay> liste, IReadOnlyList<RegleVenteEbay> lues, RegleVenteEbay? choisie)
    {
        liste.Clear();
        foreach (var regle in lues)
        {
            liste.Add(regle);
        }

        return lues.FirstOrDefault(r => r.Identifiant == choisie?.Identifiant) ?? (lues.Count == 1 ? lues[0] : null);
    }

    private void ChargerRegles()
    {
        _chargement = true;
        var vente = _reglages.AnnonceEbay;
        RegleLivraison = Remplir(ReglesLivraison, vente.RegleLivraison is null ? [] : [vente.RegleLivraison], vente.RegleLivraison);
        RegleRetours = Remplir(ReglesRetours, vente.RegleRetours is null ? [] : [vente.RegleRetours], vente.RegleRetours);
        ReglePaiement = Remplir(ReglesPaiement, vente.ReglePaiement is null ? [] : [vente.ReglePaiement], vente.ReglePaiement);
        _chargement = false;
    }

    private void EnregistrerRegles()
    {
        if (_chargement)
        {
            return;
        }

        _reglages.AnnonceEbay.RegleLivraison = RegleLivraison;
        _reglages.AnnonceEbay.RegleRetours = RegleRetours;
        _reglages.AnnonceEbay.ReglePaiement = ReglePaiement;
        _enregistrerReglages();
    }

    [ObservableProperty]
    public partial bool BacASable { get; set; }

    [ObservableProperty]
    public partial string IdentifiantApplication { get; set; } = "";

    /// <summary>Saisie de la clé secrète ; vide pour conserver celle déjà enregistrée.</summary>
    [ObservableProperty]
    public partial string Secret { get; set; } = "";

    [ObservableProperty]
    public partial string AideSecret { get; set; } = "";

    [ObservableProperty]
    public partial string NomRedirection { get; set; } = "";

    /// <summary>Adresse de la page de retour, collée par l'utilisateur après le consentement.</summary>
    [ObservableProperty]
    public partial string AdresseRetour { get; set; } = "";

    [ObservableProperty]
    public partial string Etat { get; set; } = "";

    [ObservableProperty]
    public partial bool Connecte { get; set; }

    [ObservableProperty]
    public partial bool EstOccupe { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [RelayCommand]
    private Task TesterClesAsync() => ExecuterAsync(async annulation =>
    {
        EnregistrerCles();
        await _service.TesterClesAsync(annulation);
        Message = "Clés acceptées par eBay. Vous pouvez vous connecter.";
    });

    [RelayCommand]
    private Task SeConnecterAsync() => ExecuterAsync(async _ =>
    {
        EnregistrerCles();
        _etatDemande = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        Message = await _ouvrirLien(_service.LienAutorisation(_etatDemande))
            ? "eBay est ouvert dans votre navigateur : connectez-vous et acceptez. Copiez ensuite l'adresse de la page affichée et collez-la ci-dessous."
            : "Impossible d'ouvrir le navigateur.";
    });

    [RelayCommand]
    private Task TerminerConnexionAsync() => ExecuterAsync(async annulation =>
    {
        await _service.TerminerConnexionAsync(AdresseRetour, _etatDemande, annulation);
        AdresseRetour = "";
        _etatDemande = null;
        Rafraichir();
        Message = "Compte eBay connecté.";
    });

    [RelayCommand]
    private void SeDeconnecter()
    {
        _service.Deconnecter();
        Rafraichir();
        Message = "Compte déconnecté sur ce poste. Pour retirer l'autorisation côté eBay, passez par les paramètres de votre compte eBay.";
    }

    partial void OnBacASableChanged(bool value)
    {
        if (_chargement)
        {
            return;
        }

        // Chaque environnement a ses propres clés et son propre compte.
        _reglages.Ebay.BacASable = value;
        _enregistrerReglages();
        ChargerEnvironnement();
        Message = "";
    }

    private void ChargerEnvironnement()
    {
        _chargement = true;
        IdentifiantApplication = _reglages.Ebay.ClesActives.IdentifiantApplication;
        NomRedirection = _reglages.Ebay.ClesActives.NomRedirection;
        Secret = "";
        AdresseRetour = "";
        _etatDemande = null;
        _chargement = false;
        Rafraichir();
    }

    private void Rafraichir()
    {
        var etat = _service.ObtenirEtat();
        Etat = etat.Affichage;
        Connecte = etat.Connecte;
        AideSecret = _service.SecretEnregistre
            ? "Une clé secrète est déjà enregistrée : laissez vide pour la conserver."
            : "Aucune clé secrète enregistrée.";
    }

    private void EnregistrerCles()
    {
        _reglages.Ebay.BacASable = BacASable;
        _reglages.Ebay.ClesActives.IdentifiantApplication = IdentifiantApplication.Trim();
        _reglages.Ebay.ClesActives.NomRedirection = NomRedirection.Trim();
        _enregistrerReglages();
        if (!string.IsNullOrWhiteSpace(Secret))
        {
            _service.EnregistrerSecret(Secret);
            Secret = "";
        }

        Rafraichir();
    }

    private async Task ExecuterAsync(Func<CancellationToken, Task> action)
    {
        if (EstOccupe)
        {
            return;
        }

        EstOccupe = true;
        Message = "";
        try
        {
            using var annulation = new CancellationTokenSource(Delai);
            await action(annulation.Token);
        }
        catch (EbayException erreur)
        {
            Message = erreur.Message;
        }
        catch (Exception erreur) when (erreur is HttpRequestException or OperationCanceledException or JsonException)
        {
            Message = "eBay ne répond pas : vérifiez votre connexion et réessayez.";
        }
        catch (Exception erreur) when (erreur is System.IO.IOException or UnauthorizedAccessException or CryptographicException)
        {
            Message = "Impossible d'enregistrer les clés sur ce poste : " + erreur.Message;
        }
        finally
        {
            EstOccupe = false;
        }
    }
}
