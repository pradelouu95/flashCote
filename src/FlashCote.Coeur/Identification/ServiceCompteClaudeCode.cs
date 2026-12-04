using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using FlashCote.Coeur.Catalogue;
using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Identification;

/// <summary>Compte Claude Code vu depuis un dossier de connexion donné.</summary>
public sealed record EtatCompteClaude(bool Installe, bool Connecte, string? Courriel, string? Abonnement)
{
    public string Affichage => this switch
    {
        { Installe: false } => "Claude Code est introuvable sur ce poste.",
        { Connecte: false } => "Aucun compte connecté.",
        _ => $"Connecté : {Courriel ?? "compte inconnu"}" + (Abonnement is null ? "" : $" (abonnement {Abonnement})"),
    };
}

/// <summary>
/// Consulte et lance la connexion de Claude Code. Les identifiants sont saisis dans le navigateur
/// et conservés par Claude Code lui-même : l'application ne les voit ni ne les stocke.
/// </summary>
public sealed class ServiceCompteClaudeCode(ILogger<ServiceCompteClaudeCode> journal)
{
    private static readonly TimeSpan Delai = TimeSpan.FromSeconds(20);

    /// <param name="dossierConnexion">Dossier de connexion réservé à l'outil ; vide pour le compte du poste.</param>
    public async Task<EtatCompteClaude> ObtenirEtatAsync(string dossierConnexion, CancellationToken annulation)
    {
        var demarrage = new ProcessStartInfo
        {
            FileName = "claude",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        demarrage.ArgumentList.Add("auth");
        demarrage.ArgumentList.Add("status");
        AppliquerDossier(demarrage, dossierConnexion);

        using var processus = new Process { StartInfo = demarrage };
        try
        {
            processus.Start();
        }
        catch (Win32Exception)
        {
            return new EtatCompteClaude(Installe: false, Connecte: false, null, null);
        }

        using var delai = CancellationTokenSource.CreateLinkedTokenSource(annulation);
        delai.CancelAfter(Delai);
        try
        {
            var sortie = await processus.StandardOutput.ReadToEndAsync(delai.Token);
            await processus.WaitForExitAsync(delai.Token);
            return LireEtat(sortie);
        }
        catch (OperationCanceledException)
        {
            if (!processus.HasExited)
            {
                processus.Kill(entireProcessTree: true);
            }

            journal.LogWarning("Claude Code n'a pas donné l'état du compte en {Delai} s", Delai.TotalSeconds);
            return new EtatCompteClaude(Installe: true, Connecte: false, null, null);
        }
    }

    /// <summary>
    /// Ouvre une fenêtre de terminal qui lance <c>claude auth login</c> : l'utilisateur termine la
    /// connexion dans son navigateur. Renvoie faux si le terminal n'a pas pu être ouvert.
    /// </summary>
    public bool OuvrirConnexion(string dossierConnexion)
    {
        if (!string.IsNullOrWhiteSpace(dossierConnexion))
        {
            Directory.CreateDirectory(dossierConnexion);
        }

        // /k garde la fenêtre ouverte pour que le résultat de la connexion reste lisible.
        var demarrage = new ProcessStartInfo { FileName = "cmd.exe", UseShellExecute = false, CreateNoWindow = false };
        demarrage.ArgumentList.Add("/k");
        demarrage.ArgumentList.Add("claude auth login");
        AppliquerDossier(demarrage, dossierConnexion);
        try
        {
            using var processus = Process.Start(demarrage);
            journal.LogInformation("Connexion Claude Code lancée (compte réservé à l'outil : {Dedie})", !string.IsNullOrWhiteSpace(dossierConnexion));
            return processus is not null;
        }
        catch (Win32Exception erreur)
        {
            journal.LogWarning(erreur, "Impossible d'ouvrir le terminal de connexion");
            return false;
        }
    }

    /// <summary>Lit la sortie JSON de <c>claude auth status</c>.</summary>
    public static EtatCompteClaude LireEtat(string sortie)
    {
        try
        {
            using var document = JsonDocument.Parse(sortie);
            var racine = document.RootElement;
            var connecte = racine.ValueKind == JsonValueKind.Object
                && racine.TryGetProperty("loggedIn", out var valeur)
                && valeur.ValueKind == JsonValueKind.True;
            return new EtatCompteClaude(true, connecte, connecte ? racine.Texte("email") : null, connecte ? racine.Texte("subscriptionType") : null);
        }
        catch (JsonException)
        {
            return new EtatCompteClaude(Installe: true, Connecte: false, null, null);
        }
    }

    /// <summary>Fait pointer Claude Code sur le dossier de connexion de l'outil, s'il y en a un.</summary>
    internal static void AppliquerDossier(ProcessStartInfo demarrage, string dossierConnexion)
    {
        if (!string.IsNullOrWhiteSpace(dossierConnexion))
        {
            demarrage.Environment["CLAUDE_CONFIG_DIR"] = dossierConnexion;
        }
    }
}
