using FlashCote.Bureau.Services;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using FlashCote.Coeur.Modele;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;

namespace FlashCote.Bureau.Tests;

/// <summary>
/// La case « Déjà exportée vers eBay », manipulée à l'écran et non par le code : elle doit suivre
/// l'export, se décocher à la main et remettre alors la carte dans l'export suivant.
/// </summary>
public class CaseExporteeTests
{
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task La_case_exportee_se_coche_a_l_export_et_se_decoche_a_la_main()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-case-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv"));
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = interactions;
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1600 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            vueModele.JeuCourant = Jeu.Topps;
            vueModele.NouvelleCarteCommand.Execute(null);
            var carte = vueModele.Selection!;
            carte.Nom = "Kylian Mbappé";
            carte.PrixRetenu = 8m;
            Dispatcher.UIThread.RunJobs();

            var caseExportee = fenetre.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Content as string == "Déjà exportée vers eBay");
            Assert.False(caseExportee.IsChecked);

            // Fichier d'export déjà ouvert dans un autre programme : rien n'est écrit, la carte n'est pas
            // marquée exportée, et le message met en garde contre l'import de l'ancien fichier.
            await File.WriteAllTextAsync(interactions.CheminCsv, "ancien export");
            await using (new FileStream(interactions.CheminCsv, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            }

            Assert.Contains("RIEN N'A ÉTÉ EXPORTÉ", vueModele.Message);
            Assert.Contains("N'importez pas l'ancien fichier", vueModele.Message);
            Assert.False(carte.EstExportee);
            Assert.Equal("ancien export", await File.ReadAllTextAsync(interactions.CheminCsv));
            Assert.False(vueModele.EstOccupe);

            // Export : la case se coche d'elle-même.
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(carte.EstExportee);
            Assert.True(caseExportee.IsChecked);

            // Décochée à l'écran : la carte redevient exportable, et le reste après l'enregistrement automatique.
            caseExportee.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            Assert.False(carte.EstExportee);
            await vueModele.EnregistrerToutAsync();
            Dispatcher.UIThread.RunJobs();
            Assert.False(carte.EstExportee);
            Assert.False(caseExportee.IsChecked);
            var relue = Assert.Single(await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None));
            Assert.Equal(StatutArticle.Brouillon, relue.Statut);

            File.Delete(interactions.CheminCsv);
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.True(File.Exists(interactions.CheminCsv));

            // Recochée à l'écran sans export : elle est tenue pour exportée.
            caseExportee.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            caseExportee.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(carte.EstExportee);

            // Une seconde carte identifiée mais sans prix : l'export dit laquelle manque de prix, au lieu
            // d'affirmer que tout a déjà été exporté ; sa fiche le dit aussi, jusqu'à la saisie du prix.
            vueModele.NouvelleCarteCommand.Execute(null);
            var sansPrix = vueModele.Selection!;
            sansPrix.Nom = "Boa Hancock";
            Assert.Contains("il lui manque un prix", sansPrix.AvisExport);
            File.Delete(interactions.CheminCsv);
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.Contains("Rien à exporter. 1 carte(s) sans prix ou sans titre, non exportée(s) : « Boa Hancock »", vueModele.Message);
            Assert.DoesNotContain("déjà été", vueModele.Message);
            Assert.False(File.Exists(interactions.CheminCsv));
            Assert.False(sansPrix.EstExportee);

            sansPrix.PrixRetenu = 5m;
            Assert.Equal("", sansPrix.AvisExport);
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.Contains("1 brouillon(s) exporté(s)", vueModele.Message);
            Assert.True(sansPrix.EstExportee);
            Assert.Equal("", carte.AvisExport);
            vueModele.Selection = carte;
            Dispatcher.UIThread.RunJobs();

            // Modifier la carte ensuite ne doit pas changer la case.
            carte.Nom = "Kylian Mbappé 2";
            carte.PrixRetenu = 9m;
            Dispatcher.UIThread.RunJobs();
            Assert.True(carte.EstExportee);
            Assert.True(caseExportee.IsChecked);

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
