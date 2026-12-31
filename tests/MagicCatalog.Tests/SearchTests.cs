using System.Net;
using System.Text.RegularExpressions;

namespace MagicCatalog.Tests;

/// <summary>Un'app con il campione già importato e l'accesso già fatto, condivisa dai test che leggono soltanto.</summary>
public sealed class ImportedCatalog(PostgresFixture postgres) : IAsyncLifetime
{
    public CatalogApp App { get; } = new(postgres.Container);
    public HttpClient Client { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await App.ImportAsync();
        Client = App.CreateBrowser();
        await App.LoginAsync(Client);
    }

    public ValueTask DisposeAsync() => App.DisposeAsync();
}

public partial class SearchTests(ImportedCatalog catalog) : IClassFixture<ImportedCatalog>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "F1: una carta si trova con il nome italiano, inglese o giapponese")]
    [InlineData("fulmine", "Lightning Bolt")]
    [InlineData("LIGHTNING bolt", "Lightning Bolt")]
    [InlineData("bolt light", "Lightning Bolt")]
    [InlineData("稲妻", "Lightning Bolt")]
    [InlineData("稲", "Lightning Bolt")]
    [InlineData("タルモ", "Tarmogoyf")]
    [InlineData("insetto aberrante", "Delver of Secrets // Insectile Aberration")]
    [InlineData("godzilla", "Titanoth Rex")]
    public async Task FindsByName(string query, string expected)
    {
        var html = await GetAsync($"/carte?q={Uri.EscapeDataString(query)}");

        Assert.Contains($"<span class=\"fw-semibold\">{expected}</span>", html);
    }

    [Theory(DisplayName = "F1: una stampa si trova con set e numero, anche come sono scritti sulla carta")]
    [InlineData("m10 146", 3)]
    [InlineData("146 M10", 3)]
    [InlineData("M10 #0146/249", 3)]
    [InlineData("ｍ１０　１４６", 3)]
    [InlineData("7ed 319", 3)]
    [InlineData("7ed 319★", 1)]
    [InlineData("plst fut-153", 1)]
    [InlineData("m10 14", 0)]
    [InlineData("prm 72886", 0)]
    public async Task FindsBySetAndNumber(string query, int expected)
    {
        var html = await GetAsync($"/carte?q={Uri.EscapeDataString(query)}");

        Assert.Equal(expected, TilePattern().Count(html));
    }

    [Fact(DisplayName = "F1: dalla ricerca si arriva alle stampe esistenti, con immagine, set, numero e lingua")]
    public async Task ShowsExistingPrintings()
    {
        var results = await GetAsync("/carte?q=fulmine");
        var card = await GetAsync(CardPattern().Match(results).Groups[1].Value);

        // 10 stampe di Lightning Bolt nel campione: solo quella giapponese di 4bb è senza immagine.
        Assert.Equal(10, TilePattern().Count(card));
        Assert.Equal(9, ImagePattern().Count(card));
        Assert.Contains("Magic 2010 (M10), 2009", card);
        var italian = card[card.IndexOf(Printing("m10", "146", "it"), StringComparison.Ordinal)..];
        italian = italian[..italian.IndexOf("</a>", StringComparison.Ordinal)];
        Assert.Contains("Fulmine", italian);
        Assert.Contains("M10 n. 146", italian);
        Assert.Contains("Italiano", italian);

        var onlyM10 = await GetAsync(CardPattern().Match(results).Groups[1].Value + "?set=m10");
        Assert.Equal(3, TilePattern().Count(onlyM10));
    }

    [Fact(DisplayName = "F1: una stampa giapponese si trova con il nome inglese, che compare accanto a quello giapponese")]
    public async Task JapanesePrintingShowsEnglishName()
    {
        Assert.Contains("稲妻", await GetAsync("/carte?q=lightning%20bolt"));

        var html = await GetAsync($"/carte/stampa/{Printing("m10", "146", "ja")}");

        Assert.Contains("稲妻", html);
        Assert.Contains("Lightning Bolt", html);
        Assert.Contains("Giapponese", html);
    }

    [Fact(DisplayName = "Immagini: al posto di un segnaposto c'è l'immagine inglese, segnalata, oppure nome, set e numero")]
    public async Task PlaceholderUsesTheEnglishImage()
    {
        var italian = await GetAsync($"/carte/stampa/{Printing("3ed", "162", "it")}");
        Assert.Contains($"/immagini/{Printing("3ed", "162", "en")}/0/Normal", italian);
        Assert.Contains("Immagine della stampa inglese", italian);

        var withoutEnglish = await GetAsync($"/carte/stampa/{Printing("4bb", "208", "ja")}");
        Assert.DoesNotContain("<img", withoutEnglish);
        Assert.Contains("numero 208</span>", withoutEnglish);

        var twoFaces = await GetAsync($"/carte/stampa/{Printing("isd", "51", "ja")}");
        Assert.Equal(2, ImagePattern().Count(twoFaces));
        Assert.DoesNotContain("Immagine della stampa inglese", twoFaces);
    }

    [Theory(DisplayName = "F1: ricerche vuote, sconosciute o con simboli non danno errore")]
    [InlineData("", "Catalogo Scryfall aggiornato il")]
    [InlineData("%", "Nessuna carta trovata per \"%\"")]
    [InlineData("_ \\", "Nessuna carta trovata")]
    [InlineData("m10\0 146\0", "Stampe con questo set e numero")]
    [InlineData("<script>", "Nessuna carta trovata")]
    public async Task OddQueriesAreSafe(string query, string expected)
    {
        var response = await catalog.Client.GetAsync($"/carte?q={Uri.EscapeDataString(query)}", Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("<script>", await response.Content.ReadAsStringAsync(Cancel));
        Assert.Contains(expected, await CatalogApp.ReadAsync(response));
    }

    [Fact(DisplayName = "F1: una ricerca troppo lunga si accorcia senza spezzare un'emoji")]
    public async Task LongQueryIsShortened() =>
        Assert.Contains("Nessuna carta trovata", await GetAsync($"/carte?q={new string('x', 149)}{Uri.EscapeDataString("😀")}"));

    [Theory(DisplayName = "F1: una carta o una stampa inesistente dà \"Pagina non trovata\"")]
    [InlineData("/carte/00000000-0000-0000-0000-000000000001")]
    [InlineData("/carte/stampa/00000000-0000-0000-0000-000000000001")]
    public async Task UnknownCardIsNotFound(string path) =>
        Assert.Equal(HttpStatusCode.NotFound, (await catalog.Client.GetAsync(path, Cancel)).StatusCode);

    [Theory(DisplayName = "Accesso: ricerca e immagini richiedono il login")]
    [InlineData("/carte")]
    [InlineData("/immagini/00000000-0000-0000-0000-000000000001/0/Small")]
    public async Task RequiresLogin(string path) => Assert.Equal(HttpStatusCode.Redirect,
        (await catalog.App.CreateBrowser().GetAsync(path, Cancel)).StatusCode);

    private string Printing(string set, string number, string language) =>
        (string)catalog.App.Scryfall.Card(set, number, language)["id"]!;

    private async Task<string> GetAsync(string path)
    {
        var response = await catalog.Client.GetAsync(path, Cancel);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await CatalogApp.ReadAsync(response);
    }

    [GeneratedRegex("<a class=\"printing\"")]
    private static partial Regex TilePattern();

    [GeneratedRegex("<img ")]
    private static partial Regex ImagePattern();

    [GeneratedRegex("href=\"(/carte/[0-9a-f-]{36})\"")]
    private static partial Regex CardPattern();
}
