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
/// Ce que la liste des cartes affiche réellement, ligne par ligne. Défaut rencontré : avec le panneau
/// à recyclage de lignes, créer une carte faisait afficher la nouvelle à la place de la précédente,
/// alors que les données étaient justes. Les tests qui ne regardent que les données ne le voyaient pas.
/// </summary>
public class ListeAfficheeTests
{
    /// <summary>Nom affiché sur chaque ligne de la liste des cartes, dans l'ordre de l'écran.</summary>
    public static List<string?> LignesAffichees(MainWindow fenetre, MainViewModel vueModele)
    {
        Dispatcher.UIThread.RunJobs();
        var liste = fenetre.GetVisualDescendants().OfType<ListBox>().Single(l => ReferenceEquals(l.ItemsSource, vueModele.Articles));
        return Enumerable.Range(0, vueModele.Articles.Count)
            .Select(rang => liste.ContainerFromIndex(rang)?.GetVisualDescendants().OfType<TextBlock>().FirstOrDefault()?.Text)
            .ToList();
    }

    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Chaque_ligne_de_la_liste_montre_sa_propre_carte()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-liste-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 900 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Topps;

            // Le défaut n'apparaissait que si la liste avait déjà été affichée avant l'ajout :
            // d'où les pauses, qui laissent l'écran se mettre à jour comme dans l'usage réel.
            foreach (var nom in new[] { "A", "B", "C", "D" })
            {
                vueModele.NouvelleCarteCommand.Execute(null);
                Assert.Equal("Carte à identifier", LignesAffichees(fenetre, vueModele)[0]);
                vueModele.Selection!.Nom = nom;
                await Task.Delay(150);
                Assert.Equal(vueModele.Articles.Select(a => a.Resume), LignesAffichees(fenetre, vueModele));
            }

            Assert.Equal(["D", "C", "B", "A"], LignesAffichees(fenetre, vueModele));

            // Suppression d'une ligne du milieu, puis changement de section et retour.
            await vueModele.SupprimerCarteCommand.ExecuteAsync(vueModele.Articles[1]);
            Assert.Equal(["D", "B", "A"], LignesAffichees(fenetre, vueModele));
            vueModele.JeuCourant = Jeu.Pokemon;
            Assert.Empty(LignesAffichees(fenetre, vueModele));
            vueModele.JeuCourant = Jeu.Topps;
            Assert.Equal(["D", "B", "A"], LignesAffichees(fenetre, vueModele));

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
