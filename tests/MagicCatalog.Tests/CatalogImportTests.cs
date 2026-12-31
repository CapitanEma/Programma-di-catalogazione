using System.Globalization;
using System.Net;
using MagicCatalog.Web.Catalog;
using MagicCatalog.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MagicCatalog.Tests;

public class CatalogImportTests(PostgresFixture postgres)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Catalogo: si importano solo le carte stampate in italiano, inglese e giapponese")]
    public async Task ImportsOnlyWantedPrintings()
    {
        await using var app = new CatalogApp(postgres.Container);

        var update = await app.ImportAsync();

        Assert.Equal((UpdateOutcome.Succeeded, FakeScryfall.SampleSize, FakeScryfall.SampleSize, 0, 0),
            (update!.Outcome, update.Total, update.Added, update.Changed, update.Removed));
        Assert.Equal(app.Scryfall.UpdatedAt, update.FileDate);
        var printings = await ReadAsync(app, database => database.Printings.ToListAsync(Cancel));
        Assert.Equal(FakeScryfall.SampleSize, printings.Count);
        Assert.Equal(["en", "it", "ja"], printings.Select(row => row.Language).Distinct().Order());
        Assert.DoesNotContain(printings, row => row.SetCode == "prm");
    }

    [Fact(DisplayName = "Catalogo: carte a due facce, numeri con simboli, finiture e nomi mancanti si leggono bene")]
    public async Task ReadsSpecialCards()
    {
        await using var app = new CatalogApp(postgres.Container);
        await app.ImportAsync();

        var delver = await PrintingAsync(app, "isd", "51", "it");
        Assert.Equal("Scopritore di Segreti // Insetto Aberrante", delver.PrintedName);
        Assert.Equal((2, 2, "U"), (delver.SmallImages.Length, delver.NormalImages.Length, delver.Colors));
        var reversible = await PrintingAsync(app, "sld", "1123", "en");
        Assert.NotEqual(Guid.Empty, reversible.OracleId);
        Assert.StartsWith("Legendary Creature", reversible.TypeLine);
        Assert.Equal(["foil"], (await PrintingAsync(app, "7ed", "319★", "en")).Finishes);
        Assert.Equal(["nonfoil", "foil", "etched"], (await PrintingAsync(app, "sta", "42", "en")).Finishes);
        Assert.Null((await PrintingAsync(app, "7ed", "319", "it")).PrintedName);
        Assert.Equal("Godzilla, Primeval Champion", (await PrintingAsync(app, "iko", "377", "en")).PrintedName);
    }

    [Fact(DisplayName = "Catalogo: i prezzi in euro sono giusti anche con le impostazioni italiane, e assente non vale zero")]
    public async Task ReadsPrices()
    {
        await using var app = new CatalogApp(postgres.Container);
        app.Scryfall.Card("sta", "42", "en")["prices"]!["eur_etched"] = "1234.50";
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("it-IT");
        try
        {
            await app.ImportAsync();
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }

        var bolt = await PrintingAsync(app, "sta", "42", "en");
        Assert.Equal((3.53m, 6.94m, 1234.50m, app.Scryfall.UpdatedAt),
            (bolt.PriceEur, bolt.PriceEurFoil, bolt.PriceEurEtched, bolt.PricesDate));
        var italian = await PrintingAsync(app, "m10", "146", "it");
        Assert.Equal((null, null, null), (italian.PriceEur, italian.PriceEurFoil, italian.PricesDate));
    }

    [Fact(DisplayName = "Catalogo: un file già importato non si importa di nuovo")]
    public async Task SameFileIsNotImportedTwice()
    {
        await using var app = new CatalogApp(postgres.Container);
        await app.ImportAsync();

        Assert.Null(await app.ImportAsync());

        Assert.Single(app.Scryfall.Requests, request => request.RequestUri!.Host == "data.scryfall.io");
        Assert.Equal(1, await ReadAsync(app, database => database.CatalogUpdates.CountAsync(Cancel)));
    }

    [Theory(DisplayName = "Catalogo: se il file è interrotto o ha molte meno carte resta in uso quello precedente")]
    [InlineData(0.5, 0, "incompleto|interrotto|Errore imprevisto")]
    [InlineData(0.999, 0, "incompleto|interrotto|Errore imprevisto")]
    [InlineData(1, 10, "molte meno carte")]
    public async Task BadFileKeepsThePreviousCatalog(double deliveredShare, int missingCards, string message)
    {
        await using var app = new CatalogApp(postgres.Container);
        await app.ImportAsync();
        NextDay(app);
        app.Scryfall.Card("m10", "146", "en")["prices"]!["eur"] = "99.00";
        app.Scryfall.Cards.RemoveRange(app.Scryfall.Cards.Count - missingCards, missingCards);
        app.Scryfall.DeliveredShare = deliveredShare;

        var update = await app.ImportAsync();

        Assert.Equal(UpdateOutcome.Failed, update!.Outcome);
        Assert.Matches(message, update.Error);
        Assert.Equal(1.43m, (await PrintingAsync(app, "m10", "146", "en")).PriceEur);
        Assert.Equal(FakeScryfall.SampleSize,
            await ReadAsync(app, database => database.Printings.CountAsync(row => row.RemovedAt == null, Cancel)));

        app.Scryfall.DeliveredShare = 1;
        app.Scryfall.Cards.AddRange(new FakeScryfall().Cards.TakeLast(missingCards));
        Assert.Equal(UpdateOutcome.Succeeded, (await app.ImportAsync())!.Outcome);
    }

    [Fact(DisplayName = "Catalogo: un prezzo cambiato aggiorna solo quella stampa e la data di tutti i prezzi")]
    public async Task ChangedPriceIsUpdated()
    {
        await using var app = new CatalogApp(postgres.Container);
        await app.ImportAsync();
        NextDay(app);
        app.Scryfall.Card("m10", "146", "en")["prices"]!["eur"] = "2.00";

        var update = await app.ImportAsync();

        Assert.Equal((0, 1, 0), (update!.Added, update.Changed, update.Removed));
        Assert.Equal(2.00m, (await PrintingAsync(app, "m10", "146", "en")).PriceEur);
        Assert.Equal(app.Scryfall.UpdatedAt, (await PrintingAsync(app, "sta", "42", "en")).PricesDate);
    }

    [Fact(DisplayName = "Catalogo: una stampa sparita da Scryfall non si elimina, ma non compare nelle ricerche finché non torna")]
    public async Task RemovedPrintingIsKept()
    {
        await using var app = new CatalogApp(postgres.Container);
        await app.ImportAsync();
        var client = app.CreateBrowser();
        await app.LoginAsync(client);
        var godzilla = app.Scryfall.Card("iko", "377", "en");
        app.Scryfall.Cards.Remove(godzilla);
        NextDay(app);

        Assert.Equal(1, (await app.ImportAsync())!.Removed);

        var printing = await PrintingAsync(app, "iko", "377", "en");
        Assert.Equal(app.Scryfall.UpdatedAt, printing.RemovedAt);
        Assert.Contains("Nessuna carta trovata", await SearchAsync("godzilla"));
        Assert.Contains("Nessuna carta trovata", await SearchAsync("iko 377"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/carte/stampa/{printing.Id}", Cancel)).StatusCode);

        app.Scryfall.Cards.Add(godzilla);
        NextDay(app);
        Assert.Equal(1, (await app.ImportAsync())!.Changed);
        Assert.Contains("Titanoth Rex", await SearchAsync("godzilla"));

        async Task<string> SearchAsync(string query) => await CatalogApp.ReadAsync(
            await client.GetAsync($"/carte/risultati?q={Uri.EscapeDataString(query)}", Cancel));
    }

    [Fact(DisplayName = "Catalogo: dopo un errore 429 Scryfall non viene contattato per almeno 30 secondi")]
    public async Task TooManyRequestsStopsForThirtySeconds()
    {
        await using var app = new CatalogApp(postgres.Container);
        app.Scryfall.Failure = HttpStatusCode.TooManyRequests;
        Assert.Contains("429", (await app.ImportAsync())!.Error);
        app.Scryfall.Failure = null;

        app.Clock.Offset += TimeSpan.FromSeconds(25);
        Assert.Equal(UpdateOutcome.Failed, (await app.ImportAsync())!.Outcome);
        Assert.Single(app.Scryfall.Requests);

        app.Clock.Offset += TimeSpan.FromSeconds(10);
        Assert.Equal(UpdateOutcome.Succeeded, (await app.ImportAsync())!.Outcome);
    }

    [Fact(DisplayName = "Catalogo: ogni richiesta a Scryfall dichiara l'app e il tipo di risposta accettato")]
    public async Task RequestsAreIdentified()
    {
        await using var app = new CatalogApp(postgres.Container);
        await app.ImportAsync();

        Assert.Equal(2, app.Scryfall.Requests.Count);
        Assert.All(app.Scryfall.Requests, request =>
        {
            Assert.Matches(@"^MagicCatalog/\d+\.\d+$", request.Headers.UserAgent.ToString());
            Assert.NotEmpty(request.Headers.Accept);
        });
    }

    [Fact(DisplayName = "Catalogo: all'avvio si importa da solo se manca o ha più di 24 ore, altrimenti no")]
    public async Task UpdatesAtStartupOnlyWhenOld()
    {
        await using var first = new CatalogApp(postgres.Container) { AutoUpdate = true };
        first.CreateBrowser();
        await WaitForUpdatesAsync(first, 1);

        await using var sameDay = new CatalogApp(postgres.Container) { AutoUpdate = true, DatabaseName = first.DatabaseName };
        sameDay.CreateBrowser();
        await Task.Delay(1000, Cancel);
        Assert.Empty(sameDay.Scryfall.Requests);

        await using var nextDay = new CatalogApp(postgres.Container) { AutoUpdate = true, DatabaseName = first.DatabaseName };
        nextDay.Clock.Offset = TimeSpan.FromHours(25);
        NextDay(nextDay);
        nextDay.CreateBrowser();
        await WaitForUpdatesAsync(nextDay, 2);
    }

    [Fact(DisplayName = "Catalogo: finché è vuoto la pagina dice che l'importazione è in corso, o perché non è riuscita")]
    public async Task EmptyCatalogIsExplained()
    {
        await using var app = new CatalogApp(postgres.Container);
        var client = app.CreateBrowser();
        await app.LoginAsync(client);

        var html = await CatalogApp.ReadAsync(await client.GetAsync("/carte?q=fulmine", Cancel));
        Assert.Contains("L'importazione del catalogo è in corso", html);
        Assert.DoesNotContain("Nessuna carta trovata", html);

        app.Scryfall.Failure = HttpStatusCode.InternalServerError;
        await app.ImportAsync();
        html = await CatalogApp.ReadAsync(await client.GetAsync("/carte", Cancel));
        Assert.Contains("L'importazione del catalogo non è riuscita: Scryfall ha risposto con l'errore 500.", html);
    }

    [Fact(DisplayName = "F1: una carta uscita in molte espansioni si sfoglia a pagine, senza perderne nessuna")]
    public async Task ManySetsArePaged()
    {
        await using var app = new CatalogApp(postgres.Container);
        var bolt = app.Scryfall.Card("m10", "146", "en");
        app.Scryfall.Cards.Clear();
        for (var set = 1; set <= 25; set++)
        {
            var copy = bolt.DeepClone().AsObject();
            copy["id"] = Guid.NewGuid().ToString();
            copy["set"] = $"t{set:00}";
            app.Scryfall.Cards.Add(copy);
        }

        await app.ImportAsync();
        var client = app.CreateBrowser();
        await app.LoginAsync(client);
        var address = $"/carte/{bolt["oracle_id"]}";

        var first = await CatalogApp.ReadAsync(await client.GetAsync(address, Cancel));
        var second = await CatalogApp.ReadAsync(await client.GetAsync(address + "?page=2", Cancel));

        Assert.Contains("Pagina 1 di 2", first);
        Assert.Contains($"href=\"{address}?page=2\"", first);
        Assert.Contains($"href=\"{address}?page=1\"", second);
        Assert.Equal(20, first.Split("<section").Length - 1);
        Assert.Equal(5, second.Split("<section").Length - 1);
        Assert.All(Enumerable.Range(1, 25), set => Assert.Contains($"T{set:00} n. 146</span>", first + second));
    }

    private static void NextDay(CatalogApp app) => app.Scryfall.UpdatedAt = app.Scryfall.UpdatedAt.AddDays(1);

    private static async Task WaitForUpdatesAsync(CatalogApp app, int count)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(30));
        while (await ReadAsync(app, database => database.CatalogUpdates.CountAsync(
            row => row.Outcome == UpdateOutcome.Succeeded, limit.Token)) < count)
        {
            await Task.Delay(100, limit.Token);
        }
    }

    private static Task<Printing> PrintingAsync(CatalogApp app, string set, string number, string language) =>
        ReadAsync(app, database => database.Printings.SingleAsync(row =>
            row.SetCode == set && row.CollectorNumber == number && row.Language == language, Cancel));

    private static async Task<T> ReadAsync<T>(CatalogApp app, Func<CatalogDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
    }
}
