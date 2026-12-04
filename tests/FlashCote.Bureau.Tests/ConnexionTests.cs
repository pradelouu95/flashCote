using System.Net.Http.Json;
using FlashCote.Bureau.Services;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using FlashCote.Coeur.Prix;
using Avalonia.Headless.XUnit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FlashCote.Bureau.Tests;

/// <summary>
/// Écran de connexion dans la vraie fenêtre, contre le vrai serveur de comptes démarré en mémoire :
/// création de compte, réouverture sans ressaisie, fin d'accès, prolongation, déconnexion.
/// </summary>
public class ConnexionTests
{
    private const string Cle = "cle-d-administration-de-test";
    private const string MotDePasse = "une phrase de passe de test";

    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task L_application_ne_s_ouvre_qu_a_un_compte_connecte_dont_l_acces_est_valide()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-connexion-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        MagasinReglages.Enregistrer(dossiers.Reglages, new Reglages { Compte = { AdresseServeur = "http://localhost" } });
        using var serveur = new ServeurDeComptes(Path.Combine(racine, "serveur"));
        try
        {
            // Première ouverture : personne n'est connecté, l'écran de connexion masque l'application.
            var (services, fenetre, vueModele) = await OuvrirAsync(dossiers, serveur);
            var connexion = vueModele.PanneauConnexion!;
            Assert.True(vueModele.CompteExige);
            Assert.False(connexion.AccesTermine);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "connexion", attendreImage: false);

            // Saisies refusées sur place, sans appel au serveur.
            await connexion.SeConnecterCommand.ExecuteAsync(null);
            Assert.Contains("adresse", connexion.Message);
            connexion.Adresse = "vendeur@exemple.fr";
            connexion.MotDePasse = "court";
            await connexion.CreerCompteCommand.ExecuteAsync(null);
            Assert.Contains("au moins 10 caractères", connexion.Message);
            Assert.NotNull(vueModele.PanneauConnexion);

            // Compte inconnu : refus du serveur, affiché tel quel.
            connexion.MotDePasse = MotDePasse;
            await connexion.SeConnecterCommand.ExecuteAsync(null);
            Assert.Contains("incorrect", connexion.Message);

            // Création du compte : l'application s'ouvre, en période d'essai.
            connexion.MotDePasse = MotDePasse;
            await connexion.CreerCompteCommand.ExecuteAsync(null);
            Assert.Null(vueModele.PanneauConnexion);
            Assert.Contains("vendeur@exemple.fr · essai jusqu'au", vueModele.CompteAffiche);
            Assert.Equal("", connexion.MotDePasse);

            // Ni le mot de passe ni les jetons ne sont dans les réglages ; le coffre est chiffré.
            Assert.DoesNotContain("Token", await File.ReadAllTextAsync(dossiers.Reglages), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(MotDePasse, await File.ReadAllTextAsync(dossiers.Secrets));
            await FermerAsync(services, fenetre);

            // Réouverture : la connexion est retrouvée, rien n'est redemandé.
            (services, fenetre, vueModele) = await OuvrirAsync(dossiers, serveur);
            Assert.Null(vueModele.PanneauConnexion);
            Assert.Contains("vendeur@exemple.fr", vueModele.CompteAffiche);
            await FermerAsync(services, fenetre);

            // L'accès a pris fin : l'application reste fermée et le dit.
            await AccorderAsync(serveur, "vendeur@exemple.fr", DateTime.UtcNow.AddDays(-1));
            (services, fenetre, vueModele) = await OuvrirAsync(dossiers, serveur);
            connexion = vueModele.PanneauConnexion!;
            Assert.True(connexion.AccesTermine);
            Assert.Contains("a pris fin le", connexion.Message);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "connexion-acces-termine", attendreImage: false);
            await connexion.VerifierCommand.ExecuteAsync(null);
            Assert.NotNull(vueModele.PanneauConnexion);

            // Accès prolongé : « Vérifier de nouveau » ouvre l'application.
            await AccorderAsync(serveur, "vendeur@exemple.fr", DateTime.UtcNow.AddMonths(1));
            await connexion.VerifierCommand.ExecuteAsync(null);
            Assert.Null(vueModele.PanneauConnexion);
            Assert.Contains("vendeur@exemple.fr · accès jusqu'au", vueModele.CompteAffiche);

            // Déconnexion : retour à l'écran de connexion, puis reconnexion par mot de passe.
            vueModele.SeDeconnecterCommand.Execute(null);
            connexion = vueModele.PanneauConnexion!;
            Assert.Equal("", vueModele.CompteAffiche);
            connexion.Adresse = "vendeur@exemple.fr";
            connexion.MotDePasse = "un mauvais mot de passe";
            await connexion.SeConnecterCommand.ExecuteAsync(null);
            Assert.Contains("incorrect", connexion.Message);
            Assert.NotNull(vueModele.PanneauConnexion);
            connexion.MotDePasse = MotDePasse;
            await connexion.SeConnecterCommand.ExecuteAsync(null);
            Assert.Null(vueModele.PanneauConnexion);
            await FermerAsync(services, fenetre);
        }
        finally
        {
            serveur.Dispose();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try
            {
                Directory.Delete(racine, recursive: true);
            }
            catch (IOException)
            {
                // Journal du serveur encore ouvert pendant son arrêt : le dossier temporaire reste au système.
            }
        }
    }

    private static async Task<(ServiceProvider Services, MainWindow Fenetre, MainViewModel VueModele)> OuvrirAsync(
        DossiersApplication dossiers, ServeurDeComptes serveur)
    {
        var services = App.ConstruireServices(dossiers, serveur.Server.CreateHandler());
        var vueModele = services.GetRequiredService<MainViewModel>();
        vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(dossiers.Racine, "export.csv"));
        var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 860 };
        fenetre.Show();
        await vueModele.ChargerCommand.ExecuteAsync(null);
        return (services, fenetre, vueModele);
    }

    private static async Task FermerAsync(ServiceProvider services, MainWindow fenetre)
    {
        fenetre.Close();
        await services.DisposeAsync();
    }

    private static async Task AccorderAsync(ServeurDeComptes serveur, string adresse, DateTime jusquAu)
    {
        using var http = serveur.CreateClient();
        using var demande = new HttpRequestMessage(HttpMethod.Put, "/administration/acces")
        {
            Content = JsonContent.Create(new { adresse, jusquAuUtc = jusquAu }),
        };
        demande.Headers.Add("X-Cle-Administration", Cle);
        (await http.SendAsync(demande)).EnsureSuccessStatusCode();
    }

    /// <summary>Le vrai serveur, en mémoire, sur une base de comptes temporaire.</summary>
    private sealed class ServeurDeComptes(string dossier) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            Directory.CreateDirectory(dossier);
            builder.UseSetting("ConnectionStrings:Comptes", $"Data Source={Path.Combine(dossier, "comptes.db")}");
            builder.UseSetting("Logs:Dossier", Path.Combine(dossier, "logs"));
            builder.UseSetting("Serveur:CleAdministration", Cle);
            builder.UseSetting("Serveur:RequetesCompteParMinute", "1000");
        }
    }
}
