using System.Net;
using System.Net.Http.Json;

namespace CmsBase.Services;

public sealed class PortalAccess(HttpClient client, IConfiguration configuration) : IDisposable
{
    public const string CookieName = "cms_vtc_token";
    public string PortalUrl => client.BaseAddress!.AbsoluteUri;
    public string LoginUrl => new Uri(client.BaseAddress!, "dang-nhap").AbsoluteUri;
    public string? CmsCode => configuration["Cms:Code"]?.Trim();
    public PortalUser? User { get; private set; }
    public PortalApplication? Application { get; private set; }

    public async Task<bool> AuthenticateAsync(string token, CancellationToken cancellationToken)
    {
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

        return true;
    }

    public Task<PortalMenuAccess?> CheckMenuAsync(string token, int menuId, CancellationToken cancellationToken) =>
        PostAsync<PortalMenuAccess>("check-menu", new { token, menuId }, cancellationToken);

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
