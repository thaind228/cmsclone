using System.Text.Json;
using CmsBase.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CmsBase.Controllers.Common;

public sealed class PortalAccessFilter(PortalAccess portal, ILogger<PortalAccessFilter> logger)
    : IAsyncAuthorizationFilter
{
    public static readonly object ApplicationAccessDenied = new();

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            return;

        var request = context.HttpContext.Request;
        var token = request.Cookies[PortalAccess.CookieName];
        var cancellationToken = request.HttpContext.RequestAborted;
        try
        {
            if (string.IsNullOrWhiteSpace(token) || !await portal.AuthenticateAsync(token, cancellationToken))
            {
                context.Result = RequireLogin(request);
                return;
            }

            var application = portal.Application;
            if (application is null)
            {
                context.HttpContext.Items[ApplicationAccessDenied] = true;
                context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
                return;
            }

            foreach (var requirements in context.Filters.OfType<PortalMenuAttribute>()
                .GroupBy(requirement => requirement.Code, StringComparer.OrdinalIgnoreCase))
            {
                var menu = application.Menus.FirstOrDefault(item => item.CanView &&
                    string.Equals(item.Code, requirements.Key, StringComparison.OrdinalIgnoreCase));
                if (menu is null)
                {
                    context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
                    return;
                }

                var access = await portal.CheckMenuAsync(token, menu.Id, cancellationToken);
                if (access is null)
                {
                    context.Result = RequireLogin(request);
                    return;
                }

                if (!string.Equals(access.CmsCode, application.Code, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(access.MenuCode, menu.Code, StringComparison.OrdinalIgnoreCase) ||
                    requirements.Any(requirement => !requirement.Allows(access)))
                {
                    context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
                    return;
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is OperationCanceledException && !request.HttpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogWarning("Could not verify CMS access with Portal.");
            context.Result = new StatusCodeResult(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private IActionResult RequireLogin(HttpRequest request) =>
        HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)
            ? new RedirectResult(portal.LoginUrl)
            : new UnauthorizedResult();
}

public enum PortalPermission { View, Edit, Delete }

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class PortalMenuAttribute(string code, PortalPermission permission = PortalPermission.View)
    : Attribute, IFilterMetadata
{
    public string Code { get; } = code;

    public bool Allows(PortalMenuAccess access) => access.Allowed && access.CanView &&
        permission switch
        {
            PortalPermission.View => true,
            PortalPermission.Edit => access.CanEdit,
            PortalPermission.Delete => access.CanDelete,
            _ => false
        };
}
