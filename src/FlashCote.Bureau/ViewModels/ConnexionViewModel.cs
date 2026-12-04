using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using FlashCote.Coeur.Compte;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FlashCote.Bureau.ViewModels;

/// <summary>
/// Écran de connexion, affiché à la place de tout le reste tant qu'aucun compte à l'accès valide
/// n'est connecté. Le mot de passe ne quitte cet écran que vers le serveur, et il est effacé ensuite.
/// </summary>
public partial class ConnexionViewModel(ServiceCompteUtilisateur comptes, Action<EtatCompte> surAccesAccorde) : ViewModelBase
{
    private static readonly TimeSpan Delai = TimeSpan.FromSeconds(30);
    private static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

    [ObservableProperty]
    public partial string Adresse { get; set; } = "";

    [ObservableProperty]
    public partial string MotDePasse { get; set; } = "";

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [ObservableProperty]
    public partial bool EstOccupe { get; set; }

    /// <summary>Vrai quand un compte est connecté mais que son accès a pris fin : il n'y a plus rien à saisir.</summary>
    [ObservableProperty]
    public partial bool AccesTermine { get; set; }

    [RelayCommand]
    private Task SeConnecterAsync() => ExecuterAsync(async annulation =>
    {
        if (ControlerSaisie(creation: false) is { } probleme)
        {
            Message = probleme;
            return;
        }

        Presenter(await comptes.ConnecterAsync(Adresse, MotDePasse, annulation));
    });

    [RelayCommand]
    private Task CreerCompteAsync() => ExecuterAsync(async annulation =>
    {
        if (ControlerSaisie(creation: true) is { } probleme)
        {
            Message = probleme;
            return;
        }

        await comptes.InscrireAsync(Adresse, MotDePasse, annulation);
        Presenter(await comptes.ConnecterAsync(Adresse, MotDePasse, annulation));
    });

    /// <summary>Interroge de nouveau le serveur : l'accès a pu être prolongé, ou le réseau être revenu.</summary>
    [RelayCommand]
    private Task VerifierAsync() => ExecuterAsync(async annulation =>
    {
        if (await comptes.ObtenirEtatAsync(annulation) is { } etat)
        {
            Presenter(etat);
        }
        else
        {
            AccesTermine = false;
            Message = "Votre connexion n'est plus valable : connectez-vous de nouveau.";
        }
    });

    [RelayCommand]
    private void ChangerDeCompte()
    {
        comptes.Deconnecter();
        AccesTermine = false;
        Message = "";
    }

    /// <summary>Ouvre l'application si l'accès est valide ; sinon dit quand il a pris fin.</summary>
    public void Presenter(EtatCompte etat)
    {
        MotDePasse = "";
        if (etat.AccesActif)
        {
            surAccesAccorde(etat);
            return;
        }

        Adresse = etat.Adresse;
        AccesTermine = true;
        var nature = etat.Essai ? "Votre période d'essai" : "Votre accès";
        Message = $"{nature} a pris fin le {etat.AccesJusquAuUtc.ToLocalTime().ToString("d MMMM yyyy", Francais)}.";
    }

    private string? ControlerSaisie(bool creation)
    {
        if (!Adresse.Contains('@') || string.IsNullOrWhiteSpace(Adresse))
        {
            return "Saisissez votre adresse électronique.";
        }

        if (MotDePasse.Length == 0)
        {
            return "Saisissez votre mot de passe.";
        }

        return creation && MotDePasse.Length < 10 ? "Choisissez un mot de passe d'au moins 10 caractères." : null;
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
        catch (CompteException erreur)
        {
            Message = erreur.Message;
        }
        catch (OperationCanceledException)
        {
            Message = "Le serveur de comptes met trop de temps à répondre. Réessayez.";
        }
        finally
        {
            EstOccupe = false;
        }
    }
}
