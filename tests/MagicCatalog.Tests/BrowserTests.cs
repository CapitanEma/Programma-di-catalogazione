using Microsoft.Playwright;

namespace MagicCatalog.Tests;

public class BrowserTests(PostgresFixture postgres)
{
    [Theory(DisplayName = "Browser: si entra e si esce da computer e da telefono, senza scorrimento orizzontale")]
    [InlineData(1280, 800)]
    [InlineData(360, 740)]
    public async Task LoginAndLogout(int width, int height)
    {
        await using var app = new CatalogApp(postgres.Container);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var page = await OpenAsync(app, browser, width, height);

        await page.GotoAsync("/");
        await AssertNoHorizontalScrollAsync(page);
        await LoginAsync(app, page);

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "La tua collezione" })).ToBeVisibleAsync();
        await AssertNoHorizontalScrollAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Esci" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accedi" })).ToBeVisibleAsync();
    }

    [Theory(DisplayName = "Browser: F1, si cerca mentre si scrive e si arriva alla stampa, da computer e da telefono")]
    [InlineData(1280, 800)]
    [InlineData(360, 740)]
    public async Task SearchToPrinting(int width, int height)
    {
        await using var app = new CatalogApp(postgres.Container);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var page = await OpenAsync(app, browser, width, height);
        await app.ImportAsync();
        await page.GotoAsync("/carte");
        await LoginAsync(app, page);

        await page.GetByRole(AriaRole.Searchbox).PressSequentiallyAsync("fulmine");
        await AssertNoHorizontalScrollAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "Lightning Bolt" }).ClickAsync();
        await AssertNoHorizontalScrollAsync(page);
        await Assertions.Expect(page.Locator("a.printing img").First).ToHaveJSPropertyAsync("naturalWidth", 1);

        await page.GetByLabel("Espansione").SelectOptionAsync("m10");
        await page.GetByRole(AriaRole.Button, new() { Name = "Mostra" }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = "Italiano" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Fulmine" })).ToBeVisibleAsync();
        await AssertNoHorizontalScrollAsync(page);

        // Tornando indietro si ritrovano la ricerca e i suoi risultati.
        await page.GoBackAsync();
        await page.GoBackAsync();
        await page.GoBackAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Searchbox)).ToHaveValueAsync("fulmine");
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Lightning Bolt" })).ToBeVisibleAsync();
    }

    [Fact(DisplayName = "Browser: un'immagine che non si scarica lascia il posto a nome, set e numero")]
    public async Task FailedImageShowsText()
    {
        await using var app = new CatalogApp(postgres.Container);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var page = await OpenAsync(app, browser, 360, 740);
        await app.ImportAsync();
        app.Scryfall.Failure = System.Net.HttpStatusCode.ServiceUnavailable;
        await page.GotoAsync("/carte?q=7ed 319★");
        await LoginAsync(app, page);

        await Assertions.Expect(page.GetByText("Static Orb, Seventh Edition, numero 319★")).ToBeVisibleAsync();
    }

    [Fact(DisplayName = "Browser: scrivendo in giapponese la ricerca parte solo a composizione finita")]
    public async Task WaitsForJapaneseComposition()
    {
        await using var app = new CatalogApp(postgres.Container);
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await LaunchAsync(playwright);
        var page = await OpenAsync(app, browser, 1280, 800);
        await app.ImportAsync();
        await page.GotoAsync("/carte");
        await LoginAsync(app, page);
        var searches = 0;
        page.Request += (_, request) => searches += request.Url.Contains("/risultati") ? 1 : 0;

        var input = page.GetByRole(AriaRole.Searchbox);
        await input.EvaluateAsync("""
            input => {
                input.value = "いなずま";
                input.dispatchEvent(new InputEvent("input", { isComposing: true }));
            }
            """);
        await page.WaitForTimeoutAsync(800);
        Assert.Equal(0, searches);

        await input.EvaluateAsync("""
            input => {
                input.value = "稲妻";
                input.dispatchEvent(new InputEvent("input", { isComposing: true }));
                input.dispatchEvent(new CompositionEvent("compositionend"));
            }
            """);
        await Assertions.Expect(page.GetByRole(AriaRole.Link, new() { Name = "Lightning Bolt" })).ToBeVisibleAsync();
        Assert.Equal(1, searches);
    }

    private static Task<IBrowser> LaunchAsync(IPlaywright playwright) => playwright.Chromium.LaunchAsync(new()
    {
        // Facoltativo: usa un Chromium già installato invece di quello scaricato da Playwright.
        ExecutablePath = Environment.GetEnvironmentVariable("CHROMIUM_PATH"),
    });

    private static Task<IPage> OpenAsync(CatalogApp app, IBrowser browser, int width, int height)
    {
        app.UseKestrel(0);
        app.StartServer();
        return browser.NewPageAsync(new()
        {
            BaseURL = app.ClientOptions.BaseAddress.ToString(),
            ViewportSize = new() { Width = width, Height = height },
        });
    }

    private static async Task LoginAsync(CatalogApp app, IPage page)
    {
        await page.GetByLabel("Nome utente").FillAsync(app.UserName);
        await page.GetByLabel("Password").FillAsync(app.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Accedi" }).ClickAsync();
    }

    private static async Task AssertNoHorizontalScrollAsync(IPage page) =>
        Assert.True(await page.EvaluateAsync<bool>(
            "document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
}
