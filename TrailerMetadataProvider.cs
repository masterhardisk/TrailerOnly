using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.IO;

namespace Jellyfin.Plugin.TrailerOnly;

/// <summary>Attaches native Trailer entries to the placeholder Movie; never writes media files.</summary>
public sealed class TrailerMetadataProvider(ILibraryManager libraryManager, IFileSystem fileSystem,
    Emby.Naming.Common.NamingOptions namingOptions) : ICustomMetadataProvider<Movie>, IHasItemChangeMonitor
{
    public string Name => "TrailerOnly";

    public bool HasChanged(BaseItem item, IDirectoryService directoryService)
    {
        if (item is not Movie movie || !IsCandidate(movie)) return false;
        // Upgrade entries created before virtual classification was introduced.
        if (!movie.IsVirtualItem || !movie.ProviderIds.ContainsKey(TrailerFolder.ProviderKey)) return true;
        var directory = TrailerFolder.GetMovieDirectory(movie.Path);
        var paths = new TrailerFolder(fileSystem, namingOptions).FindTrailers(directory,
            directoryService.GetFileSystemEntries(directory), file => libraryManager.IgnoreFile(file, item));
        var ids = paths.Select(path => libraryManager.GetNewItemId(path, typeof(Trailer))).ToHashSet();
        return !ids.SetEquals(TrailerAssociations.Read(movie, libraryManager))
            || paths.Any(path => directoryService.GetFile(path) is not { } file
                || file.LastWriteTimeUtc > movie.DateLastRefreshed);
    }

    private bool IsCandidate(Movie movie) => movie.IsPlaceHolder
        && (movie.ProviderIds.ContainsKey(TrailerFolder.ProviderKey)
            || new TrailerFolder(fileSystem, namingOptions).IsTrailerPath(movie.Path));

    public async Task<ItemUpdateType> FetchAsync(Movie item, MetadataRefreshOptions options,
        CancellationToken cancellationToken)
    {
        if (!IsCandidate(item)) return ItemUpdateType.None;

        var hasMarker = item.ProviderIds.ContainsKey(TrailerFolder.ProviderKey);
        var directory = TrailerFolder.GetMovieDirectory(item.Path);
        var children = options.DirectoryService.GetFileSystemEntries(directory);
        var paths = new TrailerFolder(fileSystem, namingOptions).FindTrailers(directory, children,
            file => libraryManager.IgnoreFile(file, item));
        // Metadata replacement can discard custom provider IDs. Recover only
        // a placeholder anchored to a trailer in a folder with no full movie.
        if (!hasMarker && !paths.Contains(item.Path, StringComparer.Ordinal)) return ItemUpdateType.None;
        var classificationChange = item.IsVirtualItem && hasMarker
            ? ItemUpdateType.None : ItemUpdateType.MetadataImport;
        item.IsVirtualItem = true;
        item.ProviderIds[TrailerFolder.ProviderKey] = "1";
        if (paths.Count == 0) return classificationChange; // Full movie arrival belongs to the normal scanner.

        var previousIds = TrailerAssociations.Read(item, libraryManager);
        // A directory owner lets Jellyfin apply its normal suffix and trailers/ discovery rules.
        var owner = new Folder { Id = item.Id, Path = directory, Name = item.Name };
        var extras = libraryManager.FindExtras(owner, children, options.DirectoryService)
            .Where(extra => paths.Contains(extra.Path, StringComparer.Ordinal))
            .OrderBy(extra => extra.Path, StringComparer.Ordinal).ToArray();
        foreach (var extra in extras)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Newer Jellyfin versions resolve extras without assigning their owner.
            extra.OwnerId = item.Id;
            extra.ParentId = Guid.Empty;
            await extra.RefreshMetadata(new MetadataRefreshOptions(options) { ForceSave = true },
                cancellationToken).ConfigureAwait(false);
        }
        var ids = extras.Select(extra => extra.Id).ToArray();
        if (previousIds.SequenceEqual(ids)) return classificationChange;
        foreach (var removed in previousIds.Except(ids))
        {
            var extra = libraryManager.GetItemById(removed);
            if (extra?.OwnerId == item.Id)
                libraryManager.DeleteItem(extra, new DeleteOptions { DeleteFileLocation = false });
        }
        TrailerAssociations.Save(item, ids);
        return ItemUpdateType.MetadataImport;
    }
}
