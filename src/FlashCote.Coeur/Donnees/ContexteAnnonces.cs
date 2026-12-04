using FlashCote.Coeur.Modele;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FlashCote.Coeur.Donnees;

public sealed class ContexteAnnonces(DbContextOptions<ContexteAnnonces> options) : DbContext(options)
{
    public DbSet<Article> Articles => Set<Article>();

    public DbSet<Dossier> Dossiers => Set<Dossier>();

    protected override void OnModelCreating(ModelBuilder modele)
    {
        modele.Entity<Article>(article =>
        {
            article.Property(a => a.IdentifiantCarte).HasMaxLength(100);
            article.Property(a => a.Nom).HasMaxLength(200);
            article.Property(a => a.Numero).HasMaxLength(50);
            article.Property(a => a.Extension).HasMaxLength(200);
            article.Property(a => a.Version).HasMaxLength(200);
            article.Property(a => a.Numerotation).HasMaxLength(20);
            article.Property(a => a.Langue).HasMaxLength(50);
            article.Property(a => a.Titre).HasMaxLength(200);
            article.Property(a => a.Remarque).HasMaxLength(1000);
            article.Property(a => a.CategorieEbay).HasMaxLength(20);
            article.Property(a => a.CategorieEbayNom).HasMaxLength(300);
            article.Property(a => a.SocieteGradation).HasMaxLength(50);
            article.Property(a => a.NoteGradation).HasMaxLength(20);
            article.Property(a => a.NumeroCertification).HasMaxLength(50);
            article.HasMany(a => a.Cotes).WithOne().HasForeignKey(c => c.ArticleId).OnDelete(DeleteBehavior.Cascade);

            // Supprimer un dossier ne supprime jamais ses cartes : elles redeviennent « sans dossier ».
            article.HasOne<Dossier>().WithMany().HasForeignKey(a => a.DossierId).OnDelete(DeleteBehavior.SetNull);
        });

        modele.Entity<Dossier>(dossier => dossier.Property(d => d.Nom).HasMaxLength(100));

        modele.Entity<Cote>(cote =>
        {
            cote.Property(c => c.Libelle).HasMaxLength(300);
            cote.Property(c => c.Devise).HasMaxLength(3);
            cote.Property(c => c.CleVersion).HasMaxLength(50);
            cote.Property(c => c.LibelleVersion).HasMaxLength(200);
            cote.Property(c => c.ExtensionVersion).HasMaxLength(200);
        });
    }
}

/// <summary>Utilisé uniquement par l'outil <c>dotnet ef</c> pour créer les migrations.</summary>
public sealed class FabriqueContexteConception : IDesignTimeDbContextFactory<ContexteAnnonces>
{
    public ContexteAnnonces CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ContexteAnnonces>().UseSqlite("Data Source=conception.db").Options);
}
