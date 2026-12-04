using FlashCote.Bureau.Services;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;

namespace FlashCote.Bureau.Tests;

/// <summary>
/// Traitement par lot dans la vraie fenêtre : un dossier de photos devient des cartes, sans intervention.
/// </summary>
public class LotTests
{
    /// <summary>Image valide la plus petite possible : le contenu ne compte pas quand l'IA est simulée.</summary>
    private static readonly byte[] Image = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    /// <summary>
    /// Sans réseau ni IA : cartes Topps (sans catalogue), IA simulée. Vérifie l'ordre, les remarques,
    /// le rangement des photos, l'enregistrement, le refus d'un nombre impair et l'arrêt sur panne.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Un_dossier_de_photos_devient_des_cartes_et_les_doutes_sont_signales()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-lot-{Guid.NewGuid():N}");
        var depot = Path.Combine(racine, "depot");
        Directory.CreateDirectory(depot);
        var dossiers = new DossiersApplication(racine);
        var ia = new IdentificateurSimule(rang => rang switch
        {
            1 => new PropositionIdentification("Kylian Mbappé", "12", "Chrome 2024", "Français", 0.95),
            2 => new PropositionIdentification("Jude Bellingham", "7", null, "Anglais", 0.4),
            3 => null,
            4 => new PropositionIdentification("Lamine Yamal", "19", null, "Français", 0.9),
            _ => throw new IdentificationException("Claude Code n'est pas connecté."),
        });
        var services = App.ConstruireServices(dossiers, identificateur: ia);
        try
        {
            var interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv")) { DossierChoisi = depot };
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = interactions;
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Topps;

            // Dossier vide : rien ne se passe.
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);
            Assert.Contains("Aucune photo", vueModele.Message);

            // Trois photos, dont l'ordre naturel n'est pas l'ordre alphabétique.
            foreach (var nom in new[] { "IMG_10.png", "IMG_2.png", "IMG_9.png" })
            {
                await File.WriteAllBytesAsync(Path.Combine(depot, nom), Image);
            }

