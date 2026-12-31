using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MagicCatalog.Web.Data;

/// <summary>Database del catalogo. C'è un solo utente, quindi non esistono ruoli.</summary>
public class CatalogDbContext(DbContextOptions<CatalogDbContext> options)
    : IdentityUserContext<IdentityUser>(options);
