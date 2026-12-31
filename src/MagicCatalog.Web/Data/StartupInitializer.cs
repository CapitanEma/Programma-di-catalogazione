using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MagicCatalog.Web.Data;

/// <summary>
/// Prima di accettare richieste applica le migrazioni e allinea l'unico utente alla configurazione.
/// La configurazione è l'unico posto in cui si cambiano nome utente e password.
/// </summary>
public class StartupInitializer(
    CatalogDbContext database,
    UserManager<IdentityUser> users,
    IConfiguration configuration,
    ILogger<StartupInitializer> logger)
{
    public async Task RunAsync()
    {
        await database.Database.MigrateAsync();
        await SyncUserAsync();
    }

    private async Task SyncUserAsync()
    {
        var userName = configuration["Login:Username"];
        var password = configuration["Login:Password"];
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Mancano le credenziali di accesso: imposta Login:Username e Login:Password nella configurazione.");
        }

        var user = await users.Users.SingleOrDefaultAsync();
        if (user is null)
        {
            Check(await users.CreateAsync(new IdentityUser(userName), password));
            logger.LogInformation("Creato l'utente del catalogo.");
            return;
        }

        if (user.UserName != userName)
        {
            Check(await users.SetUserNameAsync(user, userName));
            logger.LogInformation("Aggiornato il nome utente dalla configurazione.");
        }

        if (!await users.CheckPasswordAsync(user, password))
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            Check(await users.ResetPasswordAsync(user, token, password));
            Check(await users.SetLockoutEndDateAsync(user, null));
            logger.LogInformation("Aggiornata la password dalla configurazione.");
        }
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Credenziali di accesso non valide nella configurazione: "
                + string.Join(" ", result.Errors.Select(error => error.Description)));
        }
    }
}
