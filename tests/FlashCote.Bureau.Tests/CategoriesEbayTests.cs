using System.Net;
using System.Text;
using FlashCote.Bureau.Services;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;

namespace FlashCote.Bureau.Tests;

/// <summary>
/// Catégorie eBay choisie dans la fiche de chaque article, parmi toutes celles d'eBay (simulé), et
/// catégorie par défaut des Réglages, dans la vraie fenêtre.
/// </summary>
public class CategoriesEbayTests
{
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task La_categorie_se_choisit_dans_la_fiche_parmi_celles_d_ebay_et_part_dans_l_export()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-categories-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var reglagesInitiaux = new Reglages();
        reglagesInitiaux.Ebay.ClesBacASable.IdentifiantApplication = "MonAppli-SBX-123";
        reglagesInitiaux.Ebay.ClesBacASable.NomRedirection = "Moi-MonAppli-SBX-abcd";
        MagasinReglages.Enregistrer(dossiers.Reglages, reglagesInitiaux);
        var ebay = new EbaySimule();
        var services = App.ConstruireServices(dossiers, ebay);
        try
        {
            services.GetRequiredService<ServiceCompteEbay>().EnregistrerSecret("secret-de-test");
            var export = Path.Combine(racine, "export.csv");
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(export);
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 2400 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            // Une pièce complète : sans catégorie dans sa fiche, elle ne part pas et le message dit où aller.
            vueModele.JeuCourant = Jeu.Numismatique;
            vueModele.NouvelleCarteCommand.Execute(null);
            var piece = vueModele.Selection!;
            piece.Nom = "2 euros commémorative";
            piece.Numero = "2012";
            piece.PrixRetenu = 5m;
            Dispatcher.UIThread.RunJobs();
            Assert.StartsWith("À choisir", piece.CategorieEbayAffichee);
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.Contains("1 pièce(s) non exportée(s) : choisissez d'abord leur catégorie eBay dans leur fiche", vueModele.Message);

            // Recherche parmi toutes les catégories d'eBay : la liste est téléchargée une seule fois.
            vueModele.RechercheCategorie = "pieces euro";
            await vueModele.ChercherCategorieCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(
                ["45148 — Monnaies > Pièces euro > France", "45149 — Monnaies > Pièces euro > Allemagne"],
                vueModele.CategoriesProposees.Select(c => c.Affichage));
            Assert.Equal(1, ebay.Telechargements);
            var propositions = fenetre.GetVisualDescendants().OfType<ItemsControl>().Single(c => c.Name == "CategoriesProposees");
            var boutons = propositions.GetVisualDescendants().OfType<Button>().ToList();
            Assert.Equal(2, boutons.Count);
            Assert.True(boutons[0].IsEffectivelyVisible);

            // Un clic sur une proposition la donne à la fiche.
            boutons[0].Command!.Execute(boutons[0].CommandParameter);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("45148", piece.CategorieEbay);
            Assert.Equal("45148 — Monnaies > Pièces euro > France", piece.CategorieEbayAffichee);
            Assert.Equal(piece.CategorieEbayAffichee, fenetre.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "CategorieEbay").Text);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "fiche-categorie-ebay", attendreImage: false);

            // Une carte garde la catégorie par défaut tant qu'on ne lui en donne pas ; elle peut y revenir.
            vueModele.JeuCourant = Jeu.Topps;
            vueModele.NouvelleCarteCommand.Execute(null);
            var carte = vueModele.Selection!;
            carte.Nom = "Kylian Mbappé";
            carte.Numero = "12";
            carte.PrixRetenu = 8m;
            Assert.Equal("Catégorie par défaut des Réglages", carte.CategorieEbayAffichee);
            vueModele.RechercheCategorie = "cartes sport";
            await vueModele.ChercherCategorieCommand.ExecuteAsync(null);
            vueModele.ChoisirCategorieCommand.Execute(Assert.Single(vueModele.CategoriesProposees));
            Assert.Equal("261328", carte.CategorieEbay);
            Assert.True(carte.ACategorieEbay);
            vueModele.RetirerCategorieCommand.Execute(null);
            Assert.Equal("", carte.CategorieEbay);
            Assert.Equal(1, ebay.Telechargements);

            // Recherche sans résultat : le message le dit.
            vueModele.RechercheCategorie = "timbres";
            await vueModele.ChercherCategorieCommand.ExecuteAsync(null);
            Assert.Contains("Aucune catégorie eBay", vueModele.Message);
            Assert.Empty(vueModele.CategoriesProposees);

            // Réglages : une seule catégorie, celle par défaut, cherchée dans la même liste.
            vueModele.OuvrirReglagesCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            var panneau = vueModele.PanneauReglages!;
            Assert.Contains(fenetre.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Catégorie eBay par défaut" && t.IsEffectivelyVisible);
            Assert.Equal("183454", panneau.CategorieEbay);
            panneau.CategorieEbay = "cartes";
            panneau.EnregistrerCommand.Execute(null);
            Assert.Contains("est un nombre", panneau.Message);
            Assert.NotNull(vueModele.PanneauReglages);
            panneau.RechercheCategorie = "boosters";
            await panneau.ChercherCategorieCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            var resultats = fenetre.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "CategoriesTrouvees");
            Assert.True(resultats.IsEffectivelyVisible);
            resultats.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("183456", panneau.CategorieEbay);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "reglages-categorie-par-defaut", attendreImage: false);
            await panneau.MettreAJourCategoriesCommand.ExecuteAsync(null);
            Assert.Contains("6 catégories", panneau.MessageCategories);
            Assert.Equal(2, ebay.Telechargements);
            panneau.EnregistrerCommand.Execute(null);
            Assert.Null(vueModele.PanneauReglages);
            Assert.Equal("183456", MagasinReglages.Charger(dossiers.Reglages).CategorieEbay);

            // Export : la pièce part dans sa catégorie, la carte dans celle par défaut.
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.True(piece.EstExportee);
            var lignes = (await File.ReadAllTextAsync(export)).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
            Assert.Contains(",45148,", Assert.Single(lignes, l => l.StartsWith("Draft,PIECE-", StringComparison.Ordinal)));
            Assert.Contains(",183456,", Assert.Single(lignes, l => l.StartsWith("Draft,CARTE-", StringComparison.Ordinal)));

            // La catégorie de la fiche est enregistrée avec l'article.
            var relue = Assert.Single(await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None), a => a.Jeu == Jeu.Numismatique);
            Assert.Equal("45148", relue.CategorieEbay);
            Assert.Equal("Monnaies > Pièces euro > France", relue.CategorieEbayNom);
            fenetre.Close();
        }
        finally
        {
            await services.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(racine, recursive: true);
        }
    }

    /// <summary>eBay simulé : jeton de l'application et arbre des catégories. Tout autre appel échoue.</summary>
    private sealed class EbaySimule : HttpMessageHandler
    {
        public int Telechargements { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage requete, CancellationToken annulation)
        {
            var chemin = requete.RequestUri!.AbsolutePath;
            if (requete.RequestUri.Host == "api.sandbox.ebay.com" && chemin == "/identity/v1/oauth2/token")
            {
                return Repondre("""{"access_token":"jeton-appli","expires_in":7200}""");
            }

            if (requete.RequestUri.Host == "api.sandbox.ebay.com" && chemin == "/commerce/taxonomy/v1/category_tree/71")
            {
                Assert.Equal("Bearer jeton-appli", requete.Headers.Authorization?.ToString());
                Telechargements++;
                return Repondre("""
                    {"categoryTreeId":"71","rootCategoryNode":{"category":{"categoryId":"0","categoryName":"Root"},"childCategoryTreeNodes":[
                      {"category":{"categoryId":"11116","categoryName":"Monnaies"},"childCategoryTreeNodes":[
                        {"category":{"categoryId":"3411","categoryName":"Pièces euro"},"childCategoryTreeNodes":[
                          {"category":{"categoryId":"45148","categoryName":"France"},"leafCategoryTreeNode":true},
                          {"category":{"categoryId":"45149","categoryName":"Allemagne"},"leafCategoryTreeNode":true}]},
                        {"category":{"categoryId":"3500","categoryName":"Pièces France"},"leafCategoryTreeNode":true}]},
                      {"category":{"categoryId":"2536","categoryName":"Cartes à collectionner"},"childCategoryTreeNodes":[
                        {"category":{"categoryId":"183454","categoryName":"Cartes à l'unité"},"leafCategoryTreeNode":true},
                        {"category":{"categoryId":"183456","categoryName":"Boosters scellés"},"leafCategoryTreeNode":true},
                        {"category":{"categoryId":"261328","categoryName":"Cartes de sport à l'unité"},"leafCategoryTreeNode":true}]}]}}
                    """);
            }

            throw new HttpRequestException("Appel réseau non simulé : " + requete.RequestUri.Host);
        }

        private static Task<HttpResponseMessage> Repondre(string json) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
    }
}
