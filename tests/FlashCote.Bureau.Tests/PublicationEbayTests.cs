using System.Net;
using System.Text;
using System.Text.Json;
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
/// Mise en vente directe sur eBay dans la vraie fenêtre, eBay étant simulé : choix des règles de
/// vente dans les Réglages, vérification, mise en vente, carte marquée exportée.
/// </summary>
public class PublicationEbayTests
{
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Une_carte_se_verifie_puis_se_met_en_vente_avec_les_regles_choisies_dans_les_reglages()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-publication-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var reglagesInitiaux = new Reglages();
        reglagesInitiaux.Ebay.ClesBacASable.IdentifiantApplication = "MonAppli-SBX-123";
        reglagesInitiaux.Ebay.ClesBacASable.NomRedirection = "Moi-MonAppli-SBX-abcd";
        reglagesInitiaux.AnnonceEbay.Lieu = "Lyon, France";
        MagasinReglages.Enregistrer(dossiers.Reglages, reglagesInitiaux);
        var ebay = new EbaySimule();
        var services = App.ConstruireServices(dossiers, ebay);
        try
        {
            // Compte vendeur déjà connecté : clé secrète et jetons au coffre.
            services.GetRequiredService<ServiceCompteEbay>().EnregistrerSecret("secret-de-test");
            services.GetRequiredService<ICoffreSecrets>().Ecrire("ebay.bac-a-sable.jetons", JsonSerializer.Serialize(
                new JetonsEbay("acces-vendeur", DateTime.UtcNow.AddHours(1), "durable-1", DateTime.UtcNow.AddMonths(12), "vendeur_test")));

            var photo = Path.Combine(racine, "recto.jpg");
            await File.WriteAllBytesAsync(photo, [0xFF, 0xD8, 0xFF, 0xD9]);
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 2300 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            vueModele.JeuCourant = Jeu.Topps;
            vueModele.NouvelleCarteCommand.Execute(null);
            var carte = vueModele.Selection!;
            carte.Nom = "Kylian Mbappé";
            carte.Numero = "12";
            carte.PrixRetenu = 8m;
            carte.Photos.Add(photo);
            Dispatcher.UIThread.RunJobs();
            Assert.Contains(fenetre.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "Vérifier sur eBay");
            Assert.Contains(fenetre.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "Mettre en vente sur eBay");

            // Sans règles de vente choisies : rien ne part, et le message dit où aller.
            await vueModele.PublierEbayCommand.ExecuteAsync(null);
            Assert.Contains("Lire mes règles de vente", vueModele.Message);
            Assert.Empty(ebay.Appels);
            Assert.False(carte.EstExportee);

            // Réglages : les règles du compte se lisent, la seule règle d'une rubrique est choisie d'office.
            vueModele.OuvrirReglagesCommand.Execute(null);
            var compte = vueModele.PanneauReglages!.Ebay;
            Assert.Null(compte.RegleLivraison);
            await compte.LireReglesCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(["Lettre suivie", "Colissimo"], compte.ReglesLivraison.Select(r => r.Nom));
            Assert.Null(compte.RegleLivraison);
            Assert.Equal("Retours 30 jours", compte.RegleRetours?.Nom);
            Assert.Equal("Paiement eBay", compte.ReglePaiement?.Nom);
            compte.RegleLivraison = compte.ReglesLivraison[1];
            var listeLivraison = fenetre.GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == "ChoixLivraison");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, listeLivraison.SelectedIndex);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "reglages-regles-ebay", attendreImage: false);

            // Le choix est enregistré aussitôt, et retrouvé à la réouverture des réglages.
            Assert.Equal(new RegleVenteEbay("112", "Colissimo"), MagasinReglages.Charger(dossiers.Reglages).AnnonceEbay.RegleLivraison);
            vueModele.PanneauReglages.AnnulerCommand.Execute(null);
            vueModele.OuvrirReglagesCommand.Execute(null);
            Assert.Equal("Colissimo", vueModele.PanneauReglages!.Ebay.RegleLivraison?.Nom);
            vueModele.PanneauReglages.AnnulerCommand.Execute(null);
            vueModele.Selection = carte;

            // Vérification : eBay est interrogé, rien n'est mis en vente, la carte n'est pas marquée.
            await vueModele.VerifierEbayCommand.ExecuteAsync(null);
            Assert.Contains("rien n'a été mis en vente", vueModele.Message);
            Assert.Contains("0,35 €", vueModele.Message);
            Assert.Equal(["photo", "VerifyAddFixedPriceItem"], ebay.Appels);
            Assert.False(carte.EstExportee);

            // Mise en vente : l'annonce part avec la photo hébergée et les trois règles ; la carte est marquée.
            await vueModele.PublierEbayCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Contains("Annonce de test n° 110123456789", vueModele.Message);
            Assert.Equal("AddFixedPriceItem", ebay.Appels[^1]);
            Assert.Contains("<Title>" + carte.Titre + "</Title>", ebay.DerniereAnnonce);
            Assert.Contains("<PictureURL>https://i.ebayimg.com/images/g/abc/s-l1600.jpg</PictureURL>", ebay.DerniereAnnonce);
            Assert.Contains("<ShippingProfileID>112</ShippingProfileID>", ebay.DerniereAnnonce);
            Assert.Contains("<ReturnProfileID>211</ReturnProfileID>", ebay.DerniereAnnonce);
            Assert.Contains("<PaymentProfileID>311</PaymentProfileID>", ebay.DerniereAnnonce);
            Assert.True(carte.EstExportee);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "mise-en-vente-ebay", attendreImage: false);

            // Un second clic ne crée pas de doublon.
            var avant = ebay.Appels.Count;
            await vueModele.PublierEbayCommand.ExecuteAsync(null);
            Assert.Contains("doublon", vueModele.Message);
            Assert.Equal(avant, ebay.Appels.Count);

            // Refus d'eBay : son explication est affichée, la carte reste à mettre en vente.
            carte.EstExportee = false;
            ebay.Refuser = true;
            await vueModele.PublierEbayCommand.ExecuteAsync(null);
            Assert.Contains("eBay refuse cette annonce : La caractéristique « Sport » est manquante.", vueModele.Message);
            Assert.False(carte.EstExportee);
            Assert.False(vueModele.EstOccupe);

            // Le jeton ne se retrouve ni dans les réglages ni dans les logs.
            fenetre.Close();
            await services.DisposeAsync();
            Assert.DoesNotContain("acces-vendeur", await File.ReadAllTextAsync(dossiers.Reglages));
            foreach (var journal in Directory.GetFiles(dossiers.Logs))
            {
                Assert.DoesNotContain("acces-vendeur", await File.ReadAllTextAsync(journal));
            }
        }
        finally
        {
            await services.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(racine, recursive: true);
        }
    }

    /// <summary>eBay simulé : règles de vente, hébergement des photos et API Trading du bac à sable.</summary>
    private sealed class EbaySimule : HttpMessageHandler
    {
        public List<string> Appels { get; } = [];
        public string DerniereAnnonce { get; private set; } = "";
        public bool Refuser { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage requete, CancellationToken annulation)
        {
            var hote = requete.RequestUri!.Host;
            var chemin = requete.RequestUri.AbsolutePath;
            if (hote == "api.sandbox.ebay.com" && chemin.StartsWith("/sell/account/v1/", StringComparison.Ordinal))
            {
                Assert.Equal("Bearer acces-vendeur", requete.Headers.Authorization?.ToString());
                return Repondre(chemin switch
                {
                    "/sell/account/v1/fulfillment_policy" => """{"fulfillmentPolicies":[{"name":"Lettre suivie","fulfillmentPolicyId":"111"},{"name":"Colissimo","fulfillmentPolicyId":"112"}]}""",
                    "/sell/account/v1/return_policy" => """{"returnPolicies":[{"name":"Retours 30 jours","returnPolicyId":"211"}]}""",
                    _ => """{"paymentPolicies":[{"name":"Paiement eBay","paymentPolicyId":"311"}]}""",
                });
            }

            if (hote == "apim.sandbox.ebay.com" && chemin == "/commerce/media/v1_beta/image/create_image_from_file")
            {
                Appels.Add("photo");
                return Repondre("""{"imageUrl":"https://i.ebayimg.com/images/g/abc/s-l1600.jpg"}""", HttpStatusCode.Created);
            }

            if (hote == "api.sandbox.ebay.com" && chemin == "/ws/api.dll")
            {
                var appel = requete.Headers.GetValues("X-EBAY-API-CALL-NAME").Single();
                Assert.Equal("acces-vendeur", requete.Headers.GetValues("X-EBAY-API-IAF-TOKEN").Single());
                Appels.Add(appel);
                DerniereAnnonce = await requete.Content!.ReadAsStringAsync(annulation);
                return Repondre(Refuser
                    ? $"""<{appel}Response xmlns="urn:ebay:apis:eBLBaseComponents"><Ack>Failure</Ack><Errors><LongMessage>La caractéristique « Sport » est manquante.</LongMessage><ErrorCode>21919303</ErrorCode><SeverityCode>Error</SeverityCode></Errors></{appel}Response>"""
                    : $"""<{appel}Response xmlns="urn:ebay:apis:eBLBaseComponents"><Ack>Success</Ack><ItemID>{(appel == "AddFixedPriceItem" ? "110123456789" : "0")}</ItemID><Fees><Fee><Name>ListingFee</Name><Fee currencyID="EUR">0.35</Fee></Fee></Fees></{appel}Response>""");
            }

            throw new HttpRequestException("Appel réseau non simulé : " + hote);
        }

        private static HttpResponseMessage Repondre(string corps, HttpStatusCode statut = HttpStatusCode.OK) =>
            new(statut) { Content = new StringContent(corps, Encoding.UTF8) };
    }
}
