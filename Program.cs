using System.Globalization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PantryWeb.Components;
using PantryWeb.Components.Account;
using PantryWeb.Data;
using PantryWeb.Services;

var builder = WebApplication.CreateBuilder(args);

// Polish culture across the app (dates, number formatting).
var polish = CultureInfo.GetCultureInfo("pl-PL");
CultureInfo.DefaultThreadCurrentCulture = polish;
CultureInfo.DefaultThreadCurrentUICulture = polish;

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        options.DetailedErrors = true;
    });

// SignalR configuration for reverse proxy (Tailscale) scenarios
builder.Services.AddSignalR(options =>
{
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(60);
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);
    options.MaximumReceiveMessageSize = 1024 * 1024; // 1 MB
    options.EnableDetailedErrors = builder.Environment.IsDevelopment();
});

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                       ?? "Data Source=Data/pantry.db;Cache=Shared";

builder.Services.AddDbContextFactory<ApplicationDbContext>(options => options.UseSqlite(connectionString));
// Identity needs a scoped context; create it from the factory so Blazor circuits
// never share a single long-lived DbContext.
builder.Services.AddScoped<ApplicationDbContext>(sp =>
    sp.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext());
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddSingleton<IEmailSender<ApplicationUser>, IdentityNoOpEmailSender>();

builder.Services.AddHttpClient("mealdb", client =>
{
    client.BaseAddress = new Uri("https://www.themealdb.com/api/json/v1/1/");
    client.Timeout = TimeSpan.FromSeconds(25);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("PantryWeb/1.0");
});

builder.Services.AddHttpClient("groq", client =>
{
    client.BaseAddress = new Uri("https://api.groq.com/openai/v1/");
    client.Timeout = TimeSpan.FromSeconds(45);
});

var keysPath = builder.Configuration["DataProtection:KeysPath"] ?? "App_Data/keys";
var keysDirectory = new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, keysPath));
Directory.CreateDirectory(keysDirectory.FullName);

builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(keysDirectory)
    .SetApplicationName("PantryWeb");

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IngredientMapper>();
builder.Services.AddSingleton<SettingsService>();
builder.Services.AddSingleton<CircuitErrorHandler>();
builder.Services.AddScoped<PantryService>();

// Register circuit handler
builder.Services.AddServerSideBlazor()
    .AddCircuitOptions(options => { options.DetailedErrors = true; });
builder.Services.AddScoped<ShoppingService>();
builder.Services.AddScoped<RecipeService>();
builder.Services.AddScoped<RecipeSearchService>();
builder.Services.AddScoped<RecipeShoppingService>();
builder.Services.AddScoped<GroqIngredientMatcher>();
builder.Services.AddScoped<BackupService>();
builder.Services.AddScoped<ToastService>();
builder.Services.AddScoped<DialogService>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // The app is only exposed through Tailscale Serve on the same host, so we
    // accept forwarded headers from the local reverse proxy.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.ForwardLimit = 2;
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();
    await using var db = await factory.CreateDbContextAsync();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

app.UseForwardedHeaders();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    await next();
});

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapAdditionalIdentityEndpoints();

app.MapGet("/api/backup", async (BackupService backup, CancellationToken cancellationToken) =>
{
    var bytes = await backup.ExportAsync(cancellationToken);
    return Results.File(
        bytes,
        "application/json",
        $"spizarnia-kopia-{DateTime.Now:yyyy-MM-dd-HHmm}.json");
}).RequireAuthorization();

app.MapGet("/health", (HttpContext context) => Results.Ok(new
{
    status = "ok",
    scheme = context.Request.Scheme,
    protoHeader = context.Request.Headers["X-Forwarded-Proto"].ToString(),
    forHeader = context.Request.Headers["X-Forwarded-For"].ToString(),
    remote = context.Connection.RemoteIpAddress?.ToString()
}));

app.Run();
