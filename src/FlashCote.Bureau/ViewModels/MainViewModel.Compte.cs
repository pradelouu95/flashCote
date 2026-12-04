using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using FlashCote.Coeur.Compte;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace FlashCote.Bureau.ViewModels;

/// <summary>
/// Compte de l'utilisateur : tant qu'un serveur de comptes est configuré, l'application ne s'ouvre
/// qu'à un compte connecté dont l'accès est en cours de validité.
/// </summary>
public partial class MainViewModel
{
    /// <summary>Écran de connexion affiché à la place de l'application, ou null quand l'accès est accordé.</summary>
    [ObservableProperty]
    public partial ConnexionViewModel? PanneauConnexion { get; set; }

    /// <summary>Compte connecté et échéance de son accès ; vide quand aucun compte n'est demandé.</summary>
    [ObservableProperty]
    public partial string CompteAffiche { get; set; } = "";

    public bool CompteExige => _compteUtilisateur.EstExige;

    [RelayCommand]
    private void SeDeconnecter()
    {
        _compteUtilisateur.Deconnecter();
        CompteAffiche = "";
        PanneauReglages = null;
        PanneauConnexion = new ConnexionViewModel(_compteUtilisateur, Accueillir);
        _journal.LogInformation("Compte déconnecté");
    }

    /// <summary>À l'ouverture : laisse entrer un compte déjà connecté et valide, sinon affiche l'écran de connexion.</summary>
    private async Task VerifierCompteUtilisateurAsync(CancellationToken annulation)
    {
        if (!CompteExige)
        {
            return;
        }

        var connexion = new ConnexionViewModel(_compteUtilisateur, Accueillir);
        PanneauConnexion = connexion;
        try
        {
            if (await _compteUtilisateur.ObtenirEtatAsync(annulation) is { } etat)
            {
                connexion.Presenter(etat);
            }
        }
        catch (CompteException erreur)
        {
            connexion.Message = erreur.Message;
        }
    }

    private void Accueillir(EtatCompte etat)
    {
        PanneauConnexion = null;
        var echeance = etat.AccesJusquAuUtc.ToLocalTime().ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR"));
        CompteAffiche = $"{etat.Adresse} · {(etat.Essai ? "essai" : "accès")} jusqu'au {echeance}";
        if (etat.HorsLigne)
        {
            Message = "Serveur de comptes injoignable : l'application s'ouvre sur votre dernière vérification. Reconnectez-vous à Internet dans les prochains jours.";
        }
    }
}
