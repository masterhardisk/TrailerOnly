using Jellyfin.Data.Enums;
using System.Reflection;
using Jellyfin.Plugin.TrailerOnly;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Dto;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Moq;
using Xunit;

public sealed class RecentItemsFilterTests
{
    [Theory]
    [InlineData("GetLatestMedia", true)]
    [InlineData("GetLatestMediaLegacy", true)]
    [InlineData("GetItem", false)]
    public async Task FiltersBothNativeLatestRoutesAndPreservesOrdinaryDetails(string method, bool filtered)
    {
        var placeholder = new Movie { Id = Guid.NewGuid(), Path = "/movies/Film/Film-trailer.mkv", IsPlaceHolder = true };
        var movie = new Movie { Id = Guid.NewGuid(), Path = "/movies/Full/Full.mkv" };
        var library = new Mock<ILibraryManager>(MockBehavior.Strict);
        library.Setup(x => x.GetItemById(placeholder.Id)).Returns(placeholder);
        library.Setup(x => x.GetItemById(movie.Id)).Returns(movie);
        var musicId = Guid.NewGuid();
        var items = new[] { new BaseItemDto { Id = placeholder.Id, Type = BaseItemKind.Movie },
            new BaseItemDto { Id = movie.Id, Type = BaseItemKind.Movie },
            new BaseItemDto { Id = musicId, Type = BaseItemKind.Audio } };
        var action = new ControllerActionDescriptor
        {
            ControllerTypeInfo = typeof(Jellyfin.Api.Controllers.UserLibraryController).GetTypeInfo(),
            MethodInfo = typeof(Jellyfin.Api.Controllers.UserLibraryController).GetMethod(method)!,
        };
        var context = new ActionContext(new DefaultHttpContext(), new RouteData(), action);
        var executing = new ActionExecutingContext(context, [], new Dictionary<string, object?>(), new object());
        var result = new OkObjectResult(items);
        var executed = new ActionExecutedContext(context, [], new object()) { Result = result };
        var calls = 0;
        await new RecentItemsFilter(library.Object, LibraryAvailabilityTests.Policy(library.Object))
            .OnActionExecutionAsync(executing, () => { calls++; return Task.FromResult(executed); });
        Assert.Equal(1, calls);
        var actual = Assert.IsAssignableFrom<IEnumerable<BaseItemDto>>(result.Value);
        Assert.Equal(filtered ? new[] { movie.Id, musicId } : new[] { placeholder.Id, movie.Id, musicId }, actual.Select(x => x.Id));
        Assert.False(placeholder.IsVirtualItem); // Filtering does not rewrite user metadata.
    }
}
