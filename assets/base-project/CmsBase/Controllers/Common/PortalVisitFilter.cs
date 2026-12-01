using CmsBase.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CmsBase.Controllers.Common;

public sealed class PortalVisitFilter(PortalAccess portal) : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var result = await next();
        if (context.Result is ViewResult && HttpMethods.IsGet(context.HttpContext.Request.Method) &&
            !context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any() &&
            !result.Canceled && result.Exception is null &&
            context.HttpContext.Response.StatusCode == StatusCodes.Status200OK)
        {
            await portal.LogVisitAsync();
        }
    }
}
