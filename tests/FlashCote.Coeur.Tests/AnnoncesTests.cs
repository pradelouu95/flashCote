using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Donnees;
using FlashCote.Coeur.Modele;
using Microsoft.EntityFrameworkCore;

namespace FlashCote.Coeur.Tests;

public class AnnoncesTests
{
    private static Article Pikachu() => new()
    {
        Id = 7,
        Jeu = Jeu.Pokemon,
        Nom = "Pikachu",
        Numero = "025/165",
        Extension = "151",
        Etat = EtatCarte.QuasiNeuf,
        PrixRetenu = 1.5m,
    };

    [Fact]
    public void Le_titre_reprend_les_elements_utiles_a_la_recherche()
    {
        Assert.Equal("Carte Pokémon Pikachu - 025/165 - 151 - Français - Near Mint", GenerateurAnnonce.Titre(Pikachu()));
    }

    [Fact]
    public void La_version_est_annoncee_sauf_la_version_normale()
    {
        var article = new Article { Jeu = Jeu.OnePiece, Nom = "Nico Robin", Numero = "OP18-031", Extension = "The Dominance of God", Version = "Manga" };

        Assert.StartsWith("Carte One Piece Nico Robin - OP18-031 - Manga - The Dominance of God", GenerateurAnnonce.Titre(article));
        Assert.Contains("Version : Manga", GenerateurAnnonce.Description(article));

        article.Version = "Normale";
        Assert.DoesNotContain("Normale", GenerateurAnnonce.Titre(article));
        Assert.DoesNotContain("Version :", GenerateurAnnonce.Description(article));
    }

    [Fact]
    public void Un_titre_trop_long_est_raccourci_a_80_caracteres()
    {
        var article = Pikachu();
        article.Extension = "Une extension au nom vraiment très long pour dépasser la limite de titre eBay";

        var titre = GenerateurAnnonce.Titre(article);

        Assert.True(titre.Length <= GenerateurAnnonce.LongueurMaxTitre);
        Assert.StartsWith("Carte Pokémon Pikachu - 025/165", titre);
    }

    [Fact]
    public void Une_carte_non_identifiee_n_a_ni_titre_ni_description()
    {
        Assert.Equal("", GenerateurAnnonce.Titre(new Article()));
        Assert.Equal("", GenerateurAnnonce.Description(new Article()));
    }

    [Fact]
    public void La_fiche_vinted_contient_le_prix_au_format_francais()
    {
        var article = Pikachu();
        article.Titre = GenerateurAnnonce.Titre(article);
        article.Description = GenerateurAnnonce.Description(article);

        var fiche = GenerateurAnnonce.FicheVinted(article);

        Assert.Contains("1,50 €", fiche);
        Assert.Contains("Très bon état", fiche);
        Assert.Contains("Numéro : 025/165", fiche);
    }

    [Fact]
    public void L_export_ebay_echappe_le_texte_et_ignore_les_articles_incomplets()
    {
        var complet = Pikachu();
        complet.Titre = "Carte \"rare\", Pikachu";
        complet.Description = "Ligne 1" + Environment.NewLine + "Ligne 2";
        var sansPrix = new Article { Id = 8, Titre = "Sans prix" };

        var lignes = ExportEbay.Generer([complet, sansPrix], "183454").Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(3, lignes.Length);
        Assert.StartsWith("#INFO", lignes[0]);
        Assert.StartsWith("Action(SiteID=France|Country=FR|Currency=EUR", lignes[1]);
        // Les colonnes qui suivent (caractéristiques, lieu, retours, délai) sont vérifiées par ExportEbayTests.
        Assert.StartsWith("Draft,CARTE-7,183454,\"Carte \"\"rare\"\", Pikachu\",,1.50,1,,4000,Ligne 1<br>Ligne 2,FixedPrice,", lignes[2]);
    }

    [Fact]
    public async Task Un_article_enregistre_est_relu_avec_ses_cotes_et_ses_photos()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"annonces-test-{Guid.NewGuid():N}.db");
        try
        {
            var service = new ServiceArticles(new FabriqueTest(chemin));
            await service.PreparerBaseAsync(CancellationToken.None);

            var article = Pikachu();
            article.Id = 0;
            article.Photos = ["a.jpg", "b.jpg"];
            article.Cotes = [new Cote { Source = SourceCote.Cardmarket, Libelle = "Version standard", PrixMarche = 0.25m, Retenue = true }];
            await service.EnregistrerAsync(article, CancellationToken.None);

            // Deuxième enregistrement : les cotes sont remplacées, pas ajoutées.
            article.Etat = EtatCarte.Bon;
            article.Photos.Add("c.jpg");
            article.Cotes =
            [
                new Cote { Source = SourceCote.Cardmarket, Libelle = "Version standard", PrixMarche = 0.30m },
                new Cote { Source = SourceCote.Tcgplayer, Libelle = "Version normale", Devise = "USD", PrixMarche = 0.27m, Retenue = true },
            ];
            await service.EnregistrerAsync(article, CancellationToken.None);

            var relu = Assert.Single(await service.ListerAsync(CancellationToken.None));
            Assert.Equal(EtatCarte.Bon, relu.Etat);
            Assert.Equal(1.5m, relu.PrixRetenu);
            Assert.Equal(["a.jpg", "b.jpg", "c.jpg"], relu.Photos);
            Assert.Equal([0.30m, 0.27m], relu.Cotes.OrderBy(c => c.Source).Select(c => c.PrixMarche!.Value));
            Assert.NotEqual(default, relu.CreeLeUtc);

            await service.SupprimerAsync(relu.Id, CancellationToken.None);
            Assert.Empty(await service.ListerAsync(CancellationToken.None));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(chemin);
        }
    }

    private sealed class FabriqueTest(string chemin) : IDbContextFactory<ContexteAnnonces>
    {
        public ContexteAnnonces CreateDbContext() =>
            new(new DbContextOptionsBuilder<ContexteAnnonces>().UseSqlite($"Data Source={chemin}").Options);
    }
}
