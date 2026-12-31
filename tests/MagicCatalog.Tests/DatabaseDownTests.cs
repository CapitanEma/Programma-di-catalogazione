using System.Net;
using Testcontainers.PostgreSql;

namespace MagicCatalog.Tests;

public class DatabaseDownTests
{
    [Fact(DisplayName = "Errori: a database fermo compare un messaggio in italiano, anche per chi è già entrato")]
    public async Task ShowsItalianMessage()
    {
        await using var postgres = new PostgreSqlBuilder(PostgresFixture.Image).Build();
        await postgres.StartAsync(TestContext.Current.CancellationToken);
        await using var app = new CatalogApp(postgres);
        var client = app.CreateBrowser();
        await app.LoginAsync(client);

        await postgres.StopAsync(TestContext.Current.CancellationToken);

        foreach (var response in new[]
        {
            await client.GetAsync("/", TestContext.Current.CancellationToken),
            await app.LoginAsync(app.CreateBrowser()),
        })
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Contains("Database non raggiungibile", await CatalogApp.ReadAsync(response));
        }

        var styles = await client.GetAsync(
            "/lib/bootstrap/dist/css/bootstrap.min.css", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, styles.StatusCode);
    }
}
