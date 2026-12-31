using MagicCatalog.Web.Catalog;
using MagicCatalog.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<CatalogDbContext>(options =>
    options.UseNpgsql(DatabaseSettings.BuildConnectionString(builder.Configuration)));

builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

builder.Services
    .AddIdentityCore<IdentityUser>(options =>
    {
        // Conta la lunghezza, non la presenza di simboli e maiuscole.
        options.Password.RequiredLength = 12;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddErrorDescriber<ItalianIdentityErrorDescriber>()
    .AddEntityFrameworkStores<CatalogDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

// I cookie seguono lo schema della richiesta: nell'MVP l'app usa HTTP.
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();

// Dopo un cambio di password le sessioni già aperte scadono entro un minuto.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

// Il login è richiesto ovunque: le eccezioni si dichiarano con [AllowAnonymous].
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

var dataProtection = builder.Services.AddDataProtection().SetApplicationName("MagicCatalog");
if (builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

builder.Services.AddScoped<StartupInitializer>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpClient(ScryfallClient.HttpClientName, ScryfallClient.Configure)
    // Un reindirizzamento potrebbe portare fuori da Scryfall.
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<ScryfallClient>();
builder.Services.AddScoped<CatalogImporter>();
builder.Services.AddScoped<CatalogSearch>();
builder.Services.AddScoped<ImageStore>();
if (builder.Configuration.GetValue("Catalog:AutoUpdate", true))
{
    builder.Services.AddHostedService<CatalogUpdateService>();
}

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<StartupInitializer>().RunAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/errore/500");
}

app.UseStatusCodePagesWithReExecute("/errore/{0}");
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Stili e pagina di errore saltano l'autenticazione, che legge il database: devono funzionare anche se è fermo.
app.MapStaticAssets().ShortCircuit();
app.MapControllerRoute("error", "errore/{code:int}", new { controller = "Error", action = "Index" })
    .ShortCircuit();

app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
