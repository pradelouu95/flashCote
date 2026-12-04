using System;
using System.IO;

namespace FlashCote.Bureau.Services;

/// <summary>
/// Emplacements des données locales, sous <c>%LOCALAPPDATA%\AnnoncesCartes</c> : l'ancien nom du
/// projet est gardé pour que les cartes, les réglages et les connexions restent en place.
/// </summary>
public sealed class DossiersApplication
{
    /// <param name="racine">Dossier de données ; par défaut celui de l'utilisateur. Les tests en passent un temporaire.</param>
    public DossiersApplication(string? racine = null)
    {
        Racine = racine ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AnnoncesCartes");
        foreach (var dossier in new[] { Racine, Photos, Cache, Logs })
        {
            Directory.CreateDirectory(dossier);
        }
    }

    public string Racine { get; }
    public string Base => Path.Combine(Racine, "annonces.db");
    public string Reglages => Path.Combine(Racine, "reglages.json");
    public string Photos => Path.Combine(Racine, "photos");
    public string Cache => Path.Combine(Racine, "cache");
    public string Logs => Path.Combine(Racine, "logs");

    /// <summary>Fichier chiffré par Windows : clé secrète eBay et jetons de connexion.</summary>
    public string Secrets => Path.Combine(Racine, "secrets.dat");

    /// <summary>Photos de la carte en cours de publication sur Vinted, prêtes à glisser dans le formulaire.</summary>
    public string Vinted => Path.Combine(Racine, "vinted");

    /// <summary>Dossier de connexion Claude Code réservé à l'outil, quand l'utilisateur choisit un compte distinct.</summary>
    public string CompteClaude => Path.Combine(Racine, "claude");
}
