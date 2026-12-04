using FlashCote.Bureau.Services;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using FlashCote.Coeur.Modele;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;

[assembly: AvaloniaTestApplication(typeof(FlashCote.Bureau.Tests.ApplicationDeTest))]

namespace FlashCote.Bureau.Tests;

public static class ApplicationDeTest
{
    /// <summary>Application réelle, rendue par Skia sans écran pour pouvoir capturer la fenêtre.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .WithInterFont()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>
/// Premier parcours de bout en bout, dans la vraie fenêtre et sur les vraies sources de cotes :
/// créer, chercher, identifier, ajuster, valider, copier la fiche Vinted, exporter pour eBay.
/// Si la variable <c>ANNONCES_CAPTURE</c> contient un dossier, une capture de l'écran y est écrite.
/// </summary>
[Trait("Categorie", "Reseau")]
public class ParcoursTests
{
    [AvaloniaTheory]
    [InlineData(Jeu.Pokemon, "Pikachu 025", "sv03.5-025", "Pikachu", "025/165")]
    [InlineData(Jeu.OnePiece, "OP01-001", "OP01-001", "Roronoa Zoro", "OP01-001")]
    public async Task Le_premier_parcours_va_de_la_recherche_a_l_export(Jeu jeu, string recherche, string identifiant, string nom, string numero)
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-parcours-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = interactions;
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1500 };
            fenetre.Show();

            await vueModele.ChargerCommand.ExecuteAsync(null);
            Assert.Empty(vueModele.Articles);

