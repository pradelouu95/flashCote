using System.Net;
using System.Text;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlashCote.Coeur.Tests;

public class EbayTests
{
    private static readonly DateTime Maintenant = new(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);

    private static (ServiceCompteEbay Service, CoffreMemoire Coffre, Reglages Reglages) Creer(HttpMessageHandler? serveur = null, bool avecCles = true)
    {
        var reglages = new Reglages();
        var coffre = new CoffreMemoire();
        var service = new ServiceCompteEbay(new HttpClient(serveur ?? new ServeurFactice()), reglages, coffre, NullLogger<ServiceCompteEbay>.Instance);
        if (avecCles)
        {
            reglages.Ebay.ClesBacASable.IdentifiantApplication = "MonAppli-SBX-123";
            reglages.Ebay.ClesBacASable.NomRedirection = "Moi-MonAppli-SBX-abcd";
            service.EnregistrerSecret("secret-de-test");
        }

        return (service, coffre, reglages);
    }

    [Theory]
    [InlineData("https://exemple.test/retour?code=v%5E1.1%23i%5E1%23f%5E0&expires_in=299&state=ABC", "v^1.1#i^1#f^0")]
    [InlineData("https://signin.ebay.com/ws/eBayISAPI.dll?ThirdPartyAuthSucessFailure&isAuthSuccessful=true&code=v%5E1.1%23x&state=ABC", "v^1.1#x")]
    [InlineData("code=v%5E1.1%23y&expires_in=299", "v^1.1#y")]
    [InlineData("  v%5E1.1%23z  ", "v^1.1#z")]
    [InlineData("v^1.1#i^1#déjà-décodé", "v^1.1#i^1#déjà-décodé")]
    public void Le_code_est_trouve_dans_l_adresse_collee_ou_pris_tel_quel(string saisie, string code)
    {
        Assert.Equal(code, ServiceCompteEbay.ExtraireCode(saisie, "ABC"));
    }

    [Theory]
    [InlineData("", "Collez")]
    [InlineData("https://exemple.test/retour?error=access_denied&state=ABC", "refusée")]
    [InlineData("https://exemple.test/retour?isAuthSuccessful=true&state=ABC", "ne contient pas de code")]
    [InlineData("https://exemple.test/retour?code=abc&state=AUTRE", "ne correspond pas")]
    public void Une_adresse_inutilisable_est_expliquee(string saisie, string attendu)
    {
        var erreur = Assert.Throws<EbayException>(() => ServiceCompteEbay.ExtraireCode(saisie, "ABC"));

        Assert.Contains(attendu, erreur.Message);
    }

    [Fact]
    public void Le_lien_d_autorisation_porte_les_cles_les_droits_et_l_etat()
    {
        var (service, _, reglages) = Creer();

        var lien = service.LienAutorisation("ETAT42").ToString();

        Assert.StartsWith("https://auth.sandbox.ebay.com/oauth2/authorize?client_id=MonAppli-SBX-123&redirect_uri=Moi-MonAppli-SBX-abcd&response_type=code&scope=", lien);
        Assert.Contains("sell.inventory", lien);
        Assert.EndsWith("&state=ETAT42", lien);
        Assert.DoesNotContain("secret-de-test", lien);

        reglages.Ebay.BacASable = false;
        Assert.Contains("Renseignez", Assert.Throws<EbayException>(() => service.LienAutorisation("X")).Message);
    }

    [Fact]
    public void La_reponse_de_jetons_est_lue_avec_ses_echeances()
    {
        var jetons = ServiceCompteEbay.LireReponseJetons(
            """{"access_token":"acces-1","expires_in":7200,"refresh_token":"durable-1","refresh_token_expires_in":47304000,"token_type":"User Access Token"}""",
            Maintenant);

        Assert.Equal("acces-1", jetons.Acces);
        Assert.Equal(Maintenant.AddHours(2), jetons.AccesExpireUtc);
        Assert.Equal("durable-1", jetons.Rafraichissement);
        Assert.Equal(Maintenant.AddSeconds(47304000), jetons.RafraichissementExpireUtc);
        Assert.Throws<EbayException>(() => ServiceCompteEbay.LireReponseJetons("{}", Maintenant));
    }

