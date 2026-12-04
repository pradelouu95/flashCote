using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Ebay;

/// <summary>Stockage protégé des secrets sur l'appareil ; l'implémentation dépend de la plateforme.</summary>
public interface ICoffreSecrets
{
    string? Lire(string cle);

    void Ecrire(string cle, string valeur);

    void Supprimer(string cle);
}

/// <summary>La connexion à eBay n'a pas pu aboutir ; le message est destiné à l'utilisateur.</summary>
public sealed class EbayException(string message, Exception? cause = null) : Exception(message, cause);

public sealed record EtatCompteEbay(bool BacASable, bool ClesRenseignees, bool Connecte, string? NomUtilisateur, DateTime? ValideJusquAuUtc)
{
    public string Affichage
    {
        get
        {
            var environnement = BacASable ? "bac à sable" : "production";
            if (!ClesRenseignees)
            {
                return $"Clés de l'application non renseignées ({environnement}).";
            }

            if (!Connecte)
            {
                return $"Aucun compte eBay connecté ({environnement}).";
            }

            var echeance = ValideJusquAuUtc is { } date ? $", autorisation valable jusqu'au {date.ToLocalTime():dd/MM/yyyy}" : "";
            return $"Connecté : {NomUtilisateur ?? "compte eBay"} ({environnement}{echeance}).";
        }
    }
}

/// <summary>Jetons obtenus d'eBay. Ne jamais les journaliser.</summary>
public sealed record JetonsEbay(string Acces, DateTime AccesExpireUtc, string? Rafraichissement, DateTime? RafraichissementExpireUtc, string? NomUtilisateur);

/// <summary>
/// Connexion au compte vendeur eBay par autorisation OAuth : l'utilisateur consent dans son
/// navigateur, l'application échange le code reçu contre des jetons. Le mot de passe eBay ne passe
/// jamais par l'application. La clé secrète et les jetons vont dans le coffre, jamais dans les
/// réglages ni dans les logs.
/// </summary>
public sealed class ServiceCompteEbay(HttpClient http, Reglages reglages, ICoffreSecrets coffre, ILogger<ServiceCompteEbay> journal)
{
    /// <summary>Droits demandés : annonces, lecture des règles de vente, nom du compte.</summary>
    public static readonly string[] Portees =
    [
        "https://api.ebay.com/oauth/api_scope",
        "https://api.ebay.com/oauth/api_scope/sell.inventory",
        "https://api.ebay.com/oauth/api_scope/sell.account.readonly",
        "https://api.ebay.com/oauth/api_scope/commerce.identity.readonly",
    ];

    private static readonly TimeSpan MargeExpiration = TimeSpan.FromMinutes(2);

    private bool BacASable => reglages.Ebay.BacASable;
    private ClesEbay Cles => reglages.Ebay.ClesActives;
    private string Environnement => BacASable ? "bac-a-sable" : "production";
    private string CleSecret => $"ebay.{Environnement}.secret";
    private string CleJetons => $"ebay.{Environnement}.jetons";
    private string HoteAutorisation => BacASable ? "auth.sandbox.ebay.com" : "auth.ebay.com";
    private JetonsEbay? _jetonApplication;
    private string? _environnementJetonApplication;

    /// <summary>Hôte de l'API pour l'environnement actif.</summary>
    public string HoteApi => BacASable ? "api.sandbox.ebay.com" : "api.ebay.com";

    public bool EstBacASable => BacASable;
    private string HoteIdentite => BacASable ? "apiz.sandbox.ebay.com" : "apiz.ebay.com";

    public bool SecretEnregistre => !string.IsNullOrEmpty(coffre.Lire(CleSecret));

    /// <summary>Enregistre la clé secrète de l'environnement actif dans le coffre.</summary>
    public void EnregistrerSecret(string secret)
    {
        coffre.Ecrire(CleSecret, secret.Trim());
        _jetonApplication = null;
    }

    public EtatCompteEbay ObtenirEtat()
    {
        var clesRenseignees = Cles.SontRenseignees && SecretEnregistre;
        var jetons = LireJetons();
        var connecte = jetons?.Rafraichissement is not null
            && (jetons.RafraichissementExpireUtc is null || jetons.RafraichissementExpireUtc > DateTime.UtcNow);
        return new EtatCompteEbay(BacASable, clesRenseignees, clesRenseignees && connecte, jetons?.NomUtilisateur, jetons?.RafraichissementExpireUtc);
    }

    /// <summary>Adresse de la page de consentement à ouvrir dans le navigateur.</summary>
    /// <param name="etat">Valeur aléatoire renvoyée par eBay, pour vérifier que la réponse correspond à cette demande.</param>
    public Uri LienAutorisation(string etat)
    {
        ExigerCles();
        var parametres = new[]
        {
            "client_id=" + Uri.EscapeDataString(Cles.IdentifiantApplication.Trim()),
            "redirect_uri=" + Uri.EscapeDataString(Cles.NomRedirection.Trim()),
            "response_type=code",
            "scope=" + Uri.EscapeDataString(string.Join(' ', Portees)),
            "state=" + Uri.EscapeDataString(etat),
        };
        return new Uri($"https://{HoteAutorisation}/oauth2/authorize?{string.Join('&', parametres)}");
    }

