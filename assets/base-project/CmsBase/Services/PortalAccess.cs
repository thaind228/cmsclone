using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace CmsBase.Services;

public sealed class PortalAccess(HttpClient client, IConfiguration configuration, ILogger<PortalAccess> logger,
    IMemoryCache visitCache) : IDisposable
{
    private const string VisitAction = "cms.enter";
    private static readonly object VisitCacheLock = new();
    private string? activityToken;

    public const string CookieName = "cms_vtc_token";
    public string PortalUrl => client.BaseAddress!.AbsoluteUri;
    public string LoginUrl => new Uri(client.BaseAddress!, "dang-nhap").AbsoluteUri;
    public string? CmsCode => configuration["Cms:Code"]?.Trim();
    public PortalUser? User { get; private set; }
    public PortalApplication? Application { get; private set; }

    public async Task<bool> AuthenticateAsync(string token, CancellationToken cancellationToken)
    {
        activityToken = null;
        Application = null;
        User = await PostAsync<PortalUser>("user", new { token }, cancellationToken);
        if (User is null)
            return false;

        if (!string.IsNullOrEmpty(CmsCode))
        {
            var apps = await PostAsync<PortalApplication[]>("menus", new { token, cmsCode = CmsCode }, cancellationToken);
            if (apps is null)
                return false;

            Application = apps.FirstOrDefault(app => string.Equals(app.Code, CmsCode, StringComparison.OrdinalIgnoreCase));
        }

        activityToken = token;
        return true;
    }

    public Task<PortalMenuAccess?> CheckMenuAsync(string token, int menuId, CancellationToken cancellationToken) =>
        PostAsync<PortalMenuAccess>("check-menu", new { token, menuId }, cancellationToken);

    public async Task LogActivityAsync(string action, bool succeeded, string? menuCode = null)
    {
        if (Application is not { } application || activityToken is not { } token)
            return;

        var menu = application.Menus.FirstOrDefault(item =>
            item.CanView && string.Equals(item.Code, menuCode, StringComparison.OrdinalIgnoreCase));
        if (menuCode is not null && menu is null)
        {
            logger.LogWarning("Could not resolve Portal menu {MenuCode} for activity {Action}.", menuCode, action);
            return;
        }

        await SendActivityAsync(token, application.Code, menu?.Id, action, succeeded, Guid.NewGuid());
    }

    public async Task LogVisitAsync()
    {
        if (Application is not { } application || activityToken is not { } token)
            return;

        // Keep the same event ID across CMS processes without retaining the JWT in the cache.
        var input = Encoding.UTF8.GetBytes($"{VisitAction}:{application.Code.ToLowerInvariant()}:{token}");
        var eventId = new Guid(SHA256.HashData(input).AsSpan(0, 16));
        lock (VisitCacheLock)
        {
            if (visitCache.TryGetValue(eventId, out _))
                return;

            visitCache.Set(eventId, true, TimeSpan.FromMinutes(1));
        }

        var recorded = false;
        try
        {
            recorded = await SendActivityAsync(token, application.Code, null, VisitAction, true, eventId);
        }
        finally
        {
            lock (VisitCacheLock)
            {
                if (recorded)
                    visitCache.Set(eventId, true, TimeSpan.FromHours(24));
                else
                    visitCache.Remove(eventId);
            }
        }
    }

    private async Task<bool> SendActivityAsync(string token, string cmsCode, int? menuId, string action,
        bool succeeded, Guid eventId)
    {
        // The action has finished, so a client disconnect should not cancel this audit request.
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            using var response = await client.PostAsJsonAsync("api/access/log", new
            {
                token,
                cmsCode,
                menuId,
                action,
                succeeded,
                occurredAt = DateTimeOffset.UtcNow,
                eventId
            }, timeout.Token);


            if (response.IsSuccessStatusCode ||
                (action == VisitAction && response.StatusCode == HttpStatusCode.Conflict))
                return true;

            logger.LogWarning("Portal rejected activity {Action} ({EventId}) with status {StatusCode}.",
                action, eventId, (int)response.StatusCode);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            logger.LogWarning("Could not send activity {Action} ({EventId}) to Portal.", action, eventId);
        }

        return false;
    }

    public async Task LogoutAsync(string token, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync("api/access/logout", new { token }, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            response.EnsureSuccessStatusCode();
    }

    public void Dispose() => client.Dispose();

    private async Task<T?> PostAsync<T>(string action, object body, CancellationToken cancellationToken) where T : class
    {
        using var response = await client.PostAsJsonAsync($"api/access/{action}", body, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken)
            ?? throw new System.Text.Json.JsonException("Portal returned an empty response.");
    }
}

public sealed record PortalUser(int Id, string UserName, string DisplayName, string? Email, bool IsAdmin);
public sealed record PortalApplication(string Code, string Name, IReadOnlyList<PortalMenu> Menus);
public sealed record PortalMenu(int Id, string Code, string Name, string? Path, int? ParentId,
    bool CanView, bool CanEdit, bool CanDelete);

public sealed record PortalMenuAccess(bool Allowed, string? CmsCode, string? MenuCode,
    bool CanView, bool CanEdit, bool CanDelete);
