using System.Net;

namespace MagicCatalog.Tests;

public class ImageTests(PostgresFixture postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Immagini: si scaricano solo quando servono e una volta sola, faccia per faccia")]
    public async Task DownloadsOnceOnDemand()
    {
        await using var app = new CatalogApp(postgres.Container);
        var client = await StartAsync(app);
        Assert.Empty(app.Scryfall.ImageRequests);

        foreach (var face in new[] { 0, 0, 1 })
        {
            var response = await client.GetAsync($"/immagini/{Id(app, "isd", "51", "en")}/{face}/Small", Cancel);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
        }

        Assert.Equal(["/small/front", "/small/back"],
            app.Scryfall.ImageRequests.Select(uri => string.Concat(uri.Segments.Take(3)).TrimEnd('/')));
        Assert.Equal(2, Files(app).Length);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/immagini/{Id(app, "isd", "51", "en")}/2/Small", Cancel)).StatusCode);
    }

    [Fact(DisplayName = "Immagini: se Scryfall ne pubblica una nuova si riscarica e sostituisce la vecchia")]
    public async Task NewAddressIsDownloadedAgain()
    {
        await using var app = new CatalogApp(postgres.Container);
        var client = await StartAsync(app);
        var path = $"/immagini/{Id(app, "m10", "146", "it")}/0/Small";
        await client.GetAsync(path, Cancel);
        var before = Assert.Single(Files(app));

        var images = app.Scryfall.Card("m10", "146", "it")["image_uris"]!;
        images["small"] = (string)images["small"]! + "9";
        app.Scryfall.UpdatedAt = app.Scryfall.UpdatedAt.AddDays(1);
        await app.ImportAsync();

        // Se il download non riesce resta quella che c'è.
        app.Scryfall.Failure = HttpStatusCode.NotFound;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path, Cancel)).StatusCode);
        Assert.Equal(before, Assert.Single(Files(app)));

        app.Scryfall.Failure = null;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path, Cancel)).StatusCode);
        Assert.NotEqual(before, Assert.Single(Files(app)));
    }

    [Fact(DisplayName = "Immagini: se il download non riesce la ricerca continua a funzionare e non resta alcun file")]
    public async Task FailedDownloadLeavesNothing()
    {
        await using var app = new CatalogApp(postgres.Container);
        var client = await StartAsync(app);
        app.Scryfall.Failure = HttpStatusCode.ServiceUnavailable;

        Assert.Equal(HttpStatusCode.NotFound,
            (await client.GetAsync($"/immagini/{Id(app, "m10", "146", "it")}/0/Small", Cancel)).StatusCode);

        Assert.Empty(Files(app));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/carte?q=fulmine", Cancel)).StatusCode);
    }

    [Fact(DisplayName = "Immagini: segnaposto e indirizzi fuori da Scryfall non si scaricano mai")]
    public async Task NeverDownloadsPlaceholdersOrForeignAddresses()
    {
        await using var app = new CatalogApp(postgres.Container);
        app.Scryfall.Card("m10", "146", "en")["image_uris"]!["small"] = "https://scryfall.io.example.com/a.jpg";
        app.Scryfall.Card("m10", "146", "ja")["image_uris"]!["small"] = "http://cards.scryfall.io/a.jpg";
        var client = await StartAsync(app);
        var requests = app.Scryfall.Requests.Count;

        foreach (var id in new[] { Id(app, "3ed", "162", "it"), Id(app, "m10", "146", "en"), Id(app, "m10", "146", "ja") })
        {
            Assert.Equal(HttpStatusCode.NotFound,
                (await client.GetAsync($"/immagini/{id}/0/Small", Cancel)).StatusCode);
        }

        Assert.Equal(requests, app.Scryfall.Requests.Count);
    }

    private static async Task<HttpClient> StartAsync(CatalogApp app)
    {
        await app.ImportAsync();
        var client = app.CreateBrowser();
        await app.LoginAsync(client);
        return client;
    }

    private static string Id(CatalogApp app, string set, string number, string language) =>
        (string)app.Scryfall.Card(set, number, language)["id"]!;

    private static string[] Files(CatalogApp app) =>
        [.. app.Images.EnumerateFiles("*", SearchOption.AllDirectories).Select(file => file.Name)];
}
