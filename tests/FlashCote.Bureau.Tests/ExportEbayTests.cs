using FlashCote.Bureau.Services;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using Avalonia.Headless.XUnit;
using Microsoft.Extensions.DependencyInjection;

namespace FlashCote.Bureau.Tests;

/// <summary>
/// Réglages « Annonces eBay » dans la vraie fenêtre : lieu, retours, délai et modèle HTML de la
/// description, jusqu'à l'aperçu et au fichier exporté. Sans réseau (carte Topps, sans catalogue).
/// </summary>
public class ExportEbayTests
{
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Le_modele_html_et_les_conditions_de_vente_des_reglages_arrivent_dans_l_apercu_et_l_export()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-export-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            var interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv"));
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = interactions;
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 2300 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            // Les réglages s'ouvrent sur le modèle par défaut, avec la liste des champs disponibles.
            vueModele.OuvrirReglagesCommand.Execute(null);
            var reglages = vueModele.PanneauReglages!;
            Assert.Equal(ModeleDescription.ParDefaut, reglages.ModeleDescriptionEbay);
            Assert.Contains("{description} :", reglages.ChampsModeleEbay);
            Assert.Equal(3m, reglages.DelaiExpeditionEbay);
            Assert.False(reglages.RetoursEbayAcceptes);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "reglages-ebay", attendreImage: false);

            reglages.LieuEbay = "Lyon, France";
            reglages.DelaiExpeditionEbay = 2m;
            reglages.RetoursEbayAcceptes = true;
            reglages.ModeleDescriptionEbay = "<h1>Ma boutique</h1>" + Environment.NewLine + "<b>{titre}</b>" + Environment.NewLine + "{description}<p>Merci !</p>";
            reglages.EnregistrerCommand.Execute(null);
            Assert.Null(vueModele.PanneauReglages);

            var relus = MagasinReglages.Charger(dossiers.Reglages).AnnonceEbay;
            Assert.Equal("Lyon, France", relus.Lieu);
            Assert.Equal(2, relus.DelaiExpeditionJours);
            Assert.True(relus.RetoursAcceptes);
            Assert.StartsWith("<h1>Ma boutique</h1>", relus.ModeleDescription);

            // Une carte complète.
            vueModele.JeuCourant = Jeu.Topps;
            vueModele.NouvelleCarteCommand.Execute(null);
            var carte = vueModele.Selection!;
            carte.Nom = "Kylian Mbappé";
            carte.Numero = "12";
            carte.Extension = "Chrome 2024";
            carte.PrixRetenu = 8m;

            // Aperçu : le navigateur reçoit un fichier où le modèle est rempli pour cette carte.
            await vueModele.ApercuEbayCommand.ExecuteAsync(null);
            Assert.Contains("Aperçu", vueModele.Message);
            var apercu = await File.ReadAllTextAsync(interactions.LienOuvert!.LocalPath);
            Assert.Contains("<h1>Ma boutique</h1> <b>Carte Topps Kylian Mbappé", apercu);
            Assert.Contains(">Numéro</td><td style=\"padding:4px 0\">12</td></tr>", apercu);
            Assert.Contains("<p>Merci !</p></body>", apercu);
            Assert.DoesNotContain("{titre}", apercu);

            // Export : la même description, sur une seule ligne, avec le lieu, les retours et le délai.
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            var lignes = await File.ReadAllLinesAsync(interactions.CheminCsv);
            Assert.Equal(3, lignes.Length);
            Assert.Contains("<h1>Ma boutique</h1> <b>Carte Topps Kylian Mbappé", lignes[2]);
            Assert.EndsWith(",\"Lyon, France\",ReturnsAccepted,2", lignes[2]);

            // « Remettre le modèle par défaut » ; un modèle vidé redonne une description en texte simple.
            vueModele.OuvrirReglagesCommand.Execute(null);
            vueModele.PanneauReglages!.ModeleDescriptionEbay = "";
            vueModele.PanneauReglages.EnregistrerCommand.Execute(null);
            carte.EstExportee = false;
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.DoesNotContain("<h1>", (await File.ReadAllLinesAsync(interactions.CheminCsv))[2]);
            vueModele.OuvrirReglagesCommand.Execute(null);
            vueModele.PanneauReglages!.RemettreModeleEbayParDefautCommand.Execute(null);
            Assert.Equal(ModeleDescription.ParDefaut, vueModele.PanneauReglages.ModeleDescriptionEbay);

            fenetre.Close();
        }
        finally
        {
            await services.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(racine, recursive: true);
        }
    }
}
