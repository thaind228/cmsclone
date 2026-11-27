using CmsBase.Models;
using CmsBase.Services;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace CmsBase.ViewComponents;

public sealed class VerticalMenuViewComponent(PortalAccess portal) : ViewComponent
{
    public IViewComponentResult Invoke(bool overview)
    {
        var menus = portal.Application?.Menus.Where(menu => menu.CanView).ToArray() ?? [];
        var byId = menus.ToDictionary(menu => menu.Id);
        var currentPath = UriHelper.BuildRelative(Request.PathBase, Request.Path);
        var groups = menus.Where(menu => menu.Path is not null && Url.IsLocalUrl(menu.Path))
            .GroupBy(menu => FindGroup(menu, byId))
            .Select(group => new CmsNavigationGroup(group.Key, group.Select(menu =>
                new CmsNavigationLink(menu.Name, menu.Path!,
                    string.Equals(currentPath, menu.Path, StringComparison.OrdinalIgnoreCase))).ToArray()))
            .ToArray();

        return View(overview ? "Overview" : "Default", groups);
    }

    private static string FindGroup(PortalMenu menu, IReadOnlyDictionary<int, PortalMenu> byId)
    {
        var visited = new HashSet<int> { menu.Id };
        var group = "Nghiệp vụ";
        while (menu.ParentId is int parentId && visited.Add(parentId) && byId.TryGetValue(parentId, out var parent))
        {
            group = parent.Name;
            menu = parent;
        }

        return group;
    }
}
