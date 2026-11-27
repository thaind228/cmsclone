namespace CmsBase.Models;

public sealed record CmsNavigationLink(string Name, string Path, bool IsCurrent);
public sealed record CmsNavigationGroup(string Name, IReadOnlyList<CmsNavigationLink> Links);
