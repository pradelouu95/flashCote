using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FlashCote.Coeur.Compte;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlashCote.Serveur.Tests;

/// <summary>Le serveur de comptes, appelé par HTTP comme le fait l'application.</summary>
public class ComptesTests
{
    private const string MotDePasse = "une phrase de passe de test";

    [Fact]
    public async Task Un_compte_cree_se_connecte_et_recoit_sa_periode_d_essai()
    {
        using var serveur = new ServeurDeTest();
        using var http = serveur.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/sante")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/compte")).StatusCode);

        var inscription = await http.PostAsJsonAsync("/comptes/register", new { email = "vendeur@exemple.fr", password = MotDePasse });
        Assert.Equal(HttpStatusCode.OK, inscription.StatusCode);

        var refus = await http.PostAsJsonAsync("/comptes/login", new { email = "vendeur@exemple.fr", password = "mauvais mot de passe" });
        Assert.Equal(HttpStatusCode.Unauthorized, refus.StatusCode);

        var etat = await LireCompteAsync(http, await ConnecterAsync(http, "vendeur@exemple.fr"));
        Assert.Equal("vendeur@exemple.fr", etat.GetProperty("adresse").GetString());
        Assert.True(etat.GetProperty("accesActif").GetBoolean());
        Assert.True(etat.GetProperty("essai").GetBoolean());
        var fin = etat.GetProperty("accesJusquAuUtc").GetDateTime();
        Assert.InRange(fin, DateTime.UtcNow.AddDays(13.9), DateTime.UtcNow.AddDays(14.1));
    }

    [Fact]
    public async Task Les_inscriptions_invalides_sont_refusees_avec_leur_motif()
    {
        using var serveur = new ServeurDeTest();
        using var http = serveur.CreateClient();
        await http.PostAsJsonAsync("/comptes/register", new { email = "vendeur@exemple.fr", password = MotDePasse });

        var court = await http.PostAsJsonAsync("/comptes/register", new { email = "autre@exemple.fr", password = "court" });
        var doublon = await http.PostAsJsonAsync("/comptes/register", new { email = "vendeur@exemple.fr", password = MotDePasse });
        var adresse = await http.PostAsJsonAsync("/comptes/register", new { email = "pas-une-adresse", password = MotDePasse });

        Assert.Equal(HttpStatusCode.BadRequest, court.StatusCode);
        Assert.Contains("PasswordTooShort", await court.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, doublon.StatusCode);
        Assert.Contains("Duplicate", await doublon.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, adresse.StatusCode);
        Assert.Contains("InvalidEmail", await adresse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task L_administration_prolonge_ou_termine_un_acces_avec_la_cle_seulement()
    {
        using var serveur = new ServeurDeTest();
        using var http = serveur.CreateClient();
        await http.PostAsJsonAsync("/comptes/register", new { email = "vendeur@exemple.fr", password = MotDePasse });
        var jeton = await ConnecterAsync(http, "vendeur@exemple.fr");

        // Sans clé, ou avec une mauvaise clé : l'opération n'existe pas.
        Assert.Equal(HttpStatusCode.NotFound, (await AccorderAsync(http, "vendeur@exemple.fr", DateTime.UtcNow.AddYears(1), cle: null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AccorderAsync(http, "vendeur@exemple.fr", DateTime.UtcNow.AddYears(1), cle: "fausse")).StatusCode);
        Assert.True((await LireCompteAsync(http, jeton)).GetProperty("essai").GetBoolean());

        // Compte inconnu : même réponse, pour ne pas révéler quelles adresses existent.
        Assert.Equal(HttpStatusCode.NotFound, (await AccorderAsync(http, "inconnu@exemple.fr", DateTime.UtcNow.AddYears(1), ServeurDeTest.CleAdministration)).StatusCode);

        var echeance = DateTime.UtcNow.AddYears(1);
        Assert.Equal(HttpStatusCode.OK, (await AccorderAsync(http, "vendeur@exemple.fr", echeance, ServeurDeTest.CleAdministration)).StatusCode);
        var prolonge = await LireCompteAsync(http, jeton);
        Assert.True(prolonge.GetProperty("accesActif").GetBoolean());
        Assert.False(prolonge.GetProperty("essai").GetBoolean());
        Assert.Equal(echeance, prolonge.GetProperty("accesJusquAuUtc").GetDateTime(), TimeSpan.FromSeconds(1));

        await AccorderAsync(http, "vendeur@exemple.fr", DateTime.UtcNow.AddDays(-1), ServeurDeTest.CleAdministration);
        Assert.False((await LireCompteAsync(http, jeton)).GetProperty("accesActif").GetBoolean());
    }

    [Fact]
    public async Task Sans_cle_configuree_l_administration_est_fermee()
    {
        using var serveur = new ServeurDeTest { Cle = "" };
        using var http = serveur.CreateClient();
        await http.PostAsJsonAsync("/comptes/register", new { email = "vendeur@exemple.fr", password = MotDePasse });

        Assert.Equal(HttpStatusCode.NotFound, (await AccorderAsync(http, "vendeur@exemple.fr", DateTime.UtcNow.AddYears(1), cle: "")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AccorderAsync(http, "vendeur@exemple.fr", DateTime.UtcNow.AddYears(1), cle: null)).StatusCode);
    }

    [Fact]
    public async Task Les_tentatives_en_serie_sont_freinees()
    {
        using var serveur = new ServeurDeTest { RequetesCompteParMinute = 3 };
        using var http = serveur.CreateClient();

        var statuts = new List<HttpStatusCode>();
        for (var essai = 0; essai < 5; essai++)
        {
            statuts.Add((await http.PostAsJsonAsync("/comptes/login", new { email = "vendeur@exemple.fr", password = "essai " + essai })).StatusCode);
        }

        Assert.Equal(3, statuts.Count(s => s == HttpStatusCode.Unauthorized));
        Assert.Equal(2, statuts.Count(s => s == HttpStatusCode.TooManyRequests));
    }

    /// <summary>Le service de l'application, de l'inscription au fonctionnement hors ligne.</summary>
    [Fact]
    public async Task Le_service_de_l_application_inscrit_connecte_renouvelle_et_tolere_une_coupure()
    {
        using var serveur = new ServeurDeTest();
        var reseau = new ReseauCoupable(serveur.Server.CreateHandler());
        using var http = new HttpClient(reseau);
        var coffre = new CoffreEnMemoire();
        var horloge = new HorlogeReglable();
        var reglages = new Reglages { Compte = { AdresseServeur = "http://localhost" } };
        var service = new ServiceCompteUtilisateur(http, reglages, coffre, NullLogger<ServiceCompteUtilisateur>.Instance, horloge);

        Assert.True(service.EstExige);
        Assert.Null(await service.ObtenirEtatAsync(CancellationToken.None));

        // Refus traduits pour l'utilisateur.
        var court = await Assert.ThrowsAsync<CompteException>(() => service.InscrireAsync("vendeur@exemple.fr", "court", CancellationToken.None));
        Assert.Contains("au moins 10 caractères", court.Message);
        await service.InscrireAsync("vendeur@exemple.fr", MotDePasse, CancellationToken.None);
        var doublon = await Assert.ThrowsAsync<CompteException>(() => service.InscrireAsync("vendeur@exemple.fr", MotDePasse, CancellationToken.None));
        Assert.Contains("existe déjà", doublon.Message);
        var mauvais = await Assert.ThrowsAsync<CompteException>(() => service.ConnecterAsync("vendeur@exemple.fr", "mauvais mot de passe", CancellationToken.None));
        Assert.Contains("incorrect", mauvais.Message);
        Assert.Empty(coffre.Contenu);

        var etat = await service.ConnecterAsync("vendeur@exemple.fr", MotDePasse, CancellationToken.None);
        Assert.True(etat is { Adresse: "vendeur@exemple.fr", AccesActif: true, Essai: true, HorsLigne: false });

        // Le mot de passe n'est conservé nulle part.
        Assert.DoesNotContain(coffre.Contenu.Values, valeur => valeur.Contains(MotDePasse));

        // Deux heures plus tard, le jeton d'accès a expiré : il est renouvelé sans redemander le mot de passe.
        var jetonsAvant = coffre.Contenu["compte.jetons"];
        horloge.Avance = TimeSpan.FromHours(2);
        Assert.True((await service.ObtenirEtatAsync(CancellationToken.None))!.AccesActif);
        Assert.NotEqual(jetonsAvant, coffre.Contenu["compte.jetons"]);

        // Réseau coupé : le dernier état connu sert pendant quelques jours, pas au-delà.
        reseau.Coupe = true;
        horloge.Avance = TimeSpan.FromDays(3);
        var horsLigne = await service.ObtenirEtatAsync(CancellationToken.None);
        Assert.True(horsLigne is { AccesActif: true, HorsLigne: true });
        horloge.Avance = TimeSpan.FromDays(8);
        var coupure = await Assert.ThrowsAsync<CompteException>(() => service.ObtenirEtatAsync(CancellationToken.None));
        Assert.Contains("ne répond pas", coupure.Message);

        // Sans réseau, on ne peut pas non plus se connecter.
        await Assert.ThrowsAsync<CompteException>(() => service.ConnecterAsync("vendeur@exemple.fr", MotDePasse, CancellationToken.None));

        service.Deconnecter();
        reseau.Coupe = false;
        Assert.Empty(coffre.Contenu);
        Assert.Null(await service.ObtenirEtatAsync(CancellationToken.None));
    }

    [Fact]
    public void Sans_adresse_de_serveur_aucun_compte_n_est_exige()
    {
        using var http = new HttpClient();
        var service = new ServiceCompteUtilisateur(http, new Reglages(), new CoffreEnMemoire(), NullLogger<ServiceCompteUtilisateur>.Instance);

        Assert.False(service.EstExige);
    }

    private static async Task<string> ConnecterAsync(HttpClient http, string adresse)
    {
        var reponse = await http.PostAsJsonAsync("/comptes/login", new { email = adresse, password = MotDePasse });
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        return (await reponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    private static async Task<JsonElement> LireCompteAsync(HttpClient http, string jeton)
    {
        using var demande = new HttpRequestMessage(HttpMethod.Get, "/compte");
        demande.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        var reponse = await http.SendAsync(demande);
        Assert.Equal(HttpStatusCode.OK, reponse.StatusCode);
        return await reponse.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> AccorderAsync(HttpClient http, string adresse, DateTime jusquAu, string? cle)
    {
        var demande = new HttpRequestMessage(HttpMethod.Put, "/administration/acces")
        {
            Content = JsonContent.Create(new { adresse, jusquAuUtc = jusquAu }),
        };
        if (cle is not null)
        {
            demande.Headers.Add("X-Cle-Administration", cle);
        }

        return http.SendAsync(demande);
    }
}
