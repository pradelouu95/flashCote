using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using FlashCote.Serveur;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Formatting.Compact;

var application = WebApplication.CreateBuilder(args);
var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

// Logs structurés locaux (palier 1 de logs.md) : un fichier JSON par jour, 14 jours conservés.
// Ni mot de passe, ni jeton, ni état d'accès n'y sont écrits.
application.Host.UseSerilog((contexte, journal) => journal
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "FlashCote.Serveur")
    .Enrich.WithProperty("Environnement", contexte.HostingEnvironment.EnvironmentName)
    .Enrich.WithProperty("Version", version)
    .WriteTo.File(
        new CompactJsonFormatter(),
        Path.Combine(contexte.Configuration["Logs:Dossier"] ?? "logs", "serveur-.json"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14));

application.Services.Configure<ReglagesServeur>(application.Configuration.GetSection("Serveur"));
application.Services.AddDbContext<ContexteComptes>(options =>
    options.UseSqlite(application.Configuration.GetConnectionString("Comptes") ?? "Data Source=comptes.db"));

application.Services
    .AddIdentityApiEndpoints<Utilisateur>(options =>
    {
        // Longueur plutôt que complexité imposée : une phrase longue vaut mieux qu'un mot tordu.
        options.Password.RequiredLength = 10;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireDigit = false;
        options.User.RequireUniqueEmail = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<ContexteComptes>();
application.Services.AddAuthorization();
application.Services.AddOpenApi();

// Frein aux essais de mots de passe en série : un quota de requêtes de compte par adresse IP.
application.Services.AddRateLimiter(limites =>
{
    limites.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    limites.AddPolicy("comptes", contexte => RateLimitPartition.GetFixedWindowLimiter(
        contexte.Connection.RemoteIpAddress?.ToString() ?? "inconnue",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = contexte.RequestServices.GetRequiredService<IOptions<ReglagesServeur>>().Value.RequetesCompteParMinute,
            Window = TimeSpan.FromMinutes(1),
        }));
});

var serveur = application.Build();

await using (var portee = serveur.Services.CreateAsyncScope())
{
    await portee.ServiceProvider.GetRequiredService<ContexteComptes>().Database.MigrateAsync();
}

// Une ligne par requête : chemin sans paramètres, résultat, durée, identifiant d'opération.
serveur.Use(async (contexte, suite) =>
{
    var chrono = Stopwatch.StartNew();
    var journal = contexte.RequestServices.GetRequiredService<ILogger<Program>>();
    using var operation = journal.BeginScope(new Dictionary<string, object> { ["IdOperation"] = contexte.TraceIdentifier });
    await suite();
    journal.LogInformation(
        "Requête {Methode} {Chemin} : {Statut} en {DureeMs} ms",
        contexte.Request.Method, contexte.Request.Path.Value, contexte.Response.StatusCode, chrono.ElapsedMilliseconds);
});

serveur.UseRateLimiter();
serveur.UseAuthorization();

if (serveur.Environment.IsDevelopment())
{
    serveur.MapOpenApi();
}

serveur.MapGet("/sante", () => Results.Ok(new { etat = "ok" }));

// Inscription, connexion et renouvellement des jetons : fournis par ASP.NET Core Identity.
serveur.MapGroup("/comptes").MapIdentityApi<Utilisateur>().RequireRateLimiting("comptes");

// Compte connecté et validité de son accès.
serveur.MapGet("/compte", async (HttpContext contexte, UserManager<Utilisateur> comptes, IOptions<ReglagesServeur> reglages) =>
    await comptes.GetUserAsync(contexte.User) is { } utilisateur
        ? Results.Ok(Acces.Calculer(utilisateur, reglages.Value.JoursEssai, DateTime.UtcNow))
        : Results.Unauthorized())
    .RequireAuthorization();

// Prolonger l'accès d'un compte, en attendant le raccordement à un paiement.
serveur.MapPut("/administration/acces", async (
    DemandeAcces demande, HttpContext contexte, UserManager<Utilisateur> comptes,
    IOptions<ReglagesServeur> reglages, ILogger<Program> journal) =>
{
    var attendue = Encoding.UTF8.GetBytes(reglages.Value.CleAdministration);
    var recue = Encoding.UTF8.GetBytes(contexte.Request.Headers["X-Cle-Administration"].ToString());

    // Sans clé configurée, l'administration n'existe pas ; la comparaison ne révèle rien par sa durée.
    if (attendue.Length == 0 || !CryptographicOperations.FixedTimeEquals(attendue, recue))
    {
        return Results.NotFound();
    }

    if (await comptes.FindByEmailAsync(demande.Adresse) is not { } utilisateur)
    {
        return Results.NotFound();
    }

    utilisateur.AccesJusquAuUtc = demande.JusquAuUtc.ToUniversalTime();
    await comptes.UpdateAsync(utilisateur);
    journal.LogInformation("Accès d'un compte modifié par l'administration");
    return Results.Ok(Acces.Calculer(utilisateur, reglages.Value.JoursEssai, DateTime.UtcNow));
}).RequireRateLimiting("comptes");

await serveur.RunAsync();

/// <summary>Point d'entrée, visible des tests qui démarrent le serveur en mémoire.</summary>
public partial class Program;