    /// <summary>Vérifie les clés de l'application auprès d'eBay, sans compte vendeur.</summary>
    public async Task TesterClesAsync(CancellationToken annulation)
    {
        ExigerCles();
        await DemanderJetonAsync(
            new Dictionary<string, string> { ["grant_type"] = "client_credentials", ["scope"] = Portees[0] }, annulation);
        journal.LogInformation("Clés eBay acceptées ({Environnement})", Environnement);
    }

    /// <summary>
    /// Jeton de l'application seule, pour les données publiques comme la recherche d'annonces :
    /// aucun compte vendeur n'est nécessaire. Gardé en mémoire jusqu'à son expiration.
    /// </summary>
    public async Task<string> ObtenirJetonApplicationAsync(CancellationToken annulation)
    {
        ExigerCles();
        if (_jetonApplication is { } connu
            && _environnementJetonApplication == Environnement
            && connu.AccesExpireUtc - MargeExpiration > DateTime.UtcNow)
        {
            return connu.Acces;
        }

        _jetonApplication = await DemanderJetonAsync(
            new Dictionary<string, string> { ["grant_type"] = "client_credentials", ["scope"] = Portees[0] }, annulation);
        _environnementJetonApplication = Environnement;
        return _jetonApplication.Acces;
    }

    /// <summary>Termine la connexion à partir de l'adresse (ou du code) affichée par eBay après le consentement.</summary>
    public async Task<EtatCompteEbay> TerminerConnexionAsync(string saisie, string? etatAttendu, CancellationToken annulation)
    {
        ExigerCles();
        var code = ExtraireCode(saisie, etatAttendu);
        var reponse = await DemanderJetonAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = Cles.NomRedirection.Trim(),
            },
            annulation);
        if (reponse.Rafraichissement is null)
        {
            throw new EbayException("eBay n'a pas renvoyé d'autorisation durable : recommencez la connexion.");
        }

        var jetons = reponse with { NomUtilisateur = await LireNomUtilisateurAsync(reponse.Acces, annulation) };
        coffre.Ecrire(CleJetons, JsonSerializer.Serialize(jetons));
        journal.LogInformation("Compte eBay connecté ({Environnement})", Environnement);
        return ObtenirEtat();
    }

    /// <summary>Jeton d'accès valide pour appeler l'API au nom du vendeur, renouvelé au besoin.</summary>
    public async Task<string> ObtenirJetonAccesAsync(CancellationToken annulation)
    {
        var jetons = LireJetons();
        if (jetons?.Rafraichissement is null)
        {
            throw new EbayException("Aucun compte eBay connecté : ouvrez les Réglages pour vous connecter.");
        }

        if (jetons.AccesExpireUtc - MargeExpiration > DateTime.UtcNow)
        {
            return jetons.Acces;
        }

        ExigerCles();
        var renouveles = await DemanderJetonAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = jetons.Rafraichissement,
                ["scope"] = string.Join(' ', Portees),
            },
            annulation);

        // Un renouvellement ne renvoie qu'un jeton d'accès : l'autorisation durable est conservée.
        coffre.Ecrire(CleJetons, JsonSerializer.Serialize(jetons with { Acces = renouveles.Acces, AccesExpireUtc = renouveles.AccesExpireUtc }));
        return renouveles.Acces;
    }

    /// <summary>Oublie les jetons sur ce poste. L'autorisation se révoque aussi depuis le compte eBay.</summary>
    public void Deconnecter()
    {
        coffre.Supprimer(CleJetons);
        journal.LogInformation("Compte eBay déconnecté sur ce poste ({Environnement})", Environnement);
    }

    /// <summary>
    /// Trouve le code d'autorisation dans ce que l'utilisateur a collé : l'adresse complète de la
    /// page de retour, ou le code seul.
    /// </summary>
    public static string ExtraireCode(string saisie, string? etatAttendu)
    {
        saisie = saisie.Trim();
        if (saisie.Length == 0)
        {
            throw new EbayException("Collez l'adresse de la page affichée par eBay après l'autorisation.");
        }

        var debutRequete = saisie.IndexOf('?');
        if (debutRequete < 0 && !saisie.Contains("code=", StringComparison.OrdinalIgnoreCase))
        {
            return Uri.UnescapeDataString(saisie);
        }

        // Découpage sur « & » uniquement : un code eBay décodé contient lui-même des « # ».
        var parametres = saisie[(debutRequete + 1)..]
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Where(p => p.Length == 2)
            .GroupBy(p => p[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => Uri.UnescapeDataString(g.First()[1]), StringComparer.OrdinalIgnoreCase);

        if (parametres.TryGetValue("error", out var erreur))
        {
            throw new EbayException(erreur == "access_denied"
                ? "L'autorisation a été refusée sur eBay."
                : $"eBay a refusé l'autorisation ({erreur}).");
        }

        if (!parametres.TryGetValue("code", out var code) || code.Length == 0)
        {
            throw new EbayException("Cette adresse ne contient pas de code d'autorisation : copiez l'adresse complète de la page de retour.");
        }

        if (etatAttendu is not null && parametres.TryGetValue("state", out var etat) && etat != etatAttendu)
        {
            throw new EbayException("Cette adresse ne correspond pas à la demande en cours : relancez « Se connecter à eBay ».");
        }

        return code;
    }

    /// <summary>Lit la réponse du service de jetons d'eBay.</summary>
    public static JetonsEbay LireReponseJetons(string json, DateTime maintenantUtc)
    {
        using var document = JsonDocument.Parse(json);
        var racine = document.RootElement;
        if (racine.Texte("access_token") is not { Length: > 0 } acces)
        {
            throw new EbayException("La réponse d'eBay ne contient pas de jeton.");
        }

        var rafraichissement = racine.Texte("refresh_token");
        return new JetonsEbay(
            acces,
            maintenantUtc.AddSeconds((double)(racine.Nombre("expires_in") ?? 7200m)),
            rafraichissement,
            rafraichissement is null || racine.Nombre("refresh_token_expires_in") is not { } duree ? null : maintenantUtc.AddSeconds((double)duree),
            null);
    }

    private async Task<JetonsEbay> DemanderJetonAsync(Dictionary<string, string> corps, CancellationToken annulation)
    {
        var secret = coffre.Lire(CleSecret) ?? "";
        using var requete = new HttpRequestMessage(HttpMethod.Post, $"https://{HoteApi}/identity/v1/oauth2/token")
        {
            Content = new FormUrlEncodedContent(corps),
        };
        requete.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Cles.IdentifiantApplication.Trim()}:{secret}")));

        using var reponse = await http.SendAsync(requete, annulation);
        var contenu = await reponse.Content.ReadAsStringAsync(annulation);
        if (reponse.IsSuccessStatusCode)
        {
            try
            {
                return LireReponseJetons(contenu, DateTime.UtcNow);
            }
            catch (JsonException erreur)
            {
                throw new EbayException("La réponse d'eBay est illisible.", erreur);
            }
        }

        // Seul le code d'erreur est journalisé : la description peut reprendre des éléments de la demande.
        var codeErreur = LireCodeErreur(contenu);
        journal.LogWarning("eBay a refusé la demande de jeton : HTTP {Statut}, {CodeErreur}", (int)reponse.StatusCode, codeErreur);
        throw new EbayException(codeErreur switch
        {
            "invalid_client" => "eBay ne reconnaît pas ces clés : vérifiez l'identifiant, la clé secrète et l'environnement choisi.",
            "invalid_grant" => "Le code d'autorisation est expiré ou déjà utilisé (il ne vaut que quelques minutes) : relancez « Se connecter à eBay ».",
            "invalid_scope" => "Ces clés n'ont pas tous les droits demandés : vérifiez les droits de l'application sur le portail développeur.",
            "invalid_request" => "eBay a rejeté la demande : vérifiez le nom de redirection (RuName).",
            _ => $"eBay a refusé la demande ({codeErreur ?? "erreur " + (int)reponse.StatusCode}).",
        });
    }

    private async Task<string?> LireNomUtilisateurAsync(string jetonAcces, CancellationToken annulation)
    {
        try
        {
            using var requete = new HttpRequestMessage(HttpMethod.Get, $"https://{HoteIdentite}/commerce/identity/v1/user/");
            requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jetonAcces);
            using var reponse = await http.SendAsync(requete, annulation);
            if (!reponse.IsSuccessStatusCode)
            {
                return null;
            }

            using var document = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync(annulation));
            return document.RootElement.Texte("username");
        }
        catch (Exception erreur) when (erreur is HttpRequestException or JsonException)
        {
            // Le nom n'est qu'un confort d'affichage : son absence n'empêche pas la connexion.
            journal.LogWarning(erreur, "Nom du compte eBay indisponible");
            return null;
        }
    }

    private JetonsEbay? LireJetons()
    {
        if (coffre.Lire(CleJetons) is not { Length: > 0 } json)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<JetonsEbay>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void ExigerCles()
    {
        if (!Cles.SontRenseignees || !SecretEnregistre)
        {
            throw new EbayException("Renseignez d'abord l'identifiant de l'application, sa clé secrète et le nom de redirection.");
        }
    }

    private static string? LireCodeErreur(string contenu)
    {
        try
        {
            using var document = JsonDocument.Parse(contenu);
            return document.RootElement.Texte("error");
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
