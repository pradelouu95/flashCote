using System.IO.Compression;
using System.Net;
using System.Text;
using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlashCote.Coeur.Tests;

/// <summary>Catégorie eBay de chaque article, et liste complète des catégories d'eBay France.</summary>
public sealed class CategoriesEbayTests : IDisposable
{
    private const string Arbre = """
        {"categoryTreeId":"71","rootCategoryNode":{"category":{"categoryId":"0","categoryName":"Root"},"childCategoryTreeNodes":[
          {"category":{"categoryId":"11116","categoryName":"Monnaies"},"childCategoryTreeNodes":[
            {"category":{"categoryId":"3411","categoryName":"Pièces euro"},"childCategoryTreeNodes":[
              {"category":{"categoryId":"45148","categoryName":"France"},"leafCategoryTreeNode":true},
              {"category":{"categoryId":"45149","categoryName":"Allemagne"},"leafCategoryTreeNode":true}]},
            {"category":{"categoryId":"3500","categoryName":"Pièces France"},"leafCategoryTreeNode":true}]},
          {"category":{"categoryId":"2536","categoryName":"Jeux de cartes à collectionner"},"childCategoryTreeNodes":[
            {"category":{"categoryId":"183454","categoryName":"Cartes à l'unité"},"leafCategoryTreeNode":true},
            {"category":{"categoryId":"183456","categoryName":"Boosters scellés"},"leafCategoryTreeNode":true}]}]}}
        """;

    private readonly string _dossier = Path.Combine(Path.GetTempPath(), $"annonces-categories-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dossier))
        {
            Directory.Delete(_dossier, recursive: true);
        }
    }

    [Fact]
    public void Un_article_part_dans_la_categorie_de_sa_fiche_sinon_dans_celle_par_defaut_sauf_les_pieces()
    {
        var reglages = new Reglages();
        var carte = new Article { Jeu = Jeu.Topps };
        var piece = new Article { Jeu = Jeu.Numismatique };

        Assert.Equal("183454", reglages.CategoriePour(carte));
        Assert.Equal("183454", reglages.CategoriePour(new Article { Jeu = Jeu.Pokemon, Nature = NatureArticle.ProduitScelle }));
        Assert.Equal("", reglages.CategoriePour(piece));

        carte.CategorieEbay = " 261328 ";
        piece.CategorieEbay = "45148";
        Assert.Equal("261328", reglages.CategoriePour(carte));
        Assert.Equal("45148", reglages.CategoriePour(piece));
    }

    [Fact]
    public void L_export_met_chaque_article_dans_sa_categorie_et_ecarte_les_pieces_qui_n_en_ont_pas()
    {
        var reglages = new Reglages();
        var pokemon = new Article { Id = 1, Jeu = Jeu.Pokemon, Titre = "Pikachu", PrixRetenu = 2m };
        var topps = new Article { Id = 2, Jeu = Jeu.Topps, Titre = "Mbappé", PrixRetenu = 8m, CategorieEbay = "261328" };
        var piece = new Article { Id = 3, Jeu = Jeu.Numismatique, Titre = "2 euros", PrixRetenu = 5m };
        var pieceClassee = new Article { Id = 4, Jeu = Jeu.Numismatique, Titre = "10 francs", PrixRetenu = 15m, CategorieEbay = "3500" };

        var lignes = ExportEbay.Generer([pokemon, topps, piece, pieceClassee], reglages.CategoriePour)
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(5, lignes.Length);
        Assert.StartsWith("Draft,CARTE-1,183454,Pikachu,", lignes[2]);
        Assert.StartsWith("Draft,CARTE-2,261328,Mbappé,", lignes[3]);
        Assert.StartsWith("Draft,PIECE-4,3500,10 francs,", lignes[4]);
    }

    [Fact]
    public void L_arbre_d_ebay_donne_les_categories_finales_avec_leur_chemin()
    {
        var categories = ServiceCategoriesEbay.LireArbre(Arbre);

        Assert.Equal(
            [
                new CategorieTrouvee("45148", "Monnaies > Pièces euro > France"),
                new CategorieTrouvee("45149", "Monnaies > Pièces euro > Allemagne"),
                new CategorieTrouvee("3500", "Monnaies > Pièces France"),
                new CategorieTrouvee("183454", "Jeux de cartes à collectionner > Cartes à l'unité"),
                new CategorieTrouvee("183456", "Jeux de cartes à collectionner > Boosters scellés"),
            ],
            categories);
        Assert.Equal("45148 — Monnaies > Pièces euro > France", categories[0].Affichage);
        Assert.Empty(ServiceCategoriesEbay.LireArbre("{}"));
    }

    [Fact]
    public void La_recherche_ignore_accents_et_casse_et_met_d_abord_les_categories_dont_le_nom_repond()
    {
        var categories = ServiceCategoriesEbay.LireArbre(Arbre);

        // « France » est le nom de la première, seulement un mot du nom de la seconde… et les deux répondent.
        Assert.Equal(["3500", "45148"], ServiceCategoriesEbay.Filtrer(categories, "PIECES france").Select(c => c.Identifiant));
        Assert.Equal(["45148", "45149"], ServiceCategoriesEbay.Filtrer(categories, "pieces euro").Select(c => c.Identifiant).Order());
        Assert.Equal("183454", Assert.Single(ServiceCategoriesEbay.Filtrer(categories, "unité")).Identifiant);
        Assert.Equal("183456", Assert.Single(ServiceCategoriesEbay.Filtrer(categories, "183456")).Identifiant);
        Assert.Single(ServiceCategoriesEbay.Filtrer(categories, "monnaies", maximum: 1));
        Assert.Empty(ServiceCategoriesEbay.Filtrer(categories, "timbres"));
        Assert.Empty(ServiceCategoriesEbay.Filtrer(categories, "  "));
    }

