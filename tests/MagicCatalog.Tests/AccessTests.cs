using System.Net;

namespace MagicCatalog.Tests;

public class AccessTests(PostgresFixture postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "Accesso: senza login ogni indirizzo porta alla pagina di accesso")]
    [InlineData("/")]
    [InlineData("/Home/Index")]
    [InlineData("/Account/Register")]
    [InlineData("/indirizzo/inesistente")]
    public async Task AnonymousIsSentToLogin(string path)
    {
        await using var app = new CatalogApp(postgres.Container);

        var response = await app.CreateBrowser().GetAsync(path, Cancel);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location!.AbsolutePath);
    }

    [Fact(DisplayName = "Accesso: la pagina di login e i suoi stili si aprono senza login")]
    public async Task LoginPageAndStylesArePublic()
    {
        await using var app = new CatalogApp(postgres.Container);
        var client = app.CreateBrowser();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Account/Login", Cancel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await client.GetAsync("/lib/bootstrap/dist/css/bootstrap.min.css", Cancel)).StatusCode);
    }

    [Fact(DisplayName = "Accesso: con le credenziali giuste si entra, anche in HTTP, e poi si esce")]
    public async Task LoginAndLogout()
    {
        await using var app = new CatalogApp(postgres.Container);
        var client = app.CreateBrowser();

        var login = await app.LoginAsync(client);

        Assert.Equal("/", login.Headers.Location?.OriginalString);
        Assert.DoesNotContain("; secure", string.Join("\n", login.Headers.GetValues("Set-Cookie")),
            StringComparison.OrdinalIgnoreCase);
        var home = await client.GetAsync("/", Cancel);
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        var html = await CatalogApp.ReadAsync(home);
        Assert.Contains("La tua collezione", html);

        var token = html.Split("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"")[1].Split('"')[0];
        await client.PostAsync("/Account/Logout",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }), Cancel);
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/", Cancel)).StatusCode);
    }

    [Fact(DisplayName = "Accesso: password sbagliata rifiutata, dopo 5 tentativi l'accesso si blocca")]
    public async Task WrongPasswordAndLockout()
    {
        await using var app = new CatalogApp(postgres.Container);
        var client = app.CreateBrowser();

        for (var attempt = 1; attempt < 5; attempt++)
        {
            var wrong = await CatalogApp.LoginAsync(client, app.UserName, "password sbagliata");
            Assert.Contains("Nome utente o password non corretti.", await CatalogApp.ReadAsync(wrong));
        }

        await CatalogApp.LoginAsync(client, app.UserName, "password sbagliata");
        var locked = await app.LoginAsync(client);

        Assert.Contains("Troppi tentativi", await CatalogApp.ReadAsync(locked));
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/", Cancel)).StatusCode);
    }

    [Fact(DisplayName = "Accesso: dopo il login non si viene mandati su un altro sito")]
    public async Task ExternalReturnUrlIsIgnored()
    {
        await using var app = new CatalogApp(postgres.Container);

        var login = await app.LoginAsync(app.CreateBrowser(), "https://example.com/");

        Assert.Equal("/", login.Headers.Location?.OriginalString);
    }

    [Fact(DisplayName = "Accesso: una richiesta di modifica senza token è rifiutata con un messaggio in italiano")]
    public async Task PostWithoutTokenIsRejected()
    {
        await using var app = new CatalogApp(postgres.Container);

        var response = await app.CreateBrowser().PostAsync("/Account/Login",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["UserName"] = app.UserName,
                ["Password"] = app.Password,
            }), Cancel);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Richiesta non valida", await CatalogApp.ReadAsync(response));
    }

    [Theory(DisplayName = "Accesso: non esiste una pagina per registrare utenti")]
    [InlineData("/Account/Register")]
    [InlineData("/Identity/Account/Register")]
    public async Task RegistrationDoesNotExist(string path)
    {
        await using var app = new CatalogApp(postgres.Container);
        var client = app.CreateBrowser();
        await app.LoginAsync(client);

        var response = await client.GetAsync(path, Cancel);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Pagina non trovata", await CatalogApp.ReadAsync(response));
    }
}
