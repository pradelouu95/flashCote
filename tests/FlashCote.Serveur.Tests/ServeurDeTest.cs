using FlashCote.Coeur.Ebay;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FlashCote.Serveur.Tests;

/// <summary>Le vrai serveur, démarré en mémoire sur une base de comptes temporaire.</summary>
public sealed class ServeurDeTest : WebApplicationFactory<Program>
{
    public const string CleAdministration = "cle-d-administration-de-test";

    private readonly string _dossier = Path.Combine(Path.GetTempPath(), $"annonces-serveur-{Guid.NewGuid():N}");

    public int RequetesCompteParMinute { get; init; } = 1000;

    /// <summary>Vide : l'administration est fermée, comme sur un serveur où la clé n'a pas été fournie.</summary>
    public string Cle { get; init; } = CleAdministration;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_dossier);
        builder.UseSetting("ConnectionStrings:Comptes", $"Data Source={Path.Combine(_dossier, "comptes.db")}");
        builder.UseSetting("Logs:Dossier", Path.Combine(_dossier, "logs"));
        builder.UseSetting("Serveur:CleAdministration", Cle);
        builder.UseSetting("Serveur:RequetesCompteParMinute", RequetesCompteParMinute.ToString());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_dossier, recursive: true);
        }
        catch (IOException)
        {
            // Journal encore ouvert par le serveur en cours d'arrêt : le dossier temporaire sera nettoyé par le système.
        }
    }
}

/// <summary>Coffre en mémoire, à la place du coffre chiffré de Windows.</summary>
public sealed class CoffreEnMemoire : ICoffreSecrets
{
    public Dictionary<string, string> Contenu { get; } = [];

    public string? Lire(string cle) => Contenu.GetValueOrDefault(cle);

    public void Ecrire(string cle, string valeur) => Contenu[cle] = valeur;

    public void Supprimer(string cle) => Contenu.Remove(cle);
}

/// <summary>Horloge que le test avance à la main.</summary>
public sealed class HorlogeReglable : TimeProvider
{
    public TimeSpan Avance { get; set; }

    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + Avance;
}

/// <summary>Réseau coupé à la demande, pour éprouver le fonctionnement hors ligne.</summary>
public sealed class ReseauCoupable(HttpMessageHandler reseau) : DelegatingHandler(reseau)
{
    public bool Coupe { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Coupe ? throw new HttpRequestException("Réseau coupé par le test.") : base.SendAsync(request, cancellationToken);
}
