using System.Net;
using System.Text.RegularExpressions;
using MagicCatalog.Web.Catalog;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace MagicCatalog.Tests;

/// <summary>L'app vera, collegata a un database nuovo del container indicato e a uno Scryfall finto.</summary>
public sealed partial class CatalogApp(PostgreSqlContainer postgres) : WebApplicationFactory<Program>
{
    public string DatabaseName { get; init; } = "test_" + Guid.NewGuid().ToString("N");
    public string UserName { get; init; } = "utente";
    public string Password { get; init; } = "password di prova";
    public string? KeysPath { get; init; }

    /// <summary>Zero: ogni richiesta ricontrolla l'utente nel database, senza aspettare un minuto.</summary>
    public TimeSpan SessionCheckInterval { get; init; } = TimeSpan.Zero;

    /// <summary>Spento nei test: il catalogo si importa quando serve, con <see cref="ImportAsync"/>.</summary>
    public bool AutoUpdate { get; init; }

    public FakeScryfall Scryfall { get; init; } = new();
    public TestClock Clock { get; } = new();
    public DirectoryInfo Images { get; } = Directory.CreateTempSubdirectory("magic-images-");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var connection = new NpgsqlConnectionStringBuilder(postgres.GetConnectionString());
        builder.UseEnvironment("Production");
        // Fuori dallo sviluppo i file compressi, che il browser chiede, esistono solo nell'app pubblicata.
        builder.UseStaticWebAssets();
        builder.UseSetting("Database:Host", connection.Host);
        builder.UseSetting("Database:Port", connection.Port.ToString());
        builder.UseSetting("Database:Name", DatabaseName);
        builder.UseSetting("Database:Username", connection.Username);
        builder.UseSetting("Database:Password", connection.Password);
        builder.UseSetting("Login:Username", UserName);
        builder.UseSetting("Login:Password", Password);
        builder.UseSetting("DataProtection:KeysPath", KeysPath);
        builder.UseSetting("Catalog:AutoUpdate", AutoUpdate.ToString());
        builder.UseSetting("Images:Path", Images.FullName);
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddHttpClient(ScryfallClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Scryfall);
        });
        builder.ConfigureServices(services => services.Configure<SecurityStampValidatorOptions>(
            options => options.ValidationInterval = SessionCheckInterval));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        Images.Delete(recursive: true);
    }

    public async Task<CatalogUpdate?> ImportAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CatalogImporter>().RunAsync(CancellationToken.None);
    }

    public HttpClient CreateBrowser() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public static async Task<HttpResponseMessage> LoginAsync(
        HttpClient client, string userName, string password, string? returnUrl = null)
    {
        var page = await ReadAsync(await client.GetAsync("/Account/Login"));
        return await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserName"] = userName,
            ["Password"] = password,
            ["ReturnUrl"] = returnUrl ?? "",
            ["__RequestVerificationToken"] = TokenPattern().Match(page).Groups[1].Value,
        }));
    }

    public Task<HttpResponseMessage> LoginAsync(HttpClient client, string? returnUrl = null) =>
        LoginAsync(client, UserName, Password, returnUrl);

    /// <summary>Testo della pagina, con gli accenti e gli apostrofi già decodificati.</summary>
    public static async Task<string> ReadAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenPattern();
}
