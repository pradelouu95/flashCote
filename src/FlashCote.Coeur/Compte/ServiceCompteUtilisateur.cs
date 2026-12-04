using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Compte;

/// <summary>Une opération sur le compte n'a pas abouti ; le message est destiné à l'utilisateur.</summary>
public sealed class CompteException(string message, Exception? cause = null) : Exception(message, cause);

/// <summary>Compte connecté et validité de son accès, tels que le serveur les donne.</summary>
/// <param name="Essai">Vrai tant que le compte n'a que sa période d'essai.</param>
/// <param name="HorsLigne">Vrai si le serveur n'a pas répondu et que cet état est le dernier connu.</param>
public sealed record EtatCompte(string Adresse, DateTime AccesJusquAuUtc, bool AccesActif, bool Essai, bool HorsLigne = false);

/// <summary>
/// Compte de l'utilisateur auprès du serveur de l'application : inscription, connexion, validité de
/// l'accès. Le mot de passe n'est jamais conservé ; les jetons vont dans le coffre de l'appareil,
/// jamais dans les réglages ni dans les logs.
/// </summary>
public sealed class ServiceCompteUtilisateur(
    HttpClient http, Reglages reglages, ICoffreSecrets coffre, ILogger<ServiceCompteUtilisateur> journal, TimeProvider? horloge = null)
{
    /// <summary>Durée pendant laquelle l'application reste utilisable sans avoir pu joindre le serveur.</summary>
    public static readonly TimeSpan ToleranceHorsLigne = TimeSpan.FromDays(7);

    private const string CleJetons = "compte.jetons";
    private const string CleDernierEtat = "compte.dernier-etat";
    private static readonly TimeSpan MargeExpiration = TimeSpan.FromMinutes(1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly TimeProvider _horloge = horloge ?? TimeProvider.System;

    /// <summary>Faux tant qu'aucune adresse de serveur n'est configurée : l'application s'ouvre alors sans compte.</summary>
    public bool EstExige => !string.IsNullOrWhiteSpace(reglages.Compte.AdresseServeur);

    private DateTime Maintenant => _horloge.GetUtcNow().UtcDateTime;

    public async Task InscrireAsync(string adresse, string motDePasse, CancellationToken annulation)
    {
        using var reponse = await EnvoyerAsync(
            () => http.PostAsJsonAsync(Lien("comptes/register"), new { email = adresse.Trim(), password = motDePasse }, annulation));
        if (reponse.IsSuccessStatusCode)
        {
            journal.LogInformation("Compte créé");
            return;
        }

        throw new CompteException(await LireRefusAsync(reponse, annulation));
    }

    /// <summary>Connecte le compte et renvoie son état. Les jetons reçus sont rangés dans le coffre.</summary>
    public async Task<EtatCompte> ConnecterAsync(string adresse, string motDePasse, CancellationToken annulation)
    {
        using var reponse = await EnvoyerAsync(
            () => http.PostAsJsonAsync(Lien("comptes/login"), new { email = adresse.Trim(), password = motDePasse }, annulation));
        if (reponse.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new CompteException("Adresse ou mot de passe incorrect. Après plusieurs échecs, le compte est bloqué quelques minutes.");
        }

        if (!reponse.IsSuccessStatusCode)
        {
            throw new CompteException(await LireRefusAsync(reponse, annulation));
        }

        RangerJetons(await LireJetonsAsync(reponse, annulation));
        journal.LogInformation("Compte connecté");
        return await ObtenirEtatAsync(annulation)
            ?? throw new CompteException("La connexion a été refusée par le serveur : réessayez.");
    }

    /// <summary>
    /// État du compte connecté ; null si personne n'est connecté ou si la connexion n'est plus
    /// valable. Serveur injoignable : le dernier état connu est renvoyé tant qu'il est assez récent.
    /// </summary>
    public async Task<EtatCompte?> ObtenirEtatAsync(CancellationToken annulation)
    {
        if (Lire<Jetons>(CleJetons) is not { } jetons)
        {
            return null;
        }

        try
        {
            if (jetons.AccesExpireUtc - MargeExpiration <= Maintenant)
            {
                using var renouvellement = await http.PostAsJsonAsync(Lien("comptes/refresh"), new { refreshToken = jetons.Rafraichissement }, annulation);
                if (renouvellement.StatusCode == HttpStatusCode.Unauthorized)
                {
                    Deconnecter();
                    return null;
                }

                renouvellement.EnsureSuccessStatusCode();
                jetons = await LireJetonsAsync(renouvellement, annulation);
                RangerJetons(jetons);
            }

            using var demande = new HttpRequestMessage(HttpMethod.Get, Lien("compte"));
            demande.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jetons.Acces);
            using var reponse = await http.SendAsync(demande, annulation);
            if (reponse.StatusCode == HttpStatusCode.Unauthorized)
            {
                Deconnecter();
                return null;
            }

            reponse.EnsureSuccessStatusCode();
            var etat = await reponse.Content.ReadFromJsonAsync<EtatCompte>(Json, annulation)
                ?? throw new JsonException("Réponse vide.");
            coffre.Ecrire(CleDernierEtat, JsonSerializer.Serialize(new DernierEtat(etat, Maintenant)));
            return etat;
        }
        catch (Exception erreur) when (erreur is HttpRequestException or JsonException || (erreur is OperationCanceledException && !annulation.IsCancellationRequested))
        {
            // Serveur en panne ou pas de réseau : on ne bloque pas un utilisateur vérifié récemment.
            if (Lire<DernierEtat>(CleDernierEtat) is { } dernier
                && Maintenant - dernier.VerifieLeUtc < ToleranceHorsLigne
                && dernier.Etat.AccesJusquAuUtc > Maintenant)
            {
                journal.LogWarning("Serveur de comptes injoignable : dernier état connu utilisé");
                return dernier.Etat with { HorsLigne = true };
            }

            throw new CompteException("Le serveur de comptes ne répond pas. Vérifiez votre connexion à Internet, puis réessayez.", erreur);
        }
    }

    public void Deconnecter()
    {
        coffre.Supprimer(CleJetons);
        coffre.Supprimer(CleDernierEtat);
    }

    private Uri Lien(string chemin) => new(new Uri(reglages.Compte.AdresseServeur.TrimEnd('/') + "/"), chemin);

    private static async Task<HttpResponseMessage> EnvoyerAsync(Func<Task<HttpResponseMessage>> envoi)
    {
        try
        {
            return await envoi();
        }
        catch (Exception erreur) when (erreur is HttpRequestException or TaskCanceledException)
        {
            throw new CompteException("Le serveur de comptes ne répond pas. Vérifiez votre connexion à Internet, puis réessayez.", erreur);
        }
    }

    private async Task<Jetons> LireJetonsAsync(HttpResponseMessage reponse, CancellationToken annulation)
    {
        using var document = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync(annulation));
        var racine = document.RootElement;
        return new Jetons(
            racine.GetProperty("accessToken").GetString()!,
            Maintenant.AddSeconds(racine.GetProperty("expiresIn").GetInt64()),
            racine.GetProperty("refreshToken").GetString()!);
    }

    private void RangerJetons(Jetons jetons) => coffre.Ecrire(CleJetons, JsonSerializer.Serialize(jetons));

    private T? Lire<T>(string cle)
        where T : class
    {
        try
        {
            return coffre.Lire(cle) is { } texte ? JsonSerializer.Deserialize<T>(texte) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Traduit un refus du serveur en message pour l'utilisateur.</summary>
    private static async Task<string> LireRefusAsync(HttpResponseMessage reponse, CancellationToken annulation)
    {
        if (reponse.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return "Trop de tentatives : patientez une minute avant de réessayer.";
        }

        try
        {
            using var document = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync(annulation));
            if (document.RootElement.TryGetProperty("errors", out var erreurs) && erreurs.ValueKind == JsonValueKind.Object)
            {
                var messages = erreurs.EnumerateObject().Select(e => TraduireRefus(e.Name)).Distinct().ToList();
                if (messages.Count > 0)
                {
                    return string.Join(" ", messages);
                }
            }
        }
        catch (JsonException)
        {
            // Réponse inattendue : message général ci-dessous.
        }

        return "Le serveur a refusé la demande. Réessayez dans un instant.";
    }

    public static string TraduireRefus(string code) => code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Un compte existe déjà avec cette adresse : connectez-vous.",
        "InvalidEmail" or "InvalidUserName" => "L'adresse électronique n'est pas valide.",
        "PasswordTooShort" => "Le mot de passe doit compter au moins 10 caractères.",
        _ => "Le serveur a refusé ces informations.",
    };

    private sealed record Jetons(string Acces, DateTime AccesExpireUtc, string Rafraichissement);

    private sealed record DernierEtat(EtatCompte Etat, DateTime VerifieLeUtc);
}
