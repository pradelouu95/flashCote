using System;
using System.Net.Http;
using System.Reflection;
using FlashCote.Bureau.Services;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Compte;
using FlashCote.Coeur.Donnees;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Prix;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Formatting.Compact;

namespace FlashCote.Bureau;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime bureau)
        {
            var services = ConstruireServices(new DossiersApplication());
            var vueModele = services.GetRequiredService<MainViewModel>();
            var fenetre = new MainWindow { DataContext = vueModele };
            vueModele.Interactions = new InteractionsFenetre(fenetre);
            fenetre.Opened += async (_, _) => await vueModele.ChargerCommand.ExecuteAsync(null);

            // À la fermeture, la saisie des dernières secondes est écrite avant de quitter.
            var enregistre = false;
            fenetre.Closing += async (_, fermeture) =>
            {
                if (enregistre)
                {
                    return;
                }

                fermeture.Cancel = true;
                await vueModele.EnregistrerToutAsync();
                enregistre = true;
                fenetre.Close();
            };
            bureau.MainWindow = fenetre;
            bureau.Exit += (_, _) => services.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Assemble les services de l'application autour d'un dossier de données.</summary>
    /// <param name="serveur">Remplace le réseau dans les tests ; null pour les vrais appels.</param>
    /// <param name="identificateur">Remplace l'IA dans les tests ; null pour Claude Code.</param>
    public static ServiceProvider ConstruireServices(
        DossiersApplication dossiers, HttpMessageHandler? serveur = null, IIdentificateurCarte? identificateur = null)
    {
        var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
#if DEBUG
        const string environnement = "Developpement";
#else
        const string environnement = "Production";
#endif

        // Logs structurés locaux (palier 1 de logs.md) : un fichier JSON par jour, 14 jours conservés.
        var journal = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", "FlashCote.Bureau")
            .Enrich.WithProperty("Environnement", environnement)
            .Enrich.WithProperty("Version", version)
            .WriteTo.File(new CompactJsonFormatter(), System.IO.Path.Combine(dossiers.Logs, "annonces-.json"),
                rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
            .CreateLogger();

        var http = serveur is null ? new HttpClient() : new HttpClient(serveur);
        http.Timeout = TimeSpan.FromSeconds(60);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("FlashCote/0.1");

        var services = new ServiceCollection();
        services.AddLogging(journalisation => journalisation.AddSerilog(journal, dispose: true));
        services.AddSingleton(dossiers);
        services.AddSingleton(MagasinReglages.Charger(dossiers.Reglages));
        services.AddSingleton(http);
        services.AddSingleton(fournisseur => new CacheFichiers(
            http, dossiers.Cache, TimeSpan.FromHours(20), fournisseur.GetRequiredService<ILogger<CacheFichiers>>()));
        services.AddSingleton<ISourceCatalogue, SourceTcgdex>();
        services.AddSingleton<ISourceCatalogue, SourceOnePiece>();
        services.AddSingleton<ISourceCatalogue>(new SourceSaisieLibre(Coeur.Modele.Jeu.Topps));
        services.AddSingleton<ISourceCatalogue>(new SourceSaisieLibre(Coeur.Modele.Jeu.Numismatique));
        services.AddSingleton<CatalogueScelle>();
        services.AddSingleton<ServiceTauxChange>();
        if (identificateur is null)
        {
            services.AddSingleton<IIdentificateurCarte, IdentificateurClaudeCode>();
        }
        else
        {
            services.AddSingleton(identificateur);
        }

        services.AddSingleton<ServiceCompteClaudeCode>();
        services.AddSingleton<ICoffreSecrets>(OperatingSystem.IsWindows()
            ? new CoffreWindows(dossiers.Secrets)
            : throw new PlatformNotSupportedException("Le coffre de secrets n'existe que pour Windows : une autre plateforme doit fournir le sien."));
        services.AddSingleton<ServiceCompteEbay>();
        services.AddSingleton<ServiceCotesEbay>();
        services.AddSingleton<ServicePublicationEbay>();
        services.AddSingleton(fournisseur => new ServiceCategoriesEbay(
            http, fournisseur.GetRequiredService<ServiceCompteEbay>(), dossiers.Cache, fournisseur.GetRequiredService<ILogger<ServiceCategoriesEbay>>()));
        services.AddSingleton<ServiceCompteUtilisateur>();
        services.AddDbContextFactory<ContexteAnnonces>(options => options.UseSqlite($"Data Source={dossiers.Base}"));
        services.AddSingleton<ServiceArticles>();
        services.AddSingleton<MainViewModel>();
        return services.BuildServiceProvider();
    }
}
