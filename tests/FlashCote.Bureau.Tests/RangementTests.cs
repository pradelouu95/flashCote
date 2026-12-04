using FlashCote.Bureau.Services;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using FlashCote.Coeur.Modele;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;

namespace FlashCote.Bureau.Tests;

/// <summary>
/// Glisser-déposer des cartes vers les dossiers, dans la vraie fenêtre : vrais clics pour la
/// sélection multiple, dépôts simulés sur la liste des dossiers. Sans réseau (cartes Topps).
/// </summary>
public class RangementTests
{
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Les_cartes_selectionnees_se_deposent_ensemble_sur_un_dossier()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-glisser-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Topps;

            foreach (var nom in new[] { "Mbappé", "Bellingham", "Yamal" })
            {
                vueModele.NouvelleCarteCommand.Execute(null);
                vueModele.Selection!.Nom = nom;
            }

            vueModele.NomDossier = "Classeur bleu";
            await vueModele.CreerDossierCommand.ExecuteAsync(null);
            vueModele.DossierCourant = vueModele.Dossiers[0];
            Dispatcher.UIThread.RunJobs();

            // Liste : Yamal, Bellingham, Mbappé (la dernière créée en tête).
            var liste = fenetre.FindControl<ListBox>("ListeCartes")!;
            var (yamal, bellingham, mbappe) = (vueModele.Articles[0], vueModele.Articles[1], vueModele.Articles[2]);

            // Un clic simple ne garde qu'une carte ; Ctrl + clic en ajoute une.
            Cliquer(fenetre, Ligne(liste, yamal), RawInputModifiers.None);
            Cliquer(fenetre, Ligne(liste, bellingham), RawInputModifiers.None);
            Assert.Equal([bellingham], liste.SelectedItems!.OfType<ArticleViewModel>());
            Assert.Same(bellingham, vueModele.Selection);
            Cliquer(fenetre, Ligne(liste, mbappe), RawInputModifiers.Control);
            Assert.Equal(2, liste.SelectedItems!.Count);

            // Glisser les deux sur « Classeur bleu » : le dossier survolé est mis en évidence, puis les deux y sont rangées.
            var dossiers = fenetre.FindControl<ListBox>("ListeDossiers")!;
            var classeur = LigneDossier(dossiers, "Classeur bleu");
            var donnees = Articles(bellingham, mbappe);
            var point = Centre(fenetre, classeur);
            fenetre.DragDrop(point, RawDragEventType.DragEnter, donnees, DragDropEffects.Move, RawInputModifiers.None);
            fenetre.DragDrop(point, RawDragEventType.DragOver, donnees, DragDropEffects.Move, RawInputModifiers.None);
            Assert.Contains("cible", classeur.Classes);
            fenetre.DragDrop(point, RawDragEventType.Drop, donnees, DragDropEffects.Move, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            Assert.DoesNotContain("cible", classeur.Classes);
            var idClasseur = vueModele.Dossiers.Single(d => d.Nom == "Classeur bleu").Id;
            Assert.Equal(idClasseur, bellingham.DossierId);
            Assert.Equal(idClasseur, mbappe.DossierId);
            Assert.Null(yamal.DossierId);
            Assert.Equal("2 articles rangés dans « Classeur bleu ».", vueModele.Message);
            Assert.Equal("Classeur bleu (2)", vueModele.Dossiers.Single(d => d.Id == idClasseur).Affichage);
            Assert.Equal("Sans dossier (1)", vueModele.Dossiers[1].Affichage);

            // « Toutes les cartes » n'est pas une cible : rien ne bouge.
            var toutes = LigneDossier(dossiers, "Toutes les cartes");
            var seule = Articles(yamal);
            fenetre.DragDrop(Centre(fenetre, toutes), RawDragEventType.DragOver, seule, DragDropEffects.Move, RawInputModifiers.None);
            Assert.DoesNotContain("cible", toutes.Classes);
            fenetre.DragDrop(Centre(fenetre, toutes), RawDragEventType.Drop, seule, DragDropEffects.Move, RawInputModifiers.None);
            Assert.Null(yamal.DossierId);

            // « Sans dossier » retire une carte de son dossier.
            // Un vrai glisser survole toujours la cible avant de déposer.
            var sansDossier = Centre(fenetre, LigneDossier(dossiers, "Sans dossier"));
            var mbappeSeul = Articles(mbappe);
            fenetre.DragDrop(sansDossier, RawDragEventType.DragOver, mbappeSeul, DragDropEffects.Move, RawInputModifiers.None);
            fenetre.DragDrop(sansDossier, RawDragEventType.Drop, mbappeSeul, DragDropEffects.Move, RawInputModifiers.None);
            Assert.Null(mbappe.DossierId);
            Assert.Equal("« Mbappé » retiré de son dossier.", vueModele.Message);

            // Départ d'un vrai glisser depuis une ligne : appui, puis déplacement au-delà du seuil.
            // La plateforme sans écran ne sait pas mener un glisser jusqu'au bout ; on vérifie que le
            // départ ne casse rien et que la sélection reste celle du clic.
            var depart = Centre(fenetre, Ligne(liste, yamal));
            fenetre.MouseDown(depart, MouseButton.Left, RawInputModifiers.None);
            fenetre.MouseMove(depart + new Point(0, 40), RawInputModifiers.LeftMouseButton);
            fenetre.MouseUp(depart + new Point(0, 40), MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.Same(yamal, vueModele.Selection);

            // Tout est en base.
            await vueModele.EnregistrerToutAsync();
            var relus = await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None);
            Assert.Equal(idClasseur, relus.Single(a => a.Nom == "Bellingham").DossierId);
            Assert.Null(relus.Single(a => a.Nom == "Mbappé").DossierId);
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
    /// Typhlosion 18/111 Neo Genesis sur le vrai catalogue : édition illimitée cochée par défaut ;
    /// la case « 1ère édition » bascule la cote, le prix et l'annonce, et survit à l'enregistrement.
    /// Avec la photo du propriétaire (variable <c>ANNONCES_PHOTO_TYPHLOSION</c>, carte sans tampon),
    /// la vraie IA doit la lire en édition illimitée.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Reseau")]
    public async Task La_case_premiere_edition_bascule_la_cote_et_l_annonce()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-edition-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Pokemon;
            vueModele.NouvelleCarteCommand.Execute(null);
            var carte = vueModele.Selection!;

            var photo = Environment.GetEnvironmentVariable("ANNONCES_PHOTO_TYPHLOSION");
            if (photo is { Length: > 0 } && File.Exists(photo))
            {
                var copie = Path.Combine(dossiers.Photos, "typhlosion" + Path.GetExtension(photo));
                File.Copy(photo, copie);
                carte.Photos.Add(copie);
                await vueModele.ReconnaitreCommand.ExecuteAsync(null);
                Assert.False(carte.PremiereEdition, "La vraie IA a vu un tampon « Édition 1 » qui n'existe pas.");
            }

            vueModele.TexteRecherche = "Typhlosion 18/111";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            vueModele.ResultatChoisi = vueModele.Resultats.Single(r => r.Identifiant == "neo1-18");
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);

