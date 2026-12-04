using FlashCote.Bureau.Services;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using FlashCote.Coeur.Modele;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;

namespace FlashCote.Bureau.Tests;

/// <summary>Section Numismatique dans la vraie fenêtre : fiche d'une pièce, état, annonce, enregistrement. Sans réseau.</summary>
public class NumismatiqueTests
{
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Une_piece_se_decrit_avec_son_annee_son_pays_et_son_etat_numismatique()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-pieces-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            Assert.Contains(Jeu.Numismatique, vueModele.Jeux);
            vueModele.JeuCourant = Jeu.Numismatique;
            Assert.Equal("Nouvelle pièce", vueModele.BoutonNouveau);
            vueModele.NouvelleCarteCommand.Execute(null);
            var piece = vueModele.Selection!;
            Dispatcher.UIThread.RunJobs();

            Assert.True(piece.EstPiece);
            Assert.Equal("Pièce à identifier", piece.Resume);
            Assert.Contains("Pas de catalogue en ligne pour les pièces", vueModele.AideRecherche);
            Assert.StartsWith("Pas encore de cote pour cette pièce", piece.Explication);
            Assert.Contains("avers", piece.AidePhotos);
            Assert.StartsWith("Nouvelle pièce", vueModele.Message);

            // Fiche : libellés de pièce ; ni langue, ni numérotation, ni produit scellé.
            Assert.True(Visible(fenetre, "Année"));
            Assert.True(Visible(fenetre, "Pays"));
            Assert.True(Visible(fenetre, "Qualité de frappe"));
            Assert.True(Visible(fenetre, "3. État et quantité"));
            Assert.False(Visible(fenetre, "Langue"));
            Assert.False(Visible(fenetre, "Numérotation"));
            Assert.DoesNotContain(fenetre.GetLogicalDescendants().OfType<CheckBox>(), c => Equals(c.Content, "Produit neuf scellé") && c.IsEffectivelyVisible);

            piece.Nom = "10 francs Génie de la Bastille";
            piece.Numero = "1988";
            piece.Extension = "France";
            piece.Version = "BE";
            piece.Etat = EtatCarte.Excellent;
            Dispatcher.UIThread.RunJobs();

            // L'état se choisit dans l'échelle française.
            var etat = fenetre.FindControl<ComboBox>("EtatPiece")!;
            Assert.True(etat.IsEffectivelyVisible);
            Assert.Equal(EtatCarte.Excellent, etat.SelectedItem);
            Assert.Contains(etat.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "SUP (superbe)");

            Assert.Equal("Pièce 10 francs Génie de la Bastille - 1988 - BE - France - SUP", piece.Titre);
            Assert.Contains("Qualité de frappe : BE (belle épreuve)", piece.Description);
            Assert.Equal("10 francs Génie de la Bastille 1988", piece.Resume);
            Assert.Equal("Toutes les pièces (1)", vueModele.Dossiers[0].Affichage);

            // Prix saisi, puis export : sans catégorie des pièces, rien ne part et le message le dit.
            piece.PrixRetenu = 15m;
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.Contains("1 pièce(s) non exportée(s)", vueModele.Message);
            Assert.False(piece.EstExportee);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "piece");

            await vueModele.EnregistrerToutAsync();
            var relue = Assert.Single(await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None));
            Assert.Equal(Jeu.Numismatique, relue.Jeu);
            Assert.Equal("BE", relue.Version);
            Assert.Equal(EtatCarte.Excellent, relue.Etat);

            // Retour dans une section de cartes : les libellés de cartes reviennent.
            vueModele.JeuCourant = Jeu.Topps;
            vueModele.NouvelleCarteCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Nouvelle carte", vueModele.BoutonNouveau);
            Assert.True(Visible(fenetre, "Langue"));
            Assert.False(fenetre.FindControl<ComboBox>("EtatPiece")!.IsEffectivelyVisible);
            fenetre.Close();
        }
        finally
        {
            await services.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(racine, recursive: true);
        }
    }

    /// <summary>
    /// Vraie IA sur une vraie pièce (10 francs Génie de la Bastille 1988, photos libres de Wikimedia
    /// Commons), déposée avers et revers dans un lot de la section Pokémon : elle est reconnue comme
    /// une pièce, relue avec la consigne des pièces et rangée dans la section Numismatique.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "IA")]
    public async Task La_vraie_ia_reconnait_une_piece_deposee_parmi_les_cartes()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-ia-piece-{Guid.NewGuid():N}");
        var depot = Path.Combine(racine, "depot");
        Directory.CreateDirectory(depot);
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            using (var http = new HttpClient())
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("FlashCoteTests/1.0");
                const string commons = "https://commons.wikimedia.org/wiki/Special:FilePath/";
                await File.WriteAllBytesAsync(Path.Combine(depot, "1-avers.jpg"),
                    await http.GetByteArrayAsync(commons + "10%20Francs%20(1988)%20-%20Vorderseite.jpg?width=800"));
                await File.WriteAllBytesAsync(Path.Combine(depot, "2-revers.jpg"),
                    await http.GetByteArrayAsync(commons + "10%20Francs%20(1988)%20-%20R%C3%BCckseite.jpg?width=800"));
            }

            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv")) { DossierChoisi = depot };
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            vueModele.JeuCourant = Jeu.Pokemon;
            vueModele.RectoVerso = true;
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);

            Assert.True(vueModele.Articles.Count == 0, $"{vueModele.Message} | {string.Join(" / ", vueModele.Articles.Select(a => a.Remarque))}");
            vueModele.JeuCourant = Jeu.Numismatique;
            var piece = Assert.Single(vueModele.Articles);
            Assert.Equal(2, piece.Photos.Count);
            Assert.Contains("10 francs", piece.Nom, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Bastille", piece.Nom, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("1988", piece.Numero);
            Assert.Equal("France", piece.Extension);
            Assert.Equal("", piece.Version);
            Assert.False(piece.EstGradee);
            Assert.Contains("section Numismatique", piece.Remarque);
            Assert.StartsWith("Pièce 10 francs", piece.Titre, StringComparison.OrdinalIgnoreCase);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "ia-piece", attendreImage: false);
            fenetre.Close();
        }
        finally
        {
            await services.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(racine, recursive: true);
        }
    }

    private static bool Visible(Window fenetre, string libelle) =>
        fenetre.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == libelle && t.IsEffectivelyVisible);
}
