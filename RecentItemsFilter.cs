using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Jellyfin.Plugin.TrailerOnly;

/// <summary>Keep metadata-only entries out of native latest-media responses for every client.</summary>
public sealed class RecentItemsFilter(ILibraryManager library, LibraryAvailability availability) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();
        if (context.ActionDescriptor is not ControllerActionDescriptor action
            || action.ControllerTypeInfo.FullName != "Jellyfin.Api.Controllers.UserLibraryController"
            || action.MethodInfo.Name is not ("GetLatestMedia" or "GetLatestMediaLegacy")
            || executed.Canceled || executed.Exception is not null
            || executed.Result is not ObjectResult { Value: IEnumerable<BaseItemDto> items } result)
            return;

        result.Value = items.Where(dto => dto.Type is not (BaseItemKind.Movie or BaseItemKind.Series
                or BaseItemKind.Season or BaseItemKind.Episode or BaseItemKind.Trailer or BaseItemKind.Video)
            || (library.GetItemById(dto.Id) is { } item && availability.IsAvailable(item))).ToArray();
    }
}