            Coeur.Modele.Cote CoteTcgplayer() => carte.Cotes.Single(c => c.Cote.Source == SourceCote.Tcgplayer && c.Retenue).Cote;
            Assert.True(carte.ProposeEditions);
            Assert.False(carte.PremiereEdition);
            Assert.Equal(Editions.IllimiteeHolo, CoteTcgplayer().Libelle);
            var prixIllimitee = carte.PrixConseille;
            Assert.DoesNotContain("1ère édition", carte.Titre);

            carte.PremiereEdition = true;
            Assert.Equal(Editions.PremiereHolo, CoteTcgplayer().Libelle);
            Assert.True(carte.PrixConseille > prixIllimitee);
            Assert.Contains("1ère édition", carte.Titre);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "premiere-edition");

            await vueModele.EnregistrerToutAsync();
            var relu = Assert.Single(await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None));
            Assert.True(relu.PremiereEdition);
            Assert.Equal(Editions.PremiereHolo, relu.Cotes.Single(c => c.Source == SourceCote.Tcgplayer && c.Retenue).Libelle);

            carte.PremiereEdition = false;
            Assert.Equal(Editions.IllimiteeHolo, CoteTcgplayer().Libelle);
            Assert.Equal(prixIllimitee, carte.PrixConseille);
            fenetre.Close();
        }
        finally
        {
            await services.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(racine, recursive: true);
        }
    }

    private static DataTransfer Articles(params ArticleViewModel[] articles)
    {
        var donnees = new DataTransfer();
        donnees.Add(DataTransferItem.Create(MainWindow.FormatArticles, articles));
        return donnees;
    }

    private static ListBoxItem Ligne(ListBox liste, ArticleViewModel article) =>
        liste.GetVisualDescendants().OfType<ListBoxItem>().Single(i => ReferenceEquals(i.DataContext, article));

    private static ListBoxItem LigneDossier(ListBox liste, string nom) =>
        liste.GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.DataContext is DossierViewModel d && d.Nom == nom);

    private static Point Centre(Window fenetre, Visual element) =>
        element.TranslatePoint(new Point(element.Bounds.Width / 3, element.Bounds.Height / 2), fenetre)!.Value;

    private static void Cliquer(Window fenetre, Visual element, RawInputModifiers modificateurs)
    {
        var point = Centre(fenetre, element);
        fenetre.MouseDown(point, MouseButton.Left, modificateurs);
        fenetre.MouseUp(point, MouseButton.Left, modificateurs);
        Dispatcher.UIThread.RunJobs();
    }
}
