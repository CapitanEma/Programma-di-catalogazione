using MagicCatalog.Web.Catalog;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MagicCatalog.Web.Data;

/// <summary>Database del catalogo. C'è un solo utente, quindi non esistono ruoli.</summary>
public class CatalogDbContext(DbContextOptions<CatalogDbContext> options)
    : IdentityUserContext<IdentityUser>(options)
{
    public DbSet<Printing> Printings => Set<Printing>();
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<CatalogUpdate> CatalogUpdates => Set<CatalogUpdate>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Printing>(printing =>
        {
            // L'ID arriva da Scryfall.
            printing.Property(row => row.Id).ValueGeneratedNever();
            printing.HasIndex(row => row.OracleId);
            printing.HasIndex(row => new { row.SetCode, row.CollectorNumber });
        });
        builder.Entity<Card>(card =>
        {
            card.HasKey(row => row.OracleId);
            card.Property(row => row.OracleId).ValueGeneratedNever();
        });
        builder.Entity<CatalogUpdate>().Property(row => row.Outcome).HasConversion<string>();
    }
}
