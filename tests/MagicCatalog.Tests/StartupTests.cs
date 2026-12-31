using System.Net;
using MagicCatalog.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace MagicCatalog.Tests;

public class StartupTests(PostgresFixture postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Avvio: le migrazioni creano lo schema da un database vuoto e coprono tutto il modello")]
    public async Task MigrationsMatchTheModel()
    {
        await using var app = new CatalogApp(postgres.Container);
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database;

        Assert.NotEmpty(await database.GetAppliedMigrationsAsync(Cancel));
        Assert.Empty(await database.GetPendingMigrationsAsync(Cancel));
        Assert.False(database.HasPendingModelChanges());
    }

    [Fact(DisplayName = "Avvio: cambiando le credenziali nella configurazione l'utente resta uno solo e vale la nuova password")]
    public async Task ChangedCredentialsReplaceTheOldOnes()
    {
        await using var before = new CatalogApp(postgres.Container);
        Assert.Equal(HttpStatusCode.Redirect, (await before.LoginAsync(before.CreateBrowser())).StatusCode);

        await using var after = new CatalogApp(postgres.Container)
        {
            DatabaseName = before.DatabaseName,
            UserName = "nuovo.utente",
            Password = "un'altra password",
        };

        var client = after.CreateBrowser();
        var old = await CatalogApp.LoginAsync(client, before.UserName, before.Password);
        Assert.Contains("non corretti", await CatalogApp.ReadAsync(old));
        Assert.Equal(HttpStatusCode.Redirect, (await after.LoginAsync(client)).StatusCode);
        await using var scope = after.Services.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Users.CountAsync(Cancel));
    }

    [Fact(DisplayName = "Avvio: dopo un cambio di password le sessioni già aperte non valgono più")]
    public async Task ChangedPasswordClosesOpenSessions()
    {
        var keys = Directory.CreateTempSubdirectory("magic-keys-");
        try
        {
            await using var before = new CatalogApp(postgres.Container) { KeysPath = keys.FullName };
            var cookie = SessionCookie(await before.LoginAsync(before.CreateBrowser()));
            Assert.Equal(HttpStatusCode.OK, (await GetHomeAsync(before, cookie)).StatusCode);

            await using var after = new CatalogApp(postgres.Container)
            {
                DatabaseName = before.DatabaseName,
                KeysPath = keys.FullName,
                Password = "un'altra password",
            };

            var response = await GetHomeAsync(after, cookie);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("/Account/Login", response.Headers.Location!.AbsolutePath);
        }
        finally
        {
            keys.Delete(recursive: true);
        }
    }

    [Theory(DisplayName = "Avvio: senza credenziali valide l'app non parte e spiega perché")]
    [InlineData("", "password di prova", "Mancano le credenziali")]
    [InlineData("utente", "", "Mancano le credenziali")]
    [InlineData("utente", "corta", "almeno 12 caratteri")]
    [InlineData("nome utente", "password di prova", "Il nome utente può contenere solo")]
    public async Task InvalidCredentialsStopTheApp(string userName, string password, string message)
    {
        await using var app = new CatalogApp(postgres.Container) { UserName = userName, Password = password };

        var error = Assert.Throws<InvalidOperationException>(() => app.CreateBrowser());

        Assert.Contains(message, error.Message);
    }

    [Fact(DisplayName = "Avvio: con le chiavi salvate il login sopravvive al riavvio dell'app")]
    public async Task SessionSurvivesRestart()
    {
        var keys = Directory.CreateTempSubdirectory("magic-keys-");
        try
        {
            await using var before = new CatalogApp(postgres.Container) { KeysPath = keys.FullName };
            var cookie = SessionCookie(await before.LoginAsync(before.CreateBrowser()));

            await using var after = new CatalogApp(postgres.Container)
            {
                DatabaseName = before.DatabaseName,
                KeysPath = keys.FullName,
            };

            Assert.Equal(HttpStatusCode.OK, (await GetHomeAsync(after, cookie)).StatusCode);
        }
        finally
        {
            keys.Delete(recursive: true);
        }
    }

    [Fact(DisplayName = "Avvio: la password del database può contenere qualsiasi simbolo")]
    public void DatabasePasswordMayContainSymbols()
    {
        const string password = "a;Host=altro' \"b=";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Host"] = "db",
            ["Database:Password"] = password,
        }).Build();

        var result = new NpgsqlConnectionStringBuilder(DatabaseSettings.BuildConnectionString(configuration));

        Assert.Equal(("db", password), (result.Host, result.Password));
    }

    private static string SessionCookie(HttpResponseMessage login) => login.Headers.GetValues("Set-Cookie")
        .Single(value => value.StartsWith(".AspNetCore.Identity.Application=")).Split(';')[0];

    private static Task<HttpResponseMessage> GetHomeAsync(CatalogApp app, string cookie)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("Cookie", cookie);
        return app.CreateBrowser().SendAsync(request, Cancel);
    }
}
