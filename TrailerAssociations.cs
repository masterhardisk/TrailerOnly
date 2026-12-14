using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.TrailerOnly;

/// <summary>Isolates the owned-extras storage change introduced after Jellyfin 10.11.</summary>
internal static class TrailerAssociations
{
    public static Guid[] Read(BaseItem item, ILibraryManager library)
    {
#if JELLYFIN_12
        return library.GetItemList(new InternalItemsQuery
        {
            OwnerIds = [item.Id], ExtraTypes = [ExtraType.Trailer], EnableTotalRecordCount = false,
        }).Select(extra => extra.Id).ToArray();
#else
        return item.ExtraIds;
#endif
    }

    public static void Save(BaseItem item, Guid[] ids)
    {
#if !JELLYFIN_12
        item.ExtraIds = ids;
#endif
        // Jellyfin 12 persists each extra's OwnerId instead of an ExtraIds array.
    }
}
