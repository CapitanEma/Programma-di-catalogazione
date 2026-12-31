using Microsoft.AspNetCore.Identity;

namespace MagicCatalog.Web.Data;

/// <summary>Traduce gli errori che una configurazione sbagliata dell'utente può provocare.</summary>
public class ItalianIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) => new()
    {
        Code = nameof(PasswordTooShort),
        Description = $"La password deve avere almeno {length} caratteri.",
    };

    public override IdentityError InvalidUserName(string? userName) => new()
    {
        Code = nameof(InvalidUserName),
        Description = "Il nome utente può contenere solo lettere senza accento, numeri e i simboli - . _ @ +",
    };
}