            // Recto-verso avec un nombre impair de photos : refus, aucune carte, aucun appel à l'IA.
            vueModele.RectoVerso = true;
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);
            Assert.Contains("nombre pair", vueModele.Message);
            Assert.Empty(vueModele.Articles);
            Assert.Equal(0, ia.Lectures);
            Assert.Equal(2, Coeur.Prix.MagasinReglages.Charger(dossiers.Reglages).Lot.PhotosParCarte);

            vueModele.RectoVerso = false;
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);

            Assert.Contains("3 carte(s) créée(s) sur 3 dans Topps, dont 3 à vérifier", vueModele.Message);
            Assert.False(vueModele.LotEnCours);
            Assert.Equal(3, vueModele.Articles.Count);

            // Dans l'ordre des fichiers : IMG_2, IMG_9, IMG_10.
            var (premiere, deuxieme, troisieme) = (vueModele.Articles[0], vueModele.Articles[1], vueModele.Articles[2]);
            Assert.Equal("Kylian Mbappé", premiere.Nom);
            Assert.Equal("12", premiere.Numero);
            Assert.Equal("Chrome 2024", premiere.Extension);
            Assert.Contains("Kylian Mbappé", premiere.Titre);
            Assert.Contains("sans catalogue", premiere.Remarque);
            Assert.DoesNotContain("hésitait", premiere.Remarque);

            Assert.Equal("Jude Bellingham", deuxieme.Nom);
            Assert.Equal("Anglais", deuxieme.Langue);
            Assert.Contains("hésitait", deuxieme.Remarque);

            Assert.False(troisieme.EstIdentifiee);
            Assert.Contains("n'a pas reconnu", troisieme.Remarque);

            // Chaque carte a sa copie de photo ; les originaux sont rangés, plus rien à la racine du dossier.
            Assert.All(vueModele.Articles, carte =>
            {
                Assert.True(carte.EstASurveiller);
                var photo = Assert.Single(carte.Photos);
                Assert.StartsWith(dossiers.Photos, photo);
                Assert.True(File.Exists(photo));
            });
            Assert.Empty(LotPhotos.Lister(depot));
            Assert.Equal(3, Directory.GetFiles(Path.Combine(depot, LotPhotos.DossierTraitees)).Length);

            // Tout est en base, remarque comprise ; « J'ai vérifié » la retire.
            var relues = await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None);
            Assert.Equal(3, relues.Count);
            Assert.All(relues, relue => Assert.NotEqual("", relue.Remarque));
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "lot", attendreImage: false);

            vueModele.Selection = premiere;
            vueModele.MarquerVerifieeCommand.Execute(null);
            Assert.False(premiere.EstASurveiller);
            await vueModele.EnregistrerToutAsync();
            relues = await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None);
            Assert.Equal("", relues.Single(r => r.Id == premiere.Article.Id).Remarque);

            // Relancer sur le même dossier ne recrée rien.
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);
            Assert.Contains("Aucune photo", vueModele.Message);
            Assert.Equal(3, vueModele.Articles.Count);

            // Panne de l'IA à la deuxième photo d'un nouveau lot : la première carte est gardée, le lot
            // s'arrête, la photo non traitée reste en place et sa copie est supprimée.
            await File.WriteAllBytesAsync(Path.Combine(depot, "IMG_20.png"), Image);
            await File.WriteAllBytesAsync(Path.Combine(depot, "IMG_21.png"), Image);
            await File.WriteAllBytesAsync(Path.Combine(depot, "IMG_22.png"), Image);
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);

            Assert.Contains("Traitement interrompu (Claude Code n'est pas connecté.)", vueModele.Message);
            Assert.Contains("1 carte(s) créée(s) sur 3", vueModele.Message);
            Assert.Equal(4, vueModele.Articles.Count);
            Assert.Equal("Lamine Yamal", vueModele.Articles[0].Nom);
            Assert.Equal(["IMG_21.png", "IMG_22.png"], LotPhotos.Lister(depot).Select(Path.GetFileName));
            Assert.Equal(4, Directory.GetFiles(dossiers.Photos).Length);
            Assert.False(vueModele.EstOccupe);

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
    /// Carte gradée lue par l'IA (simulée) : société, note et certificat reportés, titre et
    /// description adaptés, remarque sur le prix ; la gradation survit aux changements de sélection
    /// et à l'enregistrement, et se retire depuis la liste « Gradation ».
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Une_carte_gradee_lue_par_l_ia_est_preparee_pour_sa_note()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-gradee-{Guid.NewGuid():N}");
        var depot = Path.Combine(racine, "depot");
        Directory.CreateDirectory(depot);
        var ia = new IdentificateurSimule(rang => rang switch
        {
            1 => new PropositionIdentification("Kylian Mbappé", "12", "Chrome 2024", "Français", 0.95, Gradation: new GradationLue("PSA", "10", "87654321")),
            2 => new PropositionIdentification("Jude Bellingham", "7", "Chrome 2024", "Anglais", 0.95, Gradation: new GradationLue("BGS", null, null)),
            _ => new PropositionIdentification("Lamine Yamal", "19", "Chrome 2024", "Français", 0.95, Numerotation: "12/25", Parallele: "Gold Refractor"),
        });
        var services = App.ConstruireServices(new DossiersApplication(racine), identificateur: ia);
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv")) { DossierChoisi = depot };
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Topps;
            foreach (var nom in new[] { "1.png", "2.png", "3.png" })
            {
                await File.WriteAllBytesAsync(Path.Combine(depot, nom), Image);
            }

            await vueModele.TraiterDossierCommand.ExecuteAsync(null);
            var (psa, bgs, brute) = (vueModele.Articles[0], vueModele.Articles[1], vueModele.Articles[2]);

            Assert.True(psa.EstGradee);
            Assert.Equal("PSA 10", psa.LibelleGradation);
            Assert.Equal("87654321", psa.NumeroCertification);
            Assert.Contains("PSA 10", psa.Titre);
            Assert.DoesNotContain("Near Mint", psa.Titre);
            Assert.Contains("Numéro de certificat : 87654321", psa.Description);
            Assert.Contains("Topps · PSA 10", psa.SousTitre);
            Assert.Contains("PSA 10 : relevez les prix eBay pour cette note", psa.Remarque);

            Assert.Equal("BGS", bgs.SocieteGradation);
            Assert.Contains("n'a pas pu lire la note", bgs.Remarque);
            Assert.False(brute.EstGradee);
            Assert.Contains("État : Quasi neuf", brute.Description);

            // Numérotation et parallèle lus par l'IA : repris, et le parallèle signalé à vérifier.
            Assert.Equal("12/25", brute.Numerotation);
            Assert.Equal("Gold Refractor", brute.Version);
            Assert.Contains("Gold Refractor - 12/25", brute.Titre);
            Assert.Contains("Parallèle « Gold Refractor » proposé par l'IA", brute.Remarque);
            var relueBrute = (await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None)).Single(a => a.Id == brute.Article.Id);
            Assert.Equal(("12/25", "Gold Refractor"), (relueBrute.Numerotation, relueBrute.Version));

            // La liste déroulante affichée ne doit pas effacer la gradation en changeant de carte.
            vueModele.Selection = psa;
            Dispatcher.UIThread.RunJobs();
            vueModele.Selection = brute;
            Dispatcher.UIThread.RunJobs();
            vueModele.Selection = psa;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("PSA", psa.ChoixGradation);
            Assert.Equal(ArticleViewModel.NonGradee, brute.ChoixGradation);
            Assert.Equal("PSA 10", psa.LibelleGradation);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "gradee", attendreImage: false);

            // Tout est en base.
            await vueModele.EnregistrerToutAsync();
            var relue = (await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None))
                .Single(a => a.Id == psa.Article.Id);
            Assert.Equal(("PSA", "10", "87654321"), (relue.SocieteGradation, relue.NoteGradation, relue.NumeroCertification));

            // L'utilisateur la déclare non gradée : l'état revient dans le titre.
            psa.ChoixGradation = ArticleViewModel.NonGradee;
            Assert.False(psa.EstGradee);
            Assert.Contains("Near Mint", psa.Titre);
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
    /// Carte créée dans la mauvaise section : le jeu reconnu par l'IA l'emporte, à la lecture
    /// manuelle comme dans un lot. Sans réseau : le jeu reconnu est Topps, sans catalogue.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Une_carte_creee_dans_la_mauvaise_section_passe_dans_celle_de_son_jeu()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-jeu-{Guid.NewGuid():N}");
        var depot = Path.Combine(racine, "depot");
        Directory.CreateDirectory(depot);
        var ia = new IdentificateurSimule(_ => new PropositionIdentification("Kylian Mbappé", "12", "Chrome 2024", "Français", 0.95, JeuLu: Jeu.Topps));
        var services = App.ConstruireServices(new DossiersApplication(racine), identificateur: ia);
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv")) { DossierChoisi = depot };
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            // Lecture manuelle, depuis un dossier de la section Pokémon.
            vueModele.JeuCourant = Jeu.Pokemon;
            vueModele.NomDossier = "Classeur rouge";
            await vueModele.CreerDossierCommand.ExecuteAsync(null);
            vueModele.NouvelleCarteCommand.Execute(null);
            var carte = vueModele.Selection!;
            Assert.NotNull(carte.DossierId);
            var photo = Path.Combine(racine, "photo.png");
            await File.WriteAllBytesAsync(photo, Image);
            carte.Photos.Add(photo);
            await vueModele.ReconnaitreCommand.ExecuteAsync(null);

            Assert.Equal(Jeu.Topps, carte.Jeu);
            Assert.Null(carte.DossierId);
            Assert.Equal(Jeu.Topps, vueModele.JeuCourant);
            Assert.Same(carte, vueModele.Selection);
            Assert.Contains(carte, vueModele.Articles);
            Assert.Contains("C'est une carte Topps", vueModele.Message);
            Assert.Equal("Kylian Mbappé", carte.Nom);

            // Lot déposé depuis la section One Piece : la carte va dans Topps, avec une remarque.
            vueModele.JeuCourant = Jeu.OnePiece;
            await File.WriteAllBytesAsync(Path.Combine(depot, "1.png"), Image);
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);
            Assert.Empty(vueModele.Articles);
            vueModele.JeuCourant = Jeu.Topps;
            Assert.Equal(2, vueModele.Articles.Count);
            Assert.Contains(vueModele.Articles, a => a.Remarque.Contains("rangée dans la section Topps"));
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
    /// Vraie IA sur une vraie photo de carte gradée, créée exprès dans la mauvaise section (Pokémon).
    /// Photo fournie par la variable <c>ANNONCES_PHOTO_GRADEE</c> : One Piece OP02-001
    /// Edward.Newgate, Collect Aura 9.5. Consomme l'abonnement connecté.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "IA")]
    public async Task La_vraie_ia_lit_une_carte_gradee_et_corrige_sa_section()
    {
        var reelle = Environment.GetEnvironmentVariable("ANNONCES_PHOTO_GRADEE");
        Assert.SkipUnless(reelle is { Length: > 0 } && File.Exists(reelle), "Variable ANNONCES_PHOTO_GRADEE absente : aucune photo de carte gradée.");
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-ia-gradee-{Guid.NewGuid():N}");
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
            var photo = Path.Combine(dossiers.Photos, "gradee" + Path.GetExtension(reelle));
            File.Copy(reelle!, photo);
            carte.Photos.Add(photo);

            await vueModele.ReconnaitreCommand.ExecuteAsync(null);

            Assert.Equal(Jeu.OnePiece, carte.Jeu);
            Assert.Equal("Collect Aura", carte.SocieteGradation);
            Assert.Equal("9.5", carte.NoteGradation);
            Assert.Equal("Anglais", carte.Langue);
            Assert.Equal("OP02-001", vueModele.ResultatChoisi?.Identifiant);

            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);
            Assert.Contains("Collect Aura 9.5", carte.Titre);
            Assert.Contains("OP02-001", carte.Titre);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "ia-gradee");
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
    /// Vraie IA sur une vraie carte Topps numérotée : photos (recto puis verso, séparées par « ; »)
    /// données par la variable <c>ANNONCES_PHOTOS_TOPPS</c>. Carte du propriétaire : Thanos n° 158,
    /// Topps Chrome Marvel 2025, numérotée 040/100, parallèle rouge. Consomme l'abonnement connecté.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "IA")]
    public async Task La_vraie_ia_lit_la_numerotation_et_le_parallele_d_une_carte_topps()
    {
        var reelles = (Environment.GetEnvironmentVariable("ANNONCES_PHOTOS_TOPPS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
        Assert.SkipUnless(reelles.Length > 0 && reelles.All(File.Exists), "Variable ANNONCES_PHOTOS_TOPPS absente : aucune photo de carte Topps numérotée.");
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-ia-topps-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Topps;
            vueModele.NouvelleCarteCommand.Execute(null);
            var carte = vueModele.Selection!;
            for (var rang = 0; rang < reelles.Length; rang++)
            {
                var photo = Path.Combine(dossiers.Photos, $"topps-{rang}{Path.GetExtension(reelles[rang])}");
                File.Copy(reelles[rang], photo);
                carte.Photos.Add(photo);
            }

            await vueModele.ReconnaitreCommand.ExecuteAsync(null);

            Assert.Equal("158", carte.Numero);
            Assert.Equal("040/100", carte.Numerotation);
            Assert.False(string.IsNullOrWhiteSpace(carte.Version), "Aucun parallèle proposé.");
            Assert.Contains("040/100", carte.Titre);
            Assert.Contains(carte.Extension, carte.Titre);
            Assert.Contains("Numérotation : 040/100 (tirage limité à 100 exemplaires)", carte.Description);
            Assert.Contains("à vérifier", vueModele.Message);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "ia-topps", attendreImage: false);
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
    /// Produit scellé de bout en bout, sur les vrais fichiers Cardmarket : création, recherche,
    /// fiche et cote, quantité saisie dans le vrai champ, annonce, export eBay, relecture.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Reseau")]
    public async Task Un_produit_scelle_se_cherche_se_cote_et_s_exporte_avec_sa_quantite()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-scelle-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv"));
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = interactions;
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Pokemon;

            vueModele.NouveauProduitScelleCommand.Execute(null);
            var produit = vueModele.Selection!;
            Assert.True(produit.EstScelle);
            Assert.Equal("Produit à identifier", produit.Resume);
            Assert.Contains("Elite Trainer Box", vueModele.AideRecherche);

            vueModele.TexteRecherche = "151 Elite Trainer Box";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            Assert.StartsWith("scelle:", vueModele.ResultatChoisi?.Identifiant);
            Assert.Equal("151 Elite Trainer Box", vueModele.ResultatChoisi?.Nom);
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);

            Assert.Equal("151 Elite Trainer Box", produit.Nom);
            Assert.Equal("Elite Trainer Box", produit.Extension);
            var cote = Assert.Single(produit.Cotes);
            Assert.Equal(SourceCote.Cardmarket, cote.Cote.Source);
            Assert.True(produit.PrixConseille > 50m, $"Prix conseillé : {produit.PrixConseille}");
            Assert.Equal(cote.Cote.PrixMarche!.Value, produit.PrixConseille!.Value, 2);
            Assert.Equal("Pokémon 151 Elite Trainer Box - Français - Neuf scellé", produit.Titre);

            // Quantité saisie dans le vrai champ de la fenêtre.
            Dispatcher.UIThread.RunJobs();
            var champ = fenetre.GetVisualDescendants().OfType<Avalonia.Controls.NumericUpDown>()
                .Single(n => n.IsEffectivelyVisible && n.FormatString == "0");
            champ.Value = 3;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(3, produit.Quantite);
            Assert.Contains("Quantité disponible : 3", produit.Description);
            Assert.Contains("Scellé · × 3", produit.SousTitre);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "scelle", attendreImage: false);

            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            var ligne = (await File.ReadAllLinesAsync(interactions.CheminCsv))[2];
            Assert.Contains(",3,,1000,", ligne);

            await vueModele.EnregistrerToutAsync();
            var relu = Assert.Single(await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None));
            Assert.Equal((NatureArticle.ProduitScelle, 3), (relu.Nature, relu.Quantite));

            // Même parcours pour One Piece, en ne cochant la case qu'après coup.
            vueModele.JeuCourant = Jeu.OnePiece;
            vueModele.NouvelleCarteCommand.Execute(null);
            var display = vueModele.Selection!;
            display.EstScelle = true;
            vueModele.TexteRecherche = "Paramount War Booster Box";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            Assert.Equal("Paramount War Booster Box", vueModele.Resultats[0].Nom);
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);
            Assert.Equal("Display", display.Extension);
            Assert.True(display.PrixConseille > 50m);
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
    /// Vraie IA sur des images réelles de produits scellés (TCGplayer) : l'ETB 151, créée comme une
    /// carte, devient un produit scellé et se retrouve dans le catalogue ; la display Paramount War,
    /// déposée dans un lot depuis la section Pokémon, devient un produit One Piece coté.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "IA")]
    public async Task La_vraie_ia_reconnait_les_produits_scelles()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-ia-scelle-{Guid.NewGuid():N}");
        var depot = Path.Combine(racine, "depot");
        Directory.CreateDirectory(depot);
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            using (var http = new HttpClient())
            {
                await File.WriteAllBytesAsync(Path.Combine(dossiers.Photos, "etb.jpg"),
                    await http.GetByteArrayAsync("https://tcgplayer-cdn.tcgplayer.com/product/503313_in_1000x1000.jpg"));
                await File.WriteAllBytesAsync(Path.Combine(depot, "display.jpg"),
                    await http.GetByteArrayAsync("https://tcgplayer-cdn.tcgplayer.com/product/455866_in_1000x1000.jpg"));
            }

            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv")) { DossierChoisi = depot };
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            // Lecture manuelle : créée comme une carte, reconnue comme un produit.
            vueModele.JeuCourant = Jeu.Pokemon;
            vueModele.NouvelleCarteCommand.Execute(null);
            var etb = vueModele.Selection!;
            etb.Photos.Add(Path.Combine(dossiers.Photos, "etb.jpg"));
            await vueModele.ReconnaitreCommand.ExecuteAsync(null);

            Assert.True(etb.EstScelle, vueModele.Message);
            Assert.Equal("151 Elite Trainer Box", vueModele.ResultatChoisi?.Nom);
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);
            Assert.Equal("Elite Trainer Box", etb.Extension);
            Assert.True(etb.PrixConseille > 50m);

            // Lot depuis la section Pokémon : la display One Piece est rangée et cotée.
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.OnePiece;
            var display = Assert.Single(vueModele.Articles);
            Assert.True(display.EstScelle);
            Assert.Contains("Paramount War", display.Nom);
            Assert.Equal("Display", display.Extension);
            Assert.True(display.PrixConseille > 50m, display.Remarque);
            Assert.DoesNotContain("produits du catalogue correspondaient", display.Remarque);
            await ParcoursTests.CapturerAsync(fenetre, vueModele, "ia-scelle", attendreImage: false);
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
    /// IA simulée, vrais catalogues : la lecture mène à la bonne fiche, aux cotes, au prix et à
    /// l'annonce ; pour une carte à plusieurs versions, celle désignée par l'IA est retenue.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Reseau")]
    public async Task Le_lot_complete_les_cartes_avec_le_catalogue_les_cotes_et_la_version()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-lot-reseau-{Guid.NewGuid():N}");
        var depot = Path.Combine(racine, "depot");
        Directory.CreateDirectory(depot);
        var ia = new IdentificateurSimule(rang => rang switch
        {
            1 => new PropositionIdentification("Pikachu", "025/165", null, "Français", 0.97),
            2 => new PropositionIdentification("Carte Inexistante", "999/999", null, "Français", 0.9),
            _ => new PropositionIdentification("Sabo", "P-105", null, "Anglais", 0.95),
        })
        {
            ChoisirVersion = versions => new ChoixVersion(versions.Single(v => v.Libelle == "SP").Cle, 0.93),
        };
        var services = App.ConstruireServices(new DossiersApplication(racine), identificateur: ia);
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv")) { DossierChoisi = depot };
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            // Pokémon : une carte sûre, une carte que le catalogue ne connaît pas.
            await File.WriteAllBytesAsync(Path.Combine(depot, "1.png"), Image);
            await File.WriteAllBytesAsync(Path.Combine(depot, "2.png"), Image);
            vueModele.JeuCourant = Jeu.Pokemon;
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);

            Assert.Contains("2 carte(s) créée(s) sur 2 dans Pokémon, dont 1 à vérifier", vueModele.Message);
            var pikachu = vueModele.Articles[0];
            Assert.Equal("sv03.5-025", pikachu.Article.IdentifiantCarte);
            Assert.Equal("Pikachu", pikachu.Nom);
            Assert.True(pikachu.PrixConseille >= 1m);
            Assert.Contains("Pikachu", pikachu.Titre);
            Assert.Equal("", pikachu.Remarque);
            Assert.NotEqual(0, pikachu.Article.Id);

            var inconnue = vueModele.Articles[1];
            Assert.Equal("Carte Inexistante", inconnue.Nom);
            Assert.Equal("", inconnue.Article.IdentifiantCarte);
            Assert.Contains("introuvable dans le catalogue", inconnue.Remarque);

            // One Piece : numéro à plusieurs versions, l'IA désigne la SP.
            await File.WriteAllBytesAsync(Path.Combine(depot, "3.png"), Image);
            vueModele.JeuCourant = Jeu.OnePiece;
            await vueModele.TraiterDossierCommand.ExecuteAsync(null);

            var sabo = Assert.Single(vueModele.Articles);
            Assert.Equal("P-105", sabo.Article.IdentifiantCarte);
            Assert.Equal("SP", sabo.Version);
            Assert.True(sabo.PrixConseille > 0m);
            Assert.Equal("", sabo.Remarque);
            Assert.Equal(1, ia.ChoixDeVersion);

            await ParcoursTests.CapturerAsync(fenetre, vueModele, "lot-reseau");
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
    /// De bout en bout avec un appel réel à Claude Code (consomme l'abonnement connecté) : une photo
    /// déposée dans un dossier devient une carte identifiée, cotée et rédigée.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "IA")]
    public async Task Une_photo_deposee_devient_une_annonce_avec_la_vraie_ia()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-lot-ia-{Guid.NewGuid():N}");
        var depot = Path.Combine(racine, "depot");
        Directory.CreateDirectory(depot);
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            using (var http = new HttpClient())
            {
                await File.WriteAllBytesAsync(
                    Path.Combine(depot, "pikachu.png"),
                    await http.GetByteArrayAsync("https://assets.tcgdex.net/fr/sv/sv03.5/025/high.png"));
            }

            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new ParcoursTests.InteractionsFactices(Path.Combine(racine, "export.csv")) { DossierChoisi = depot };
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Pokemon;

            await vueModele.TraiterDossierCommand.ExecuteAsync(null);

            Assert.Contains("1 carte(s) créée(s) sur 1 dans Pokémon", vueModele.Message);
            var carte = Assert.Single(vueModele.Articles);
            Assert.Equal("sv03.5-025", carte.Article.IdentifiantCarte);
            Assert.Equal("025/165", carte.Numero);
            Assert.True(carte.PrixConseille >= 1m);
            Assert.Contains("Pikachu", carte.Titre);
            Assert.True(File.Exists(Path.Combine(depot, LotPhotos.DossierTraitees, "pikachu.png")));
            fenetre.Close();
        }
        finally
        {
            await services.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(racine, recursive: true);
        }
    }

    /// <summary>IA remplacée par des réponses écrites d'avance, selon le rang de l'appel.</summary>
    private sealed class IdentificateurSimule(Func<int, PropositionIdentification?> lire) : IIdentificateurCarte
    {
        public string Nom => "IA simulée";

        public int Lectures { get; private set; }

        public int ChoixDeVersion { get; private set; }

        public Func<IReadOnlyList<ImageVersion>, ChoixVersion?> ChoisirVersion { get; init; } = _ => null;

        public Task<PropositionIdentification?> IdentifierAsync(Jeu jeu, IReadOnlyList<string> cheminsPhotos, CancellationToken annulation)
        {
            Lectures++;
            return Task.FromResult(lire(Lectures));
        }

        public Task<ChoixVersion?> ChoisirVersionAsync(IReadOnlyList<string> cheminsPhotos, IReadOnlyList<ImageVersion> versions, CancellationToken annulation)
        {
            ChoixDeVersion++;
            return Task.FromResult(ChoisirVersion(versions));
        }
    }
}