    [Fact]
    public async Task La_connexion_echange_le_code_garde_les_jetons_au_coffre_et_lit_le_nom_du_compte()
    {
        var serveur = new ServeurFactice();
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"access_token":"acces-1","expires_in":7200,"refresh_token":"durable-1","refresh_token_expires_in":47304000}"""));
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"userId":"x","username":"vendeur_test"}"""));
        var (service, coffre, reglages) = Creer(serveur);
        Assert.Equal("Aucun compte eBay connecté (bac à sable).", service.ObtenirEtat().Affichage);

        var etat = await service.TerminerConnexionAsync("https://exemple.test/retour?code=v%5E1.1%23abc&state=E1", "E1", CancellationToken.None);

        Assert.True(etat.Connecte);
        Assert.Equal("vendeur_test", etat.NomUtilisateur);
        Assert.StartsWith("Connecté : vendeur_test (bac à sable, autorisation valable jusqu'au ", etat.Affichage);

        var echange = serveur.Demandes[0];
        Assert.Equal("https://api.sandbox.ebay.com/identity/v1/oauth2/token", echange.Adresse);
        Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("MonAppli-SBX-123:secret-de-test")), echange.Autorisation);
        Assert.Equal("grant_type=authorization_code&code=v%5E1.1%23abc&redirect_uri=Moi-MonAppli-SBX-abcd", echange.Corps);
        Assert.Equal("https://apiz.sandbox.ebay.com/commerce/identity/v1/user/", serveur.Demandes[1].Adresse);
        Assert.Equal("Bearer acces-1", serveur.Demandes[1].Autorisation);

        // Rien de secret dans les réglages : tout est au coffre, séparé par environnement.
        Assert.DoesNotContain("durable-1", System.Text.Json.JsonSerializer.Serialize(reglages));
        Assert.DoesNotContain("secret-de-test", System.Text.Json.JsonSerializer.Serialize(reglages));
        Assert.Contains("durable-1", coffre.Lire("ebay.bac-a-sable.jetons"));
        Assert.Null(coffre.Lire("ebay.production.jetons"));

        // Jeton encore valide : aucun appel supplémentaire à eBay.
        Assert.Equal("acces-1", await service.ObtenirJetonAccesAsync(CancellationToken.None));
        Assert.Equal(2, serveur.Demandes.Count);

        service.Deconnecter();
        Assert.False(service.ObtenirEtat().Connecte);
        await Assert.ThrowsAsync<EbayException>(() => service.ObtenirJetonAccesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Un_jeton_d_acces_expire_est_renouvele_sans_perdre_l_autorisation_durable()
    {
        var serveur = new ServeurFactice();
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"access_token":"acces-2","expires_in":7200}"""));
        var (service, coffre, _) = Creer(serveur);
        var perimes = new JetonsEbay("acces-perime", DateTime.UtcNow.AddMinutes(-5), "durable-1", DateTime.UtcNow.AddMonths(12), "vendeur_test");
        coffre.Ecrire("ebay.bac-a-sable.jetons", System.Text.Json.JsonSerializer.Serialize(perimes));

        var jeton = await service.ObtenirJetonAccesAsync(CancellationToken.None);

        Assert.Equal("acces-2", jeton);
        Assert.StartsWith("grant_type=refresh_token&refresh_token=durable-1&scope=", serveur.Demandes[0].Corps);
        Assert.Contains("durable-1", coffre.Lire("ebay.bac-a-sable.jetons"));
        Assert.Equal("vendeur_test", service.ObtenirEtat().NomUtilisateur);
    }

    [Theory]
    [InlineData("invalid_client", "ne reconnaît pas ces clés")]
    [InlineData("invalid_grant", "expiré ou déjà utilisé")]
    [InlineData("invalid_scope", "droits")]
    public async Task Un_refus_d_ebay_est_traduit_pour_l_utilisateur(string codeErreur, string attendu)
    {
        var serveur = new ServeurFactice();
        serveur.Reponses.Enqueue((HttpStatusCode.BadRequest, $$"""{"error":"{{codeErreur}}","error_description":"détail technique"}"""));
        var (service, _, _) = Creer(serveur);

        var erreur = await Assert.ThrowsAsync<EbayException>(() => service.TerminerConnexionAsync("code-quelconque", null, CancellationToken.None));

        Assert.Contains(attendu, erreur.Message);
        Assert.False(service.ObtenirEtat().Connecte);
    }

    [Fact]
    public async Task Sans_cles_rien_n_est_envoye_a_ebay()
    {
        var serveur = new ServeurFactice();
        var (service, _, _) = Creer(serveur, avecCles: false);

        await Assert.ThrowsAsync<EbayException>(() => service.TesterClesAsync(CancellationToken.None));

        Assert.Empty(serveur.Demandes);
        Assert.Equal("Clés de l'application non renseignées (bac à sable).", service.ObtenirEtat().Affichage);
    }

    [Fact]
    public void La_recherche_ebay_reprend_nom_numero_version_et_collection_pour_topps()
    {
        var pikachu = new Modele.Article { Jeu = Modele.Jeu.Pokemon, Nom = "Pikachu", Numero = "025/165", Extension = "151", Version = "" };
        var robin = new Modele.Article { Jeu = Modele.Jeu.OnePiece, Nom = "Nico Robin", Numero = "OP18-031", Extension = "The Dominance of God", Version = "Manga" };
        var mbappe = new Modele.Article { Jeu = Modele.Jeu.Topps, Nom = "Kylian Mbappé", Numero = "125", Extension = "Topps Chrome UEFA 2023-24" };

        Assert.Equal("Pikachu 025/165", AnalyseEbay.ConstruireRecherche(pikachu));
        Assert.Equal("Nico Robin OP18-031 Manga", AnalyseEbay.ConstruireRecherche(robin));
        Assert.Equal("Kylian Mbappé 125 Topps Chrome UEFA 2023-24", AnalyseEbay.ConstruireRecherche(mbappe));
        Assert.Equal("", AnalyseEbay.ConstruireRecherche(new Modele.Article()));
    }

    [Theory]
    [InlineData("Carte Pokémon Pikachu 025/165 EV3.5 151 FR NM", true)]
    [InlineData("PIKACHU 025 / 165 - Ecarlate et Violet 151", true)]
    [InlineData("Pikachu 173/165 Illustration Rare 151", false)] // autre numéro
    [InlineData("Lot 10 cartes Pokémon dont Pikachu 025/165", false)] // lot
    [InlineData("Pikachu 025/165 PSA 10 gem mint", false)] // carte gradée
    [InlineData("Pikachu 025/165 gradée PCA 9.5", false)]
    [InlineData("Dracaufeu 025/165", false)] // autre carte
    [InlineData("Pikachu 025/165 proxy custom", false)] // copie
    public void Seules_les_annonces_de_la_carte_a_l_unite_sont_retenues(string titre, bool retenue)
    {
        var pikachu = new Modele.Article { Jeu = Modele.Jeu.Pokemon, Nom = "Pikachu", Numero = "025/165" };

        Assert.Equal(retenue, AnalyseEbay.EstPertinente(titre, pikachu));
    }

    [Fact]
    public void Le_numero_one_piece_et_les_accents_sont_reconnus_dans_les_titres()
    {
        var robin = new Modele.Article { Jeu = Modele.Jeu.OnePiece, Nom = "Nico Robin", Numero = "OP18-031" };
        var mbappe = new Modele.Article { Jeu = Modele.Jeu.Topps, Nom = "Kylian Mbappé", Numero = "" };

        Assert.True(AnalyseEbay.EstPertinente("One Piece OP18-031 Nico Robin Manga Rare", robin));
        Assert.True(AnalyseEbay.EstPertinente("nico robin op18031 alt art", robin));
        Assert.False(AnalyseEbay.EstPertinente("Nico Robin OP01-017", robin));
        Assert.True(AnalyseEbay.EstPertinente("Topps Chrome MBAPPE refractor", mbappe));
    }

    [Fact]
    public void La_cote_ebay_vise_le_bas_du_marche_et_ignore_les_prix_aberrants()
    {
        // Dix annonces plausibles, une à 0,10 € (erreur ou accessoire) et une à 400 € (vendeur optimiste).
        decimal[] prix = [0.10m, 4m, 4.5m, 5m, 5m, 5.5m, 6m, 6.5m, 7m, 8m, 9m, 400m];

        var resume = AnalyseEbay.Resumer(prix)!;

        Assert.Equal(10, resume.Nombre);
        Assert.Equal(4m, resume.Bas);
        // Médiane des cinq moins chères : 4 ; 4,5 ; 5 ; 5 ; 5,5.
        Assert.Equal(5m, resume.Reference);
        Assert.Equal(new ResumePrix(12m, 12m, 1), AnalyseEbay.Resumer([12m]));
        Assert.Null(AnalyseEbay.Resumer([]));
    }

    [Fact]
    public async Task Le_releve_interroge_ebay_france_avec_le_jeton_de_l_application_et_trie_les_annonces()
    {
        var serveur = new ServeurFactice();
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"access_token":"jeton-appli","expires_in":7200,"token_type":"Application Access Token"}"""));
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """
            {"total":6,"itemSummaries":[
              {"itemId":"1","title":"Pikachu 025/165 151 FR","price":{"value":"1.50","currency":"EUR"}},
              {"itemId":"2","title":"Carte Pokémon Pikachu 025/165","price":{"value":"2.00","currency":"EUR"}},
              {"itemId":"3","title":"Pikachu 025/165 reverse","price":{"value":"3.00","currency":"EUR"}},
              {"itemId":"4","title":"Lot 50 cartes dont Pikachu 025/165","price":{"value":"20.00","currency":"EUR"}},
              {"itemId":"5","title":"Pikachu 025/165 english","price":{"value":"1.80","currency":"USD"}},
              {"itemId":"6","title":"Pikachu sans prix"}]}
            """));
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"total":0}"""));
        var (compte, _, reglages) = Creer(serveur);
        var cotes = new ServiceCotesEbay(new HttpClient(serveur), reglages, compte, NullLogger<ServiceCotesEbay>.Instance);
        var pikachu = new Modele.Article { Jeu = Modele.Jeu.Pokemon, Nom = "Pikachu", Numero = "025/165" };

        var releve = await cotes.ReleverAsync(pikachu, CancellationToken.None);

        Assert.Equal(5, releve.AnnoncesTrouvees);
        Assert.Equal(3, releve.AnnoncesRetenues);
        Assert.True(releve.BacASable);
        var cote = releve.Cote!;
        Assert.Equal(Modele.SourceCote.Ebay, cote.Source);
        Assert.Equal((1.50m, 1.75m, "EUR", true), (cote.PrixBas!.Value, cote.PrixMarche!.Value, cote.Devise, cote.Retenue));
        Assert.Equal("3 annonces en cours (prix demandés)", cote.Libelle);

        Assert.Equal("grant_type=client_credentials&scope=https%3A%2F%2Fapi.ebay.com%2Foauth%2Fapi_scope", serveur.Demandes[0].Corps);
        Assert.Equal(
            "https://api.sandbox.ebay.com/buy/browse/v1/item_summary/search?q=Pikachu%20025%2F165&limit=50&filter=buyingOptions%3A%7BFIXED_PRICE%7D",
            serveur.Demandes[1].Adresse);
        Assert.Equal("Bearer jeton-appli", serveur.Demandes[1].Autorisation);
        Assert.Equal("EBAY_FR", serveur.Demandes[1].PlaceDeMarche);

        // Deuxième relevé : le jeton de l'application est réutilisé, et l'absence d'annonce ne donne pas de cote.
        var vide = await cotes.ReleverAsync(pikachu, CancellationToken.None);
        Assert.Null(vide.Cote);
        Assert.Equal(3, serveur.Demandes.Count);
    }

    [Fact]
    public async Task Sans_cles_le_releve_explique_quoi_faire_sans_appeler_ebay()
    {
        var serveur = new ServeurFactice();
        var (compte, _, reglages) = Creer(serveur, avecCles: false);
        var cotes = new ServiceCotesEbay(new HttpClient(serveur), reglages, compte, NullLogger<ServiceCotesEbay>.Instance);

        var erreur = await Assert.ThrowsAsync<EbayException>(
            () => cotes.ReleverAsync(new Modele.Article { Nom = "Pikachu" }, CancellationToken.None));

        Assert.Contains("Renseignez d'abord", erreur.Message);
        Assert.Empty(serveur.Demandes);
    }

    /// <summary>Appel réel au bac à sable d'eBay avec de fausses clés : prouve l'adresse et le format d'erreur.</summary>
    [Fact]
    [Trait("Categorie", "Reseau")]
    public async Task Le_vrai_service_d_ebay_refuse_de_fausses_cles_avec_un_message_clair()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var reglages = new Reglages();
        reglages.Ebay.ClesBacASable.IdentifiantApplication = "cle-inexistante";
        reglages.Ebay.ClesBacASable.NomRedirection = "ru-inexistant";
        var service = new ServiceCompteEbay(http, reglages, new CoffreMemoire(), NullLogger<ServiceCompteEbay>.Instance);
        service.EnregistrerSecret("secret-inexistant");

        var erreur = await Assert.ThrowsAsync<EbayException>(() => service.TesterClesAsync(CancellationToken.None));

        Assert.Contains("ne reconnaît pas ces clés", erreur.Message);
    }

    private sealed class CoffreMemoire : ICoffreSecrets
    {
        private readonly Dictionary<string, string> _secrets = [];

        public string? Lire(string cle) => _secrets.GetValueOrDefault(cle);

        public void Ecrire(string cle, string valeur) => _secrets[cle] = valeur;

        public void Supprimer(string cle) => _secrets.Remove(cle);
    }

    /// <summary>Répond dans l'ordre aux demandes et les mémorise.</summary>
    private sealed class ServeurFactice : HttpMessageHandler
    {
        public Queue<(HttpStatusCode Statut, string Corps)> Reponses { get; } = new();
        public List<(string Adresse, string? Autorisation, string Corps, string? PlaceDeMarche)> Demandes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage requete, CancellationToken annulation)
        {
            var corps = requete.Content is null ? "" : await requete.Content.ReadAsStringAsync(annulation);
            var place = requete.Headers.TryGetValues("X-EBAY-C-MARKETPLACE-ID", out var valeurs) ? valeurs.FirstOrDefault() : null;
            Demandes.Add((requete.RequestUri!.AbsoluteUri, requete.Headers.Authorization?.ToString(), corps, place));
            var (statut, contenu) = Reponses.Dequeue();
            return new HttpResponseMessage(statut) { Content = new StringContent(contenu, Encoding.UTF8, "application/json") };
        }
    }
}
