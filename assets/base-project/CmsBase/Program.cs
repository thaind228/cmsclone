using CmsBase.Controllers.Common;
using CmsBase.DataAccess;
using CmsBase.Logging;
using CmsBase.Options;
using CmsBase.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration.Json;

var builder = WebApplication.CreateBuilder(args);
const string mountedSettingsPath = "/config/appsettings.json";
var settingsFile = new JsonConfigurationSource
{
    Path = OperatingSystem.IsLinux() && File.Exists(mountedSettingsPath)
        ? mountedSettingsPath
        : Path.Combine(builder.Environment.ContentRootPath, "app", "config", "appsettings.json"),
    ReloadOnChange = true
};
settingsFile.ResolveFileProvider();
// Keep environment-specific settings, environment variables, and CLI arguments above the base file.
builder.Configuration.Sources.Insert(0, settingsFile);
builder.UseCmsNLog();

const int uploadLimit = 500 * 1024 * 1024;
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = uploadLimit);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = uploadLimit);

builder.Services.Configure<StorageOptions>(builder.Configuration.GetSection("Storage"));
builder.Services.AddScoped<IStorageService, StorageService>();
builder.Services.AddSingleton(new CmsDataAccess(new DBHelper(
    builder.Configuration.GetConnectionString("CMS") ?? string.Empty, 450)));

builder.Services.AddHttpClient("CmsPortal", (services, client) =>
{
    var url = services.GetRequiredService<IConfiguration>()["Portal:BaseUrl"] ?? "https://localhost:44388/portal";
    client.BaseAddress = new Uri(url.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(10);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseCookies = false
});
builder.Services.AddMemoryCache();
builder.Services.AddScoped(services => new PortalAccess(
    services.GetRequiredService<IHttpClientFactory>().CreateClient("CmsPortal"),
    services.GetRequiredService<IConfiguration>(),
    services.GetRequiredService<ILogger<PortalAccess>>(),
    services.GetRequiredService<IMemoryCache>()));
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<PortalAccessFilter>();
    options.Filters.Add<PortalVisitFilter>();
});

var app = builder.Build();
var pathBase = builder.Configuration["Cms:PathBase"];
if (!string.IsNullOrWhiteSpace(pathBase))
    app.UsePathBase(pathBase);

app.UseExceptionHandler("/Home/Error");
app.UseStatusCodePagesWithReExecute("/Home/Error", "?statusCode={0}");
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

app.Run();