    [Fact]
    public async Task La_liste_est_telechargee_une_fois_puis_relue_sur_le_poste()
    {
        var serveur = new ServeurFactice();
        var (service, _) = Creer(serveur);
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"access_token":"jeton-appli","expires_in":7200}""", false));
        serveur.Reponses.Enqueue((HttpStatusCode.OK, Arbre, true));

        var categories = await service.ObtenirAsync(CancellationToken.None);

        Assert.Equal(5, categories.Count);
        Assert.Equal("https://api.sandbox.ebay.com/commerce/taxonomy/v1/category_tree/71", serveur.Demandes[1].Adresse);
        Assert.Equal("Bearer jeton-appli", serveur.Demandes[1].Autorisation);
        Assert.Equal("gzip", serveur.Demandes[1].Compression);

        // Deuxième demande, puis nouveau lancement de l'application : plus aucun appel réseau.
        Assert.Same(categories, await service.ObtenirAsync(CancellationToken.None));
        var (relance, _) = Creer(serveur);
        Assert.Equal(categories, await relance.ObtenirAsync(CancellationToken.None));
        Assert.Equal(2, serveur.Demandes.Count);
        Assert.DoesNotContain("Affichage", await File.ReadAllTextAsync(Path.Combine(_dossier, "categories-ebay-71.json")));

        // Mise à jour demandée : la liste est téléchargée de nouveau, non compressée cette fois.
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"access_token":"jeton-appli","expires_in":7200}""", false));
        serveur.Reponses.Enqueue((HttpStatusCode.OK, Arbre, false));
        Assert.Equal(5, (await relance.TelechargerAsync(CancellationToken.None)).Count);
    }

    [Fact]
    public async Task Un_refus_d_ebay_dit_ou_regarder_et_ne_laisse_aucune_liste_sur_le_poste()
    {
        var serveur = new ServeurFactice();
        var (service, _) = Creer(serveur);
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"access_token":"jeton-appli","expires_in":7200}""", false));
        serveur.Reponses.Enqueue((HttpStatusCode.Forbidden, "{}", false));

        var erreur = await Assert.ThrowsAsync<EbayException>(() => service.ObtenirAsync(CancellationToken.None));

        Assert.Contains("« Compte eBay »", erreur.Message);
        Assert.False(File.Exists(Path.Combine(_dossier, "categories-ebay-71.json")));
    }

    private (ServiceCategoriesEbay Service, Reglages Reglages) Creer(ServeurFactice serveur)
    {
        var http = new HttpClient(serveur);
        var reglages = new Reglages();
        reglages.Ebay.ClesBacASable.IdentifiantApplication = "MonAppli-SBX-123";
        reglages.Ebay.ClesBacASable.NomRedirection = "Moi-MonAppli-SBX-abcd";
        var compte = new ServiceCompteEbay(http, reglages, new CoffreMemoire(), NullLogger<ServiceCompteEbay>.Instance);
        compte.EnregistrerSecret("secret-de-test");
        return (new ServiceCategoriesEbay(http, compte, _dossier, NullLogger<ServiceCategoriesEbay>.Instance), reglages);
    }

    private sealed class CoffreMemoire : ICoffreSecrets
    {
        private readonly Dictionary<string, string> _secrets = [];

        public string? Lire(string cle) => _secrets.GetValueOrDefault(cle);

        public void Ecrire(string cle, string valeur) => _secrets[cle] = valeur;

        public void Supprimer(string cle) => _secrets.Remove(cle);
    }

    /// <summary>Répond dans l'ordre aux demandes, compressé ou non, et les mémorise.</summary>
    private sealed class ServeurFactice : HttpMessageHandler
    {
        public Queue<(HttpStatusCode Statut, string Corps, bool Compresse)> Reponses { get; } = new();
        public List<(string Adresse, string? Autorisation, string Compression)> Demandes { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage requete, CancellationToken annulation)
        {
            Demandes.Add((requete.RequestUri!.AbsoluteUri, requete.Headers.Authorization?.ToString(), requete.Headers.AcceptEncoding.ToString()));
            var (statut, contenu, compresse) = Reponses.Dequeue();
            if (!compresse)
            {
                return Task.FromResult(new HttpResponseMessage(statut) { Content = new StringContent(contenu, Encoding.UTF8, "application/json") });
            }

            using var tampon = new MemoryStream();
            using (var gzip = new GZipStream(tampon, CompressionMode.Compress))
            {
                gzip.Write(Encoding.UTF8.GetBytes(contenu));
            }

            var corps = new ByteArrayContent(tampon.ToArray());
            corps.Headers.ContentEncoding.Add("gzip");
            return Task.FromResult(new HttpResponseMessage(statut) { Content = corps });
        }
    }
}
