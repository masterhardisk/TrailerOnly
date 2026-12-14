using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.IO;

namespace Jellyfin.Plugin.TrailerOnly;

/// <summary>Availability is based on playable library videos, never on a trailer count.</summary>
public sealed class LibraryAvailability(ILibraryManager library, IFileSystem fileSystem,
    Emby.Naming.Common.NamingOptions namingOptions)
{
    private readonly TrailerFolder trailers = new(fileSystem, namingOptions);

    public bool IsAvailable(BaseItem item) => item switch
    {
        Video video => !video.IsPlaceHolder && !video.IsVirtualItem && video.ExtraType is null
            && !string.IsNullOrWhiteSpace(video.Path) && !trailers.IsTrailerPath(video.Path),
        Series or Season => HasAvailableEpisodes(item.Id),
        _ => true,
    };

    private bool HasAvailableEpisodes(Guid parentId)
    {
        const int pageSize = 32;
        for (var offset = 0; ; offset += pageSize)
        {
            var episodes = library.GetItemList(new InternalItemsQuery
            {
                ParentId = parentId, Recursive = true,
                IncludeItemTypes = [BaseItemKind.Episode], IsVirtualItem = false, IsPlaceHolder = false,
                StartIndex = offset, Limit = pageSize, EnableTotalRecordCount = false,
            });
            if (episodes.OfType<Episode>().Any(episode => IsAvailable(episode))) return true;
            if (episodes.Count < pageSize) return false;
        }
    }
}
