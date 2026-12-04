using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlashCote.Coeur.Tests;

/// <summary>
/// Interrogent les vraies sources : ils prouvent le raccordement, pas seulement la lecture d'exemples.
/// À exclure hors connexion : <c>dotnet test --filter "Categorie!=Reseau"</c>.
/// </summary>
[Trait("Categorie", "Reseau")]
public class SourcesReellesTests
{
    private static HttpClient Client()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("FlashCote-tests/0.1");
        return http;
    }

    [Fact]
    public async Task Pokemon_recherche_puis_fiche_avec_cotes()
    {
        using var http = Client();
        ISourceCatalogue source = new SourceTcgdex(http);

        var resultats = await source.RechercherAsync("Pikachu 025", CancellationToken.None);
        Assert.Contains(resultats, r => r.Identifiant == "sv03.5-025");

        var fiche = await source.ObtenirFicheAsync("sv03.5-025", CancellationToken.None);
        Assert.NotNull(fiche);
        Assert.Equal("025/165", fiche.Numero);
        Assert.Contains(fiche.Cotes, c => c.Source == SourceCote.Cardmarket && c.PrixMarche > 0);
        Assert.Contains(fiche.Cotes, c => c.Source == SourceCote.Tcgplayer && c.PrixMarche > 0);

        Assert.Null(await source.ObtenirFicheAsync("carte-inexistante-000", CancellationToken.None));

        // Cas réel signalé : nom lu avec une apostrophe droite, alors que le catalogue en met une
        // typographique. Le numéro complet désigne la carte, parmi deux extensions de 214 cartes.
        var feunard = await source.RechercherAsync("Feunard d'Alola GX 225/214", CancellationToken.None);
        Assert.Equal("sm8-225", Assert.Single(feunard).Identifiant);
        // Sans la taille de l'extension, puis sans numéro du tout : la graphie du nom est rattrapée.
        Assert.Equal("sm8-225", Assert.Single(await source.RechercherAsync("Feunard d'Alola GX 225", CancellationToken.None)).Identifiant);
        Assert.Contains(await source.RechercherAsync("Feunard d'Alola GX", CancellationToken.None), r => r.Identifiant == "sm8-225");
        // Nom mal lu mais numéro complet : la carte est quand même proposée.
        Assert.Contains(await source.RechercherAsync("Feunart 225/214", CancellationToken.None), r => r.Identifiant == "sm8-225");
    }

    [Fact]
    public async Task Pokemon_japonais_recherche_et_fiche_dans_le_catalogue_japonais()
    {
        using var http = Client();
        ISourceCatalogue source = new SourceTcgdex(http);

        // Recherche manuelle : la langue est choisie, on tape le numéro complet (le nom en alphabet latin est ignoré).
        var parNumero = await source.RechercherAsync("Pikachu 025/165", "Japonais", CancellationToken.None);
        var pikachu = Assert.Single(parNumero, r => r.Identifiant == "ja:SV2a-025");
        Assert.Equal("ピカチュウ", pikachu.Nom);
        Assert.StartsWith("https://assets.tcgdex.net/ja/", pikachu.UrlImage);

        // Recherche venue de l'IA : le nom en japonais suffit à choisir le catalogue et à départager.
        var parNomJaponais = await source.RechercherAsync("ピカチュウ 025/165", null, CancellationToken.None);
        Assert.Equal("ja:SV2a-025", Assert.Single(parNomJaponais).Identifiant);

        // Un nom en alphabet latin sans numéro ne peut pas être cherché dans le catalogue japonais.
        Assert.Empty(await source.RechercherAsync("Pikachu", "Japonais", CancellationToken.None));

        var fiche = await source.ObtenirFicheAsync("ja:SV2a-025", CancellationToken.None);
        Assert.NotNull(fiche);
        Assert.Equal("ja:SV2a-025", fiche.Identifiant);
        // Nom français retrouvé par le numéro de Pokédex, suivi du nom imprimé.
        Assert.Equal("Pikachu ピカチュウ", fiche.Nom);
        Assert.Equal("025/165", fiche.Numero);
        Assert.StartsWith("SV2a ", fiche.Extension);
        Assert.StartsWith("https://assets.tcgdex.net/ja/", fiche.UrlImage);
        // Cote de la carte japonaise elle-même, et non de l'édition française.
        Assert.NotEmpty(fiche.Cotes);
        Assert.All(fiche.Cotes, c => Assert.Equal((SourceCote.Cardmarket, "EUR"), (c.Source, c.Devise)));
        Assert.Single(fiche.Cotes, c => c.Retenue);

        // Le catalogue français reste celui par défaut.
        Assert.Contains(await source.RechercherAsync("Pikachu 025/165", null, CancellationToken.None), r => r.Identifiant == "sv03.5-025");
    }

    [Fact]
    public async Task One_piece_recherche_puis_fiche_avec_cotes_des_deux_sources()
    {
        using var http = Client();
        var dossier = Path.Combine(Path.GetTempPath(), $"annonces-cache-{Guid.NewGuid():N}");
        try
        {
            var cache = new CacheFichiers(http, dossier, TimeSpan.FromHours(20), NullLogger<CacheFichiers>.Instance);
            ISourceCatalogue source = new SourceOnePiece(http, cache, NullLogger<SourceOnePiece>.Instance);

            var parNumero = await source.RechercherAsync("op01-001", CancellationToken.None);
            Assert.Equal("OP01-001", Assert.Single(parNumero).Identifiant);

            var parNom = await source.RechercherAsync("Roronoa Zoro", CancellationToken.None);
            Assert.Contains(parNom, r => r.Identifiant == "OP01-001");

            var fiche = await source.ObtenirFicheAsync("OP01-001", CancellationToken.None);
            Assert.NotNull(fiche);
            Assert.Contains("Zoro", fiche.Nom);
            Assert.NotEqual("OP01", fiche.Extension);
            Assert.Contains(fiche.Cotes, c => c.Source == SourceCote.Cardmarket && c.PrixMarche > 0);
            Assert.Contains(fiche.Cotes, c => c.Source == SourceCote.Tcgplayer && c.PrixMarche > 0);
            Assert.Equal(2, fiche.Cotes.Count(c => c.Retenue));
            Assert.NotNull(fiche.UrlImage);

            // Carte promotionnelle : rangée chez TCGplayer dans un groupe sans rapport avec son numéro.
            var promo = await source.ObtenirFicheAsync("P-105", CancellationToken.None);
            Assert.NotNull(promo);
            Assert.Equal("Sabo", promo.Nom);
            Assert.StartsWith("https://tcgplayer-cdn.tcgplayer.com/product/", promo.UrlImage);
            // Le groupe TCGplayer de la version retenue remplace le simple préfixe « P ».
            Assert.True(promo.Extension.Length > 3, "Extension : " + promo.Extension);
            var versions = promo.Cotes.Where(c => c.Source == SourceCote.Tcgplayer).Select(c => c.LibelleVersion).Distinct().ToList();
            Assert.True(versions.Count >= 2, "Versions trouvées : " + string.Join(" ; ", versions));
            Assert.All(promo.Cotes.Where(c => c.Source == SourceCote.Tcgplayer), c => Assert.NotNull(c.UrlImageVersion));

            // L'index est gardé sur le disque pour la journée.
            Assert.True(new FileInfo(Path.Combine(dossier, "tcgplayer-onepiece-index.json")).Length > 100_000);
        }
        finally
        {
            Directory.Delete(dossier, recursive: true);
        }
    }

    [Fact]
    public async Task Le_taux_dollar_euro_du_jour_est_plausible()
    {
        using var http = Client();
        // Taux de secours volontairement absurde : s'il ressort, c'est que le service n'a pas répondu.
        var service = new ServiceTauxChange(http, new Reglages { TauxUsdEurSecours = 99m }, NullLogger<ServiceTauxChange>.Instance);

        var taux = await service.ObtenirUsdEurAsync(CancellationToken.None);

        Assert.InRange(taux, 0.5m, 1.5m);
    }
}
