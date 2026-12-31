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
        app.UseKestrel(0);
        app.StartServer();
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new()
        {
            // Facoltativo: usa un Chromium già installato invece di quello scaricato da Playwright.
            ExecutablePath = Environment.GetEnvironmentVariable("CHROMIUM_PATH"),
        });
        var page = await browser.NewPageAsync(new()
        {
            BaseURL = app.ClientOptions.BaseAddress.ToString(),
            ViewportSize = new() { Width = width, Height = height },
        });

        await page.GotoAsync("/");
        await AssertNoHorizontalScrollAsync(page);
        await page.GetByLabel("Nome utente").FillAsync(app.UserName);
        await page.GetByLabel("Password").FillAsync(app.Password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Accedi" }).ClickAsync();

        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "La tua collezione" })).ToBeVisibleAsync();
        await AssertNoHorizontalScrollAsync(page);

        await page.GetByRole(AriaRole.Button, new() { Name = "Esci" }).ClickAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new() { Name = "Accedi" })).ToBeVisibleAsync();
    }

    private static async Task AssertNoHorizontalScrollAsync(IPage page) =>
        Assert.True(await page.EvaluateAsync<bool>(
            "document.documentElement.scrollWidth <= document.documentElement.clientWidth"));
}