            vueModele.JeuCourant = jeu;
            vueModele.NouvelleCarteCommand.Execute(null);
            var article = vueModele.Selection!;
            Assert.Equal(jeu, article.Jeu);
            vueModele.TexteRecherche = recherche;
            await vueModele.RechercherCommand.ExecuteAsync(null);
            vueModele.ResultatChoisi = vueModele.Resultats.Single(r => r.Identifiant == identifiant);
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);

            Assert.Equal(nom, article.Nom);
            Assert.Equal(numero, article.Numero);
            Assert.NotEqual(0, article.Article.Id);
            Assert.Contains(article.Cotes, c => c.Retenue && c.Cote.Source == SourceCote.Cardmarket);
            Assert.Contains(article.Cotes, c => c.Retenue && c.Cote.Source == SourceCote.Tcgplayer);
            Assert.True(article.PrixConseille >= 1m);
            Assert.Contains(nom, article.Titre);
            Assert.Contains("État : Quasi neuf", article.Description);

            // Changer l'état recalcule le prix et réécrit le texte tant qu'il n'a pas été retouché.
            // (L'état peut être absent du titre, limité à 80 caractères : il est vérifié dans la description.)
            var prixQuasiNeuf = article.PrixConseille;
            var titreQuasiNeuf = article.Titre;
            article.Etat = EtatCarte.Joue;
            Assert.True(article.PrixConseille <= prixQuasiNeuf);
            Assert.DoesNotContain("Near Mint", article.Titre);
            Assert.True(article.Titre.Contains("Joué") || article.Titre == titreQuasiNeuf.Replace(" - Near Mint", ""), article.Titre);
            Assert.Contains("État : Joué", article.Description);

            // Décocher toutes les cotes retire le prix conseillé et signale la carte.
            foreach (var cote in article.Cotes)
            {
                cote.Retenue = false;
            }

            Assert.Null(article.PrixConseille);
            Assert.True(article.AVerifier);

            // Sans prix, la carte n'est pas exportable : rien n'est écrit.
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.Contains("Rien à exporter. 1 carte(s) sans prix ou sans titre", vueModele.Message);
            Assert.False(File.Exists(interactions.CheminCsv));

            article.PrixRetenu = 3.5m;

            await vueModele.PreparerVintedCommand.ExecuteAsync(null);
            var assistant = interactions.Assistant!;
            await assistant.CopierCommand.ExecuteAsync("tout");
            Assert.Contains("3,50 €", interactions.TexteCopie);
            Assert.Contains(article.Titre, interactions.TexteCopie);

            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            var lignes = await File.ReadAllLinesAsync(interactions.CheminCsv);
            Assert.Equal(3, lignes.Length);
            Assert.StartsWith($"Draft,CARTE-{article.Article.Id},183454,", lignes[2]);
            Assert.Contains(",3.50,1,,4000,", lignes[2]);

            // Aucune validation manuelle : la carte complète part dans l'export, puis est marquée pour
            // ne pas être exportée une seconde fois.
            Assert.True(article.EstExportee);
            File.Delete(interactions.CheminCsv);
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.Contains("Rien de nouveau à exporter", vueModele.Message);
            Assert.False(File.Exists(interactions.CheminCsv));
            article.EstExportee = false;
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.True(File.Exists(interactions.CheminCsv));

            // Relecture depuis la base par une nouvelle session : tout a été enregistré, sans aucun bouton.
            await vueModele.EnregistrerToutAsync();
            var relu = Assert.Single(await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None));
            Assert.Equal(StatutArticle.Exportee, relu.Statut);
            Assert.Equal(3.5m, relu.PrixRetenu);
            Assert.Equal(EtatCarte.Joue, relu.Etat);
            Assert.Equal(article.Cotes.Count, relu.Cotes.Count);

            await CapturerAsync(fenetre, vueModele, jeu);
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
    /// Reconnaissance par l'IA dans la fenêtre, avec un appel réel à Claude Code : consomme
    /// l'abonnement connecté sur le poste. À lancer exprès : <c>dotnet test --filter "Categorie=IA"</c>.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "IA")]
    public async Task L_ia_lit_la_photo_et_propose_la_carte_sans_l_appliquer()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-ia-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.NouvelleCarteCommand.Execute(null);
            var article = vueModele.Selection!;

            // Sans photo : message clair, et l'IA n'est pas appelée.
            await vueModele.ReconnaitreCommand.ExecuteAsync(null);
            Assert.Contains("photo", vueModele.Message);

            var photo = Path.Combine(dossiers.Photos, "carte.png");
            using (var http = new HttpClient())
            {
                await File.WriteAllBytesAsync(photo, await http.GetByteArrayAsync("https://assets.tcgdex.net/fr/sv/sv03.5/025/high.png"));
            }

            article.Photos.Add(photo);
            await vueModele.ReconnaitreCommand.ExecuteAsync(null);

            Assert.Contains("L'IA a lu « Pikachu 025/165 »", vueModele.Message);
            Assert.Equal("sv03.5-025", vueModele.ResultatChoisi?.Identifiant);
            Assert.Equal("Français", article.Langue);
            // Une carte nue, sans boîtier : aucune gradation ne doit être inventée.
            Assert.False(article.EstGradee);
            // L'IA propose seulement : la carte reste à confirmer par l'utilisateur.
            Assert.False(article.EstIdentifiee);

            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);
            Assert.Equal("Pikachu", article.Nom);
            Assert.Equal("025/165", article.Numero);

            await CapturerAsync(fenetre, vueModele, "ia");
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
    /// Sections par type de carte, dossiers et cartes Topps en saisie libre. Sans réseau : Topps n'a
    /// ni catalogue ni cote, et les dossiers ne dépendent que de la base locale.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Local")] // Sans catégorie, le filtre « Categorie!=Reseau » écarterait ce test dans ce projet.
    public async Task Les_cartes_se_rangent_par_section_et_par_dossier_et_topps_se_saisit_a_la_main()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-rangement-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = interactions;
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            Assert.Equal([Jeu.Pokemon, Jeu.OnePiece, Jeu.Topps, Jeu.Numismatique], vueModele.Jeux);
            Assert.Equal(Jeu.Pokemon, vueModele.JeuCourant);
            Assert.Equal(["Toutes les cartes (0)", "Sans dossier (0)"], vueModele.Dossiers.Select(d => d.Affichage));
            Assert.False(vueModele.DossierReelSelectionne);

            // Section Topps : pas de recherche, la carte se décrit à la main et l'annonce se rédige au fil de la saisie.
            vueModele.JeuCourant = Jeu.Topps;
            vueModele.NomDossier = "  ";
            await vueModele.CreerDossierCommand.ExecuteAsync(null);
            Assert.Contains("Saisissez un nom", vueModele.Message);

            vueModele.NomDossier = "Football 2024";
            await vueModele.CreerDossierCommand.ExecuteAsync(null);
            Assert.Equal("Football 2024 (0)", vueModele.DossierCourant?.Affichage);
            Assert.True(vueModele.DossierReelSelectionne);
            await vueModele.CreerDossierCommand.ExecuteAsync(null);
            Assert.Contains("existe déjà", vueModele.Message);

            vueModele.NouvelleCarteCommand.Execute(null);
            var mbappe = vueModele.Selection!;
            Assert.Equal(Jeu.Topps, mbappe.Jeu);
            Assert.False(vueModele.RechercheDisponible);
            Assert.Contains("Pas de catalogue", vueModele.AideRecherche);
            Assert.Equal("Football 2024", vueModele.DossierDeLaCarte?.Nom);
            mbappe.Nom = "Kylian Mbappé";
            mbappe.Numero = "125";
            mbappe.Extension = "Topps Chrome UEFA 2023-24";
            Assert.Equal("Carte Topps Kylian Mbappé - 125 - Topps Chrome UEFA 2023-24 - Français", mbappe.Titre);
            Assert.Null(mbappe.PrixConseille);
            mbappe.Etat = EtatCarte.Excellent;
            Assert.False(mbappe.AVerifier);
            Assert.Contains("saisissez le prix", mbappe.Explication);
            mbappe.PrixRetenu = 8m;
            Assert.False(mbappe.EstExportee);
            Assert.Equal("Football 2024 (1)", vueModele.DossierCourant?.Affichage);

            // Une carte créée depuis « Toutes les cartes » n'a pas de dossier ; on la range depuis sa fiche.
            vueModele.DossierCourant = vueModele.Dossiers[0];
            vueModele.NouvelleCarteCommand.Execute(null);
            var messi = vueModele.Selection!;
            messi.Nom = "Lionel Messi";
            Assert.Equal("Sans dossier", vueModele.DossierDeLaCarte?.Nom);
            Assert.Equal(["Toutes les cartes (2)", "Sans dossier (1)", "Football 2024 (1)"], vueModele.Dossiers.Select(d => d.Affichage));
            vueModele.DossierDeLaCarte = vueModele.DossiersDeRangement.Single(d => d.Nom == "Football 2024");
            Assert.Equal(["Toutes les cartes (2)", "Sans dossier (0)", "Football 2024 (2)"], vueModele.Dossiers.Select(d => d.Affichage));

            // Le dossier filtre la liste ; « Sans dossier » est vide.
            vueModele.DossierCourant = vueModele.Dossiers.Single(d => d.Type == TypeDossier.SansDossier);
            Assert.Empty(vueModele.Articles);
            Assert.Null(vueModele.Selection);
            vueModele.DossierCourant = vueModele.Dossiers.Single(d => d.Type == TypeDossier.Reel);
            Assert.Equal(2, vueModele.Articles.Count);

            vueModele.NomDossier = "Foot";
            await vueModele.RenommerDossierCommand.ExecuteAsync(null);
            Assert.Equal("Foot (2)", vueModele.DossierCourant?.Affichage);
            await CapturerAsync(fenetre, vueModele, "rangement", attendreImage: false);

            // Les autres sections ne voient ni ces cartes ni ce dossier.
            vueModele.JeuCourant = Jeu.Pokemon;
            Assert.Empty(vueModele.Articles);
            Assert.Equal(["Toutes les cartes (0)", "Sans dossier (0)"], vueModele.Dossiers.Select(d => d.Affichage));
            Assert.True(vueModele.RechercheDisponible);

            // L'export eBay porte sur toutes les annonces validées, quelle que soit la section affichée.
            await vueModele.ExporterEbayCommand.ExecuteAsync(null);
            Assert.Contains("Kylian Mbappé", await File.ReadAllTextAsync(interactions.CheminCsv));

            // Après redémarrage : sections, dossier et rangement sont retrouvés.
            var service = services.GetRequiredService<Coeur.Donnees.ServiceArticles>();
            await vueModele.EnregistrerToutAsync();
            var dossier = Assert.Single(await service.ListerDossiersAsync(CancellationToken.None));
            Assert.Equal(("Foot", Jeu.Topps), (dossier.Nom, dossier.Jeu));
            var enBase = await service.ListerAsync(CancellationToken.None);
            Assert.Equal(2, enBase.Count);
            Assert.All(enBase, a => Assert.Equal(dossier.Id, a.DossierId));

            // Supprimer le dossier ne supprime aucune carte.
            vueModele.JeuCourant = Jeu.Topps;
            vueModele.DossierCourant = vueModele.Dossiers.Single(d => d.Type == TypeDossier.Reel);
            await vueModele.SupprimerDossierCommand.ExecuteAsync(null);
            Assert.Contains("2 carte(s) sont conservées", vueModele.Message);
            Assert.Equal(["Toutes les cartes (2)", "Sans dossier (2)"], vueModele.Dossiers.Select(d => d.Affichage));
            Assert.Empty(await service.ListerDossiersAsync(CancellationToken.None));
            enBase = await service.ListerAsync(CancellationToken.None);
            Assert.Equal(2, enBase.Count);
            Assert.All(enBase, a => Assert.Null(a.DossierId));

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
    /// Cas réel signalé : Sabo P-105 existe en six versions parues dans des séries différentes, dont
    /// une version SP à plus de 50 $ ; Cardmarket en liste neuf sans les nommer.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Reseau")]
    public async Task Une_version_sp_parue_dans_une_autre_serie_prend_sa_serie_son_image_et_son_prix()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-sp-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1700 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.OnePiece;
            vueModele.NouvelleCarteCommand.Execute(null);
            var article = vueModele.Selection!;
            vueModele.TexteRecherche = "P-105";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);

            // Les versions vont de la plus chère à la moins chère, et la plus chère est présélectionnée :
            // ici la SP, avec sa série, son image et le prix Cardmarket le plus haut.
            Assert.True(article.Versions.Count >= 5, "Versions : " + string.Join(" ; ", article.Versions.Select(v => v.Libelle)));
            Assert.DoesNotContain(article.Versions, v => v.Libelle.Contains("P-105"));
            var sp = article.Versions.Single(v => v.Libelle == "SP");
            Assert.Same(article.Versions[0], sp);
            Assert.Same(sp, article.VersionChoisie);
            Assert.Equal("Normale", article.Versions[^1].Libelle);
            Assert.Equal("SP", article.Version);
            Assert.Equal(sp.Extension, article.Extension);
            Assert.False(string.IsNullOrWhiteSpace(sp.Extension));
            Assert.Contains("685031", article.Article.UrlImage);
            Assert.Contains("- SP -", article.Titre);
            var cardmarket = article.Cotes.Where(c => c.Cote.Source == SourceCote.Cardmarket).ToList();
            Assert.True(cardmarket.Count > article.Versions.Count);
            Assert.Equal(cardmarket.Max(c => c.Cote.PrixMarche), Assert.Single(cardmarket, c => c.Retenue).Cote.PrixMarche);
            Assert.Equal("SP", Assert.Single(article.Cotes, c => c.Retenue && c.Cote.Source == SourceCote.Tcgplayer).Cote.LibelleVersion);
            Assert.True(article.PrixConseille > 20m, "Prix par défaut : " + article.PrixConseille);

            // Une autre version : Cardmarket ne dit pas laquelle de ses lignes lui correspond, aucune
            // n'est donc gardée d'office, et le prix ne repose que sur la cote de cette version.
            var normale = article.Versions.Single(v => v.Libelle == "Normale");
            article.VersionChoisie = normale;
            Assert.DoesNotContain(cardmarket, c => c.Retenue);
            var retenue = Assert.Single(article.Cotes, c => c.Retenue);
            Assert.Equal(("Normale", SourceCote.Tcgplayer), (retenue.Cote.LibelleVersion, retenue.Cote.Source));
            Assert.Equal(normale.Extension, article.Extension);
            Assert.DoesNotContain("- SP -", article.Titre);
            Assert.True(article.PrixConseille < 5m, "Prix de la version normale : " + article.PrixConseille);

            // Revenir à la plus chère rétablit le prix Cardmarket le plus haut.
            article.VersionChoisie = sp;
            Assert.Equal(cardmarket.Max(c => c.Cote.PrixMarche), Assert.Single(cardmarket, c => c.Retenue).Cote.PrixMarche);

            for (var essai = 0; essai < 40 && article.Versions.Any(v => v.Image is null); essai++)
            {
                await Task.Delay(250);
            }

            await CapturerAsync(fenetre, vueModele, "sp");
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
    /// Chaîne complète avec l'IA, d'un seul tenant : lire la photo, retenir la carte, puis laisser
    /// l'IA désigner la version parmi les images de référence. Appels réels à Claude Code. Par défaut
    /// la « photo » est l'image de catalogue de la version SP ; pour une vraie photo, donner son
    /// chemin dans la variable <c>ANNONCES_PHOTO_SP</c>.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "IA")]
    public async Task L_ia_lit_la_carte_puis_designe_la_version_sp()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-ia-sp-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.OnePiece;
            vueModele.NouvelleCarteCommand.Execute(null);
            var article = vueModele.Selection!;

            var photo = Path.Combine(dossiers.Photos, "carte.jpg");
            if (Environment.GetEnvironmentVariable("ANNONCES_PHOTO_SP") is { Length: > 0 } reelle && File.Exists(reelle))
            {
                photo = Path.Combine(dossiers.Photos, "carte" + Path.GetExtension(reelle));
                File.Copy(reelle, photo);
            }
            else
            {
                using var http = new HttpClient();
                await File.WriteAllBytesAsync(photo, await http.GetByteArrayAsync("https://tcgplayer-cdn.tcgplayer.com/product/685031_in_1000x1000.jpg"));
            }

            article.Photos.Add(photo);
            await vueModele.ReconnaitreCommand.ExecuteAsync(null);
            Assert.Equal("P-105", vueModele.ResultatChoisi?.Identifiant);

            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);

            Assert.Contains("Version reconnue par l'IA : « SP »", vueModele.Message);
            Assert.Equal("SP", article.Version);
            Assert.Contains("685031", article.Article.UrlImage);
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
    /// Relevé des prix eBay dans la fenêtre, sur un serveur simulé (aucune clé réelle disponible) :
    /// la cote apparaît pour une carte Topps, entre dans le prix conseillé et survit au redémarrage.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Le_releve_ebay_donne_une_cote_a_une_carte_topps()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-cotes-ebay-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var serveur = new EbaySimule();
        var services = App.ConstruireServices(dossiers, serveur);
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1000 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Topps;
            vueModele.NouvelleCarteCommand.Execute(null);
            var carte = vueModele.Selection!;
            carte.Nom = "Kylian Mbappé";
            carte.Numero = "125";
            carte.Extension = "Topps Chrome UEFA 2023-24";
            Assert.False(vueModele.CotesVisibles);

            // Sans clés : message clair, eBay n'est pas appelé.
            await vueModele.ReleverEbayCommand.ExecuteAsync(null);
            Assert.Contains("Renseignez d'abord", vueModele.Message);
            Assert.Empty(serveur.Recherches);

            vueModele.OuvrirReglagesCommand.Execute(null);
            var ebay = vueModele.PanneauReglages!.Ebay;
            ebay.IdentifiantApplication = "appli-de-test";
            ebay.Secret = "secret-de-test";
            ebay.NomRedirection = "ru-de-test";
            await ebay.TesterClesCommand.ExecuteAsync(null);
            Assert.Contains("Clés acceptées", ebay.Message);
            Assert.Equal(0.2m, vueModele.PanneauReglages.PoidsEbay);
            vueModele.PanneauReglages.AnnulerCommand.Execute(null);

            await vueModele.ReleverEbayCommand.ExecuteAsync(null);

            Assert.Equal("Kylian Mbappé 125 Topps Chrome UEFA 2023-24", Uri.UnescapeDataString(serveur.Recherches.Single()));
            var cote = Assert.Single(carte.Cotes);
            Assert.Equal(("eBay", "3 annonces en cours (prix demandés)", "8,00 €", "9,00 €"), (cote.Source, cote.Libelle, cote.PrixBas, cote.PrixMarche));
            Assert.True(cote.Retenue);
            Assert.True(vueModele.CotesVisibles);
            // Seule source disponible : le prix conseillé est la référence eBay.
            Assert.Equal(9m, carte.PrixConseille);
            Assert.False(carte.AVerifier);
            Assert.Contains("3 annonce(s) retenue(s) sur 5", vueModele.Message);
            Assert.Contains("bac à sable", vueModele.Message);
            await CapturerAsync(fenetre, vueModele, "cotes-ebay", attendreImage: false);

            // Décocher la cote retire le prix conseillé, comme pour les autres sources.
            cote.Retenue = false;
            Assert.Null(carte.PrixConseille);
            cote.Retenue = true;

            var relu = Assert.Single(await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None));
            Assert.Equal(SourceCote.Ebay, Assert.Single(relu.Cotes).Source);

            fenetre.Close();
        }
        finally
        {
            await services.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(racine, recursive: true);
        }
    }

    /// <summary>Tient lieu d'eBay : délivre un jeton d'application et répond à la recherche d'annonces. Tout autre appel échoue.</summary>
    private sealed class EbaySimule : HttpMessageHandler
    {
        public List<string> Recherches { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage requete, CancellationToken annulation)
        {
            var chemin = requete.RequestUri!.AbsolutePath;
            if (requete.RequestUri.Host == "api.sandbox.ebay.com" && chemin == "/identity/v1/oauth2/token")
            {
                return Repondre("""{"access_token":"jeton-appli","expires_in":7200}""");
            }

            if (requete.RequestUri.Host == "api.sandbox.ebay.com" && chemin == "/buy/browse/v1/item_summary/search")
            {
                Recherches.Add(requete.RequestUri.Query.Split('&')[0]["?q=".Length..]);
                return Repondre("""
                    {"total":5,"itemSummaries":[
                      {"title":"Kylian Mbappé Topps Chrome UEFA 2023-24 #125","price":{"value":"8.00","currency":"EUR"}},
                      {"title":"MBAPPE 125 Topps Chrome UCC 23/24 PSG","price":{"value":"10.00","currency":"EUR"}},
                      {"title":"Topps Chrome 2023-24 Mbappé 125 refractor","price":{"value":"14.50","currency":"EUR"}},
                      {"title":"Mbappé 125 Topps Chrome PSA 10","price":{"value":"120.00","currency":"EUR"}},
                      {"title":"Lot Topps Chrome dont Mbappé 125","price":{"value":"30.00","currency":"EUR"}}]}
                    """);
            }

            throw new HttpRequestException("Appel réseau non simulé : " + requete.RequestUri.Host);
        }

        private static Task<HttpResponseMessage> Repondre(string json) => Task.FromResult(
            new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") });
    }

    /// <summary>
    /// Enregistrement automatique et suppression depuis la liste, sans réseau (cartes Topps saisies à
    /// la main) : aucune action d'enregistrement n'est appelée par le test.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Les_modifications_s_enregistrent_seules_et_chaque_carte_a_son_bouton_de_suppression()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-auto-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            var service = services.GetRequiredService<Coeur.Donnees.ServiceArticles>();
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 900 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Topps;

            // Une carte tout juste créée et encore vide n'est pas écrite.
            vueModele.NouvelleCarteCommand.Execute(null);
            var premiere = vueModele.Selection!;
            await Task.Delay(1500);
            Assert.Empty(await service.ListerAsync(CancellationToken.None));

            // Saisie caractère par caractère : une seule carte en base, avec la dernière valeur.
            foreach (var saisie in new[] { "K", "Ky", "Kyl", "Kylian", "Kylian Mbappé" })
            {
                premiere.Nom = saisie;
                await Task.Delay(60);
            }

            Assert.Equal("Enregistrement…", vueModele.EtatEnregistrement);
            await Task.Delay(1800);
            Assert.Equal("Enregistré", vueModele.EtatEnregistrement);
            var enBase = Assert.Single(await service.ListerAsync(CancellationToken.None));
            Assert.Equal("Kylian Mbappé", enBase.Nom);
            Assert.False(premiere.EstModifie);

            // Prix, état et titre retouché suivent le même chemin.
            premiere.PrixRetenu = 12m;
            premiere.Etat = EtatCarte.Bon;
            premiere.Titre = "Titre retouché à la main";
            await Task.Delay(1800);
            enBase = Assert.Single(await service.ListerAsync(CancellationToken.None));
            Assert.Equal((12m, EtatCarte.Bon, "Titre retouché à la main"), (enBase.PrixRetenu!.Value, enBase.Etat, enBase.Titre));

            // Changer de carte enregistre aussitôt la précédente, sans attendre le délai.
            premiere.Numero = "125";
            vueModele.NouvelleCarteCommand.Execute(null);
            var seconde = vueModele.Selection!;
            seconde.Nom = "Lionel Messi";
            await Task.Delay(250);
            Assert.Equal("125", (await service.ListerAsync(CancellationToken.None)).Single(a => a.Nom == "Kylian Mbappé").Numero);

            // Fermeture immédiate après une saisie : rien n'est perdu.
            seconde.Extension = "Topps Chrome";
            await vueModele.EnregistrerToutAsync();
            Assert.Equal("Topps Chrome", (await service.ListerAsync(CancellationToken.None)).Single(a => a.Nom == "Lionel Messi").Extension);
            await CapturerAsync(fenetre, vueModele, "enregistrement-auto", attendreImage: false);

            // La liste affiche bien une ligne par carte, chacune avec son propre nom.
            Assert.Equal(["Lionel Messi", "Kylian Mbappé 125"], ListeAfficheeTests.LignesAffichees(fenetre, vueModele));

            // Bouton de la ligne : supprime la carte visée, qui n'est pas la carte sélectionnée.
            Assert.Same(seconde, vueModele.Selection);
            premiere.Extension = "modification encore en attente d'enregistrement";
            await vueModele.SupprimerCarteCommand.ExecuteAsync(premiere);
            Assert.Same(seconde, vueModele.Selection);
            Assert.Equal([seconde], vueModele.Articles);
            Assert.Contains("Kylian Mbappé", vueModele.Message);

            // L'enregistrement qui était en attente ne ressuscite pas la carte supprimée.
            await Task.Delay(1500);
            Assert.Equal("Lionel Messi", Assert.Single(await service.ListerAsync(CancellationToken.None)).Nom);

            await vueModele.SupprimerCarteCommand.ExecuteAsync(seconde);
            Assert.Empty(vueModele.Articles);
            Assert.Null(vueModele.Selection);
            Assert.Empty(await service.ListerAsync(CancellationToken.None));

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
    /// Retirer une photo d'une carte : la copie de l'application disparaît, l'original de
    /// l'utilisateur reste, et la carte est enregistrée sans autre action.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Local")]
    public async Task Une_photo_se_retire_de_la_carte_sans_toucher_a_l_original()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-photos-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            // Trois « originaux » hors du dossier de l'application, comme des photos venues du téléphone.
            var originaux = Directory.CreateDirectory(Path.Combine(racine, "telephone")).FullName;
            var choisies = new[] { "recto.png", "verso.png", "detail.png" }.Select(n => Path.Combine(originaux, n)).ToList();
            foreach (var chemin in choisies)
            {
                await File.WriteAllBytesAsync(chemin, [1, 2, 3]);
            }

            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new InteractionsFactices(Path.Combine(racine, "export.csv")) { PhotosChoisies = choisies };
            var fenetre = new MainWindow { DataContext = vueModele };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.Topps;
            vueModele.NouvelleCarteCommand.Execute(null);
            var carte = vueModele.Selection!;

            await vueModele.AjouterPhotosCommand.ExecuteAsync(null);
            Assert.Equal(3, carte.Photos.Count);
            Assert.All(carte.Photos, p => Assert.StartsWith(dossiers.Photos, p));
            var (premiere, deuxieme, troisieme) = (carte.Photos[0], carte.Photos[1], carte.Photos[2]);

            await vueModele.RetirerPhotoCommand.ExecuteAsync(deuxieme);

            Assert.Equal([premiere, troisieme], carte.Photos);
            Assert.False(File.Exists(deuxieme));
            Assert.True(File.Exists(premiere));
            Assert.All(choisies, original => Assert.True(File.Exists(original)));
            Assert.Contains("Il en reste 2", vueModele.Message);
            var enBase = Assert.Single(await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None));
            Assert.Equal([premiere, troisieme], enBase.Photos);

            // Une photo qui n'appartient pas à la carte n'est ni retirée ni supprimée du disque.
            await vueModele.RetirerPhotoCommand.ExecuteAsync(choisies[0]);
            Assert.Equal(2, carte.Photos.Count);
            Assert.True(File.Exists(choisies[0]));

            await vueModele.RetirerPhotoCommand.ExecuteAsync(premiere);
            await vueModele.RetirerPhotoCommand.ExecuteAsync(troisieme);
            Assert.Empty(carte.Photos);
            Assert.Contains("n'a plus de photo", vueModele.Message);
            Assert.Empty(Directory.GetFiles(dossiers.Photos));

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
    /// Carte Pokémon japonaise, de la recherche à la fiche : catalogue japonais, nom lisible, cote de
    /// l'édition japonaise, langue reportée dans l'annonce. Et carte One Piece japonaise : mise en garde.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Reseau")]
    public async Task Une_carte_japonaise_est_cherchee_dans_le_catalogue_japonais()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-japonais-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1100 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.NouvelleCarteCommand.Execute(null);
            var pikachu = vueModele.Selection!;

            // Fiche française d'abord, puis l'utilisateur indique que la carte est japonaise : mise en garde.
            vueModele.TexteRecherche = "Pikachu 025/165";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);
            Assert.Equal("", pikachu.AvertissementLangue);
            pikachu.Langue = "Japonais";
            Assert.Contains("fiche et cotes de l'édition française", pikachu.AvertissementLangue);

            // Même recherche, langue Japonais : catalogue japonais.
            vueModele.TexteRecherche = "Pikachu 025/165";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            Assert.Equal("ja:SV2a-025", vueModele.ResultatChoisi?.Identifiant);
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);

            Assert.Equal("Pikachu ピカチュウ", pikachu.Nom);
            Assert.StartsWith("SV2a ", pikachu.Extension);
            Assert.Equal("Japonais", pikachu.Langue);
            Assert.Equal("", pikachu.AvertissementLangue);
            Assert.NotEmpty(pikachu.Cotes);
            Assert.All(pikachu.Cotes, c => Assert.Equal(SourceCote.Cardmarket, c.Cote.Source));
            Assert.Contains("Japonais", pikachu.Titre);
            Assert.StartsWith("Carte Pokémon Pikachu ピカチュウ - 025/165", pikachu.Titre);
            Assert.Contains("ja/SV/SV2a/025", pikachu.Article.UrlImage);
            await CapturerAsync(fenetre, vueModele, "japonais");

            // One Piece : pas de source propre au japonais, la fiche le dit.
            vueModele.JeuCourant = Jeu.OnePiece;
            vueModele.NouvelleCarteCommand.Execute(null);
            var sabo = vueModele.Selection!;
            vueModele.TexteRecherche = "P-105";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);
            Assert.Equal("", sabo.AvertissementLangue);
            sabo.Langue = "Japonais";
            Assert.Contains("édition anglaise", sabo.AvertissementLangue);
            Assert.Contains("Japonais", sabo.Titre + sabo.Description);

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
    /// Section « Compte eBay » des réglages : les clés sont enregistrées, la clé secrète est chiffrée
    /// hors de <c>reglages.json</c>, et la connexion ouvre la page de consentement d'eBay.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Reseau")]
    public async Task Les_cles_ebay_sont_enregistrees_et_la_cle_secrete_reste_chiffree()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-ebay-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            var interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = interactions;
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1500 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.OuvrirReglagesCommand.Execute(null);
            var ebay = vueModele.PanneauReglages!.Ebay;

            Assert.True(ebay.BacASable);
            Assert.Equal("Clés de l'application non renseignées (bac à sable).", ebay.Etat);

            // Sans clés : message clair, le navigateur n'est pas ouvert.
            await ebay.SeConnecterCommand.ExecuteAsync(null);
            Assert.Contains("Renseignez d'abord", ebay.Message);
            Assert.Null(interactions.LienOuvert);

            ebay.IdentifiantApplication = " cle-inexistante ";
            ebay.Secret = "secret-tres-reconnaissable";
            ebay.NomRedirection = "ru-inexistant";

            // Vrai appel au bac à sable d'eBay : de fausses clés sont refusées avec un message lisible.
            await ebay.TesterClesCommand.ExecuteAsync(null);
            Assert.Contains("ne reconnaît pas ces clés", ebay.Message);
            Assert.Equal("", ebay.Secret);
            Assert.Contains("déjà enregistrée", ebay.AideSecret);
            Assert.Equal("Aucun compte eBay connecté (bac à sable).", ebay.Etat);

            var reglagesEcrits = await File.ReadAllTextAsync(dossiers.Reglages);
            Assert.Contains("cle-inexistante", reglagesEcrits);
            Assert.DoesNotContain("secret-tres-reconnaissable", reglagesEcrits);
            var coffre = await File.ReadAllBytesAsync(dossiers.Secrets);
            Assert.DoesNotContain("secret-tres-reconnaissable", System.Text.Encoding.UTF8.GetString(coffre));
            Assert.DoesNotContain("secret-tres-reconnaissable", System.Text.Encoding.Unicode.GetString(coffre));
            // Relu par une nouvelle instance du coffre, donc réellement écrit et déchiffrable.
            if (OperatingSystem.IsWindows())
            {
                Assert.Equal("secret-tres-reconnaissable", new CoffreWindows(dossiers.Secrets).Lire("ebay.bac-a-sable.secret"));
            }

            await ebay.SeConnecterCommand.ExecuteAsync(null);
            var lien = interactions.LienOuvert!.ToString();
            Assert.StartsWith("https://auth.sandbox.ebay.com/oauth2/authorize?client_id=cle-inexistante&redirect_uri=ru-inexistant&response_type=code", lien);
            Assert.DoesNotContain("secret", lien);

            // Une adresse de retour qui ne vient pas de cette demande est refusée sans appeler eBay.
            ebay.AdresseRetour = "https://exemple.test/retour?code=abc&state=AUTRE";
            await ebay.TerminerConnexionCommand.ExecuteAsync(null);
            Assert.Contains("ne correspond pas", ebay.Message);

            await CapturerAsync(fenetre, vueModele, "ebay", attendreImage: false);

            // La production a ses propres clés : rien n'est repris du bac à sable.
            ebay.BacASable = false;
            Assert.Equal("", ebay.IdentifiantApplication);
            Assert.Equal("Clés de l'application non renseignées (production).", ebay.Etat);
            ebay.BacASable = true;
            Assert.Equal("cle-inexistante", ebay.IdentifiantApplication);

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
    /// Assistant Vinted : un champ par bouton de copie, un dossier ne contenant que les photos de la
    /// carte, et aucune action sur le site lui-même.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Reseau")]
    public async Task L_assistant_vinted_prepare_les_champs_et_les_photos_de_la_carte()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-vinted-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            var interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = interactions;
            var fenetre = new MainWindow { DataContext = vueModele };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.NouvelleCarteCommand.Execute(null);
            var article = vueModele.Selection!;

            // Carte non identifiée : pas de panneau, un message explique pourquoi.
            await vueModele.PreparerVintedCommand.ExecuteAsync(null);
            Assert.Null(interactions.Assistant);
            Assert.Contains("un titre et un prix", vueModele.Message);

            vueModele.TexteRecherche = "Dracaufeu-ex 006";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            vueModele.ResultatChoisi = vueModele.Resultats.Single(r => r.Identifiant == "sv03.5-006");
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);
            article.PrixRetenu = 12.5m;

            // Deux photos de cette carte, et une photo d'une autre carte qui ne doit pas suivre.
            foreach (var nom in new[] { "aaa.png", "bbb.jpg", "autre-carte.png" })
            {
                await File.WriteAllBytesAsync(Path.Combine(dossiers.Photos, nom), [1, 2, 3]);
            }

            article.Photos.Add(Path.Combine(dossiers.Photos, "aaa.png"));
            article.Photos.Add(Path.Combine(dossiers.Photos, "bbb.jpg"));
            Directory.CreateDirectory(Path.Combine(dossiers.Vinted, "carte-999"));

            await vueModele.PreparerVintedCommand.ExecuteAsync(null);
            var assistant = interactions.Assistant!;

            Assert.Equal(article.Titre, assistant.Titre);
            Assert.Equal("12,50", assistant.Prix);
            Assert.Equal("Très bon état", assistant.Etat);
            Assert.Equal("2 photos prêtes à glisser dans le formulaire.", assistant.ResumePhotos);

            await assistant.CopierCommand.ExecuteAsync("titre");
            Assert.Equal(article.Titre, interactions.TexteCopie);
            await assistant.CopierCommand.ExecuteAsync("description");
            Assert.Equal(article.Description, interactions.TexteCopie);
            await assistant.CopierCommand.ExecuteAsync("prix");
            Assert.Equal("12,50", interactions.TexteCopie);

            await assistant.OuvrirVintedCommand.ExecuteAsync(null);
            Assert.Equal("https://www.vinted.fr/items/new", interactions.LienOuvert?.ToString());

            assistant.OuvrirPhotosCommand.Execute(null);
            var dossier = Path.Combine(dossiers.Vinted, $"carte-{article.Article.Id}");
            Assert.Equal(dossier, interactions.DossierOuvert);
            Assert.Equal(["photo-01.png", "photo-02.jpg"], Directory.GetFiles(dossier).Select(Path.GetFileName).Order());
            // Le dossier de la carte préparée précédemment a été retiré.
            Assert.Equal([dossier], Directory.GetDirectories(dossiers.Vinted));

            if (Environment.GetEnvironmentVariable("ANNONCES_CAPTURE") is { Length: > 0 } captures)
            {
                var panneau = new AssistantVintedWindow { DataContext = assistant };
                panneau.Show();
                Dispatcher.UIThread.RunJobs();
                Directory.CreateDirectory(captures);
                panneau.CaptureRenderedFrame()?.Save(Path.Combine(captures, "parcours-vinted.png"));
                panneau.Close();
            }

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
    /// Une carte One Piece à plusieurs illustrations : choisir sa version change l'image de
    /// référence, les cotes retenues, le prix et l'annonce. Cas réel de la carte OP18-031.
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Reseau")]
    public async Task Choisir_la_version_d_une_carte_change_image_cotes_prix_et_annonce()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-versions-{Guid.NewGuid():N}");
        var services = App.ConstruireServices(new DossiersApplication(racine));
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1500 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);
            vueModele.JeuCourant = Jeu.OnePiece;
            vueModele.NouvelleCarteCommand.Execute(null);
            var article = vueModele.Selection!;
            vueModele.TexteRecherche = "OP18-031";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);

            // Par défaut : la version la plus chère, avec sa propre image. La normale reste un clic plus loin.
            Assert.True(article.APlusieursVersions);
            Assert.Equal(["Manga", "Alternate Art", "Normale"], article.Versions.Select(v => v.Libelle));
            Assert.Equal("Manga", article.VersionChoisie?.Libelle);
            Assert.True(article.PrixConseille > 500m, "Prix par défaut : " + article.PrixConseille);
            Assert.Contains("712893", article.Article.UrlImage);
            article.VersionChoisie = article.Versions.Single(v => v.Libelle == "Normale");
            Assert.Contains("712892", article.Article.UrlImage);
            Assert.DoesNotContain("Normale", article.Titre);
            var prixNormale = article.PrixConseille!.Value;

            article.VersionChoisie = article.Versions.Single(v => v.Libelle == "Manga");

            Assert.Equal("Manga", article.Version);
            Assert.Contains("712893", article.Article.UrlImage);
            Assert.Contains("- Manga -", article.Titre);
            Assert.Contains("Version : Manga", article.Description);
            Assert.All(article.Cotes.Where(c => c.Retenue), c => Assert.Equal("Manga", c.Cote.LibelleVersion));
            Assert.Equal(2, article.Cotes.Count(c => c.Retenue));
            Assert.True(article.PrixConseille > prixNormale * 50, $"Prix manga {article.PrixConseille} contre normale {prixNormale}");

            // Enregistrée puis relue : la version et son image sont conservées.
            await vueModele.EnregistrerToutAsync();
            var relu = Assert.Single(await services.GetRequiredService<Coeur.Donnees.ServiceArticles>().ListerAsync(CancellationToken.None));
            Assert.Equal("Manga", relu.Version);
            Assert.Contains("712893", relu.UrlImage);
            Assert.Equal(6, relu.Cotes.Count(c => c.CleVersion is not null));

            for (var essai = 0; essai < 40 && article.Versions.Any(v => v.Image is null); essai++)
            {
                await Task.Delay(250);
            }

            await CapturerAsync(fenetre, vueModele, "versions");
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
    /// Écran de réglages : contrôle de saisie, enregistrement sur disque, recalcul des prix et choix
    /// du compte. Interroge <c>claude auth status</c> (local, sans consommation d'abonnement).
    /// </summary>
    [AvaloniaFact]
    [Trait("Categorie", "Reseau")]
    public async Task Les_reglages_modifies_a_l_ecran_sont_appliques_et_enregistres()
    {
        var racine = Path.Combine(Path.GetTempPath(), $"annonces-reglages-{Guid.NewGuid():N}");
        var dossiers = new DossiersApplication(racine);
        var services = App.ConstruireServices(dossiers);
        try
        {
            var vueModele = services.GetRequiredService<MainViewModel>();
            vueModele.Interactions = new InteractionsFactices(Path.Combine(racine, "export.csv"));
            var fenetre = new MainWindow { DataContext = vueModele, Width = 1280, Height = 1150 };
            fenetre.Show();
            await vueModele.ChargerCommand.ExecuteAsync(null);

            // Une carte avec ses cotes, pour constater le recalcul du prix.
            vueModele.NouvelleCarteCommand.Execute(null);
            var article = vueModele.Selection!;
            vueModele.TexteRecherche = "Dracaufeu-ex 006";
            await vueModele.RechercherCommand.ExecuteAsync(null);
            vueModele.ResultatChoisi = vueModele.Resultats.Single(r => r.Identifiant == "sv03.5-006");
            await vueModele.UtiliserCarteCommand.ExecuteAsync(null);
            var prixAvant = article.PrixConseille!.Value;

            vueModele.OuvrirReglagesCommand.Execute(null);
            var reglages = vueModele.PanneauReglages!;
            Assert.False(reglages.CompteDedie);
            Assert.Equal(0.7m, reglages.PoidsCardmarket);
            Assert.Equal("sonnet", reglages.Modele!.Valeur);

            // Compte réservé à l'outil : dossier vide, donc aucun compte connecté.
            reglages.CompteDedie = true;
            await reglages.VerifierCompteCommand.ExecuteAsync(null);
            Assert.Equal("Aucun compte connecté.", reglages.EtatCompte);
            Assert.False(reglages.CompteConnecte);

            // Une saisie invalide est refusée et rien n'est écrit.
            reglages.PoidsCardmarket = 0m;
            reglages.PoidsTcgplayer = 0m;
            reglages.PoidsEbay = 0m;
            reglages.EnregistrerCommand.Execute(null);
            Assert.Contains("poids", reglages.Message);
            Assert.NotNull(vueModele.PanneauReglages);

            reglages.PoidsCardmarket = 1m;
            reglages.CoefficientQuasiNeuf = 0.5m;
            reglages.Modele = reglages.Modeles.Single(m => m.Valeur == "haiku");
            reglages.ConfianceMinimalePourcent = 90m;
            await CapturerAsync(fenetre, vueModele, "reglages", attendreImage: false);
            reglages.EnregistrerCommand.Execute(null);

            Assert.Null(vueModele.PanneauReglages);
            Assert.Contains("Réglages enregistrés", vueModele.Message);
            // Cardmarket seul, à 50 % de la cote : le prix conseillé a changé sans autre action.
            var cardmarket = article.Cotes.Single(c => c.Retenue && c.Cote.Source == SourceCote.Cardmarket).Cote.PrixMarche!.Value;
            Assert.Equal(Math.Max(Math.Round(cardmarket * 0.5m, 2, MidpointRounding.AwayFromZero), 1m), article.PrixConseille);
            Assert.NotEqual(prixAvant, article.PrixConseille);

            var relus = Coeur.Prix.MagasinReglages.Charger(dossiers.Reglages);
            Assert.Equal(dossiers.CompteClaude, relus.Ia.DossierConnexion);
            Assert.Equal("haiku", relus.Ia.Modele);
            Assert.Equal(0.9, relus.Ia.ConfianceMinimale, 3);
            Assert.Equal(0m, relus.PoidsSources[SourceCote.Tcgplayer]);
            Assert.Equal(0.5m, relus.CoefficientsEtat[EtatCarte.QuasiNeuf]);

            // Rouvert, l'écran reprend les valeurs enregistrées ; « Annuler » n'applique rien.
            vueModele.OuvrirReglagesCommand.Execute(null);
            Assert.True(vueModele.PanneauReglages!.CompteDedie);
            vueModele.PanneauReglages.PoidsCardmarket = 0.2m;
            vueModele.PanneauReglages.AnnulerCommand.Execute(null);
            Assert.Null(vueModele.PanneauReglages);
            Assert.Equal(1m, Coeur.Prix.MagasinReglages.Charger(dossiers.Reglages).PoidsSources[SourceCote.Cardmarket]);

            fenetre.Close();
        }
        finally
        {
            await services.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(racine, recursive: true);
        }
    }

    private static Task CapturerAsync(MainWindow fenetre, MainViewModel vueModele, Jeu jeu) =>
        CapturerAsync(fenetre, vueModele, jeu.ToString());

    internal static async Task CapturerAsync(MainWindow fenetre, MainViewModel vueModele, string nom, bool attendreImage = true)
    {
        if (Environment.GetEnvironmentVariable("ANNONCES_CAPTURE") is not { Length: > 0 } dossier)
        {
            return;
        }

        // L'image du catalogue arrive en arrière-plan : on lui laisse le temps d'arriver.
        for (var essai = 0; attendreImage && essai < 40 && vueModele.ImageReference is null; essai++)
        {
            await Task.Delay(250);
        }

        Dispatcher.UIThread.RunJobs();
        Directory.CreateDirectory(dossier);
        fenetre.CaptureRenderedFrame()?.Save(Path.Combine(dossier, $"parcours-{nom}.png"));
    }

    internal sealed class InteractionsFactices(string cheminCsv) : IInteractions
    {
        public string CheminCsv => cheminCsv;
        public string TexteCopie { get; private set; } = "";

        /// <summary>Fichiers que le sélecteur de photos simulé « choisit ».</summary>
        public IReadOnlyList<string> PhotosChoisies { get; init; } = [];

        public Task<IReadOnlyList<string>> ChoisirPhotosAsync() => Task.FromResult(PhotosChoisies);

        public Task<string?> ChoisirFichierCsvAsync(string nomPropose) => Task.FromResult<string?>(cheminCsv);

        /// <summary>Dossier que le sélecteur de dossier simulé « choisit ».</summary>
        public string? DossierChoisi { get; set; }

        public Task<string?> ChoisirDossierAsync(string? depart) => Task.FromResult(DossierChoisi);

        public Task CopierAsync(string texte)
        {
            TexteCopie = texte;
            return Task.CompletedTask;
        }

        public Uri? LienOuvert { get; private set; }
        public string? DossierOuvert { get; private set; }
        public AssistantVintedViewModel? Assistant { get; private set; }

        public Task<bool> OuvrirLienAsync(Uri lien)
        {
            LienOuvert = lien;
            return Task.FromResult(true);
        }

        public void OuvrirDossier(string dossier) => DossierOuvert = dossier;

        public void AfficherAssistantVinted(AssistantVintedViewModel assistant) => Assistant = assistant;
    }
}
