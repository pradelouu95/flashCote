using FlashCote.Coeur.Modele;
using Microsoft.EntityFrameworkCore;

namespace FlashCote.Coeur.Donnees;

/// <summary>Stockage des articles. Un contexte par opération.</summary>
public sealed class ServiceArticles(IDbContextFactory<ContexteAnnonces> fabrique)
{
    /// <summary>Applique les migrations en attente ; à appeler une fois au démarrage.</summary>
    public async Task PreparerBaseAsync(CancellationToken annulation)
    {
        await using var contexte = await fabrique.CreateDbContextAsync(annulation);
        await contexte.Database.MigrateAsync(annulation);
    }

    public async Task<List<Article>> ListerAsync(CancellationToken annulation)
    {
        await using var contexte = await fabrique.CreateDbContextAsync(annulation);
        return await contexte.Articles
            .AsNoTracking()
            .Include(a => a.Cotes)
            .OrderByDescending(a => a.Id)
            .ToListAsync(annulation);
    }

    /// <summary>Crée l'article s'il est nouveau, sinon remplace son contenu et ses cotes.</summary>
    public async Task EnregistrerAsync(Article article, CancellationToken annulation)
    {
        await using var contexte = await fabrique.CreateDbContextAsync(annulation);
        var maintenant = DateTime.UtcNow;
        article.ModifieLeUtc = maintenant;
        if (article.Id == 0)
        {
            article.CreeLeUtc = maintenant;
            contexte.Articles.Add(article);
            await contexte.SaveChangesAsync(annulation);
            return;
        }

        var existant = await contexte.Articles.Include(a => a.Cotes).SingleAsync(a => a.Id == article.Id, annulation);
        contexte.Entry(existant).CurrentValues.SetValues(article);
        existant.Photos = [.. article.Photos];
        contexte.RemoveRange(existant.Cotes);
        existant.Cotes = article.Cotes
            .Select(c => new Cote
            {
                Source = c.Source,
                Libelle = c.Libelle,
                Devise = c.Devise,
                PrixMarche = c.PrixMarche,
                PrixBas = c.PrixBas,
                MiseAJourUtc = c.MiseAJourUtc,
                Retenue = c.Retenue,
                CleVersion = c.CleVersion,
                LibelleVersion = c.LibelleVersion,
                UrlImageVersion = c.UrlImageVersion,
                ExtensionVersion = c.ExtensionVersion,
            })
            .ToList();
        await contexte.SaveChangesAsync(annulation);
    }

    public async Task<List<Dossier>> ListerDossiersAsync(CancellationToken annulation)
    {
        await using var contexte = await fabrique.CreateDbContextAsync(annulation);
        return await contexte.Dossiers.AsNoTracking().OrderBy(d => d.Nom).ToListAsync(annulation);
    }

    public async Task<Dossier> CreerDossierAsync(Jeu jeu, string nom, CancellationToken annulation)
    {
        await using var contexte = await fabrique.CreateDbContextAsync(annulation);
        var dossier = new Dossier { Jeu = jeu, Nom = nom.Trim(), CreeLeUtc = DateTime.UtcNow };
        contexte.Dossiers.Add(dossier);
        await contexte.SaveChangesAsync(annulation);
        return dossier;
    }

    public async Task RenommerDossierAsync(int id, string nom, CancellationToken annulation)
    {
        await using var contexte = await fabrique.CreateDbContextAsync(annulation);
        var dossier = await contexte.Dossiers.SingleAsync(d => d.Id == id, annulation);
        dossier.Nom = nom.Trim();
        await contexte.SaveChangesAsync(annulation);
    }

    /// <summary>Supprime le dossier ; ses cartes sont conservées et redeviennent « sans dossier ».</summary>
    public async Task SupprimerDossierAsync(int id, CancellationToken annulation)
    {
        await using var contexte = await fabrique.CreateDbContextAsync(annulation);

        // Fait explicitement plutôt que par la seule règle de la base : SQLite n'applique les clés
        // étrangères que si la connexion les a activées.
        await contexte.Articles.Where(a => a.DossierId == id)
            .ExecuteUpdateAsync(maj => maj.SetProperty(a => a.DossierId, (int?)null), annulation);
        await contexte.Dossiers.Where(d => d.Id == id).ExecuteDeleteAsync(annulation);
    }

    public async Task SupprimerAsync(int id, CancellationToken annulation)
    {
        await using var contexte = await fabrique.CreateDbContextAsync(annulation);
        var article = await contexte.Articles.SingleOrDefaultAsync(a => a.Id == id, annulation);
        if (article is not null)
        {
            contexte.Articles.Remove(article);
            await contexte.SaveChangesAsync(annulation);
        }
    }
}
