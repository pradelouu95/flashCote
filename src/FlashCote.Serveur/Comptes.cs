using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FlashCote.Serveur;

/// <summary>Compte d'un utilisateur de l'application. Le mot de passe n'est conservé que haché, par Identity.</summary>
public sealed class Utilisateur : IdentityUser
{
    public DateTime CreeLeUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Fin de l'accès accordé (abonnement) ; null tant que le compte n'a que sa période d'essai.</summary>
    public DateTime? AccesJusquAuUtc { get; set; }
}

public sealed class ContexteComptes(DbContextOptions<ContexteComptes> options) : IdentityDbContext<Utilisateur>(options);

/// <summary>Réglages du serveur, lus dans la configuration (fichier, variables d'environnement).</summary>
public sealed class ReglagesServeur
{
    /// <summary>Durée de l'accès offert à la création d'un compte.</summary>
    public int JoursEssai { get; set; } = 14;

    /// <summary>Nombre de requêtes de compte acceptées par minute pour une même adresse IP.</summary>
    public int RequetesCompteParMinute { get; set; } = 20;

    /// <summary>
    /// Clé exigée par les opérations d'administration. Jamais dans le dépôt : variable
    /// d'environnement <c>Serveur__CleAdministration</c>. Vide : l'administration est fermée.
    /// </summary>
    public string CleAdministration { get; set; } = "";
}

/// <summary>Ce que l'application reçoit sur le compte connecté.</summary>
/// <param name="AccesJusquAuUtc">Fin de l'essai ou de l'abonnement.</param>
/// <param name="Essai">Vrai tant que le compte n'a jamais reçu d'accès au-delà de l'essai.</param>
public sealed record EtatAcces(string Adresse, DateTime AccesJusquAuUtc, bool AccesActif, bool Essai);

/// <summary>L'adresse est dans le corps de la requête, pas dans son chemin : les chemins sont journalisés.</summary>
public sealed record DemandeAcces(string Adresse, DateTime JusquAuUtc);

/// <summary>Règle d'accès : essai à compter de la création, puis date accordée au compte.</summary>
public static class Acces
{
    public static EtatAcces Calculer(Utilisateur utilisateur, int joursEssai, DateTime maintenantUtc)
    {
        var finEssai = utilisateur.CreeLeUtc.AddDays(joursEssai);
        var fin = utilisateur.AccesJusquAuUtc ?? finEssai;
        return new EtatAcces(utilisateur.Email ?? "", fin, fin > maintenantUtc, utilisateur.AccesJusquAuUtc is null);
    }
}
