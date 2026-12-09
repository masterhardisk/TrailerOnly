using System.Text.RegularExpressions;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Resolvers;
using MediaBrowser.Model.IO;

namespace Jellyfin.Plugin.TrailerOnly;

/// <summary>Creates standard Movie objects so ordinary Jellyfin movie queries include them.</summary>
public sealed partial class TrailerOnlyResolver(ILibraryManager libraryManager, IFileSystem fileSystem,
    Emby.Naming.Common.NamingOptions namingOptions) : ItemResolver<Movie>
{
    public override ResolverPriority Priority => ResolverPriority.Plugin;

    protected override Movie? Resolve(ItemResolveArgs args)
    {
        if (!args.IsDirectory || args.Parent is null || args.CollectionType != CollectionType.movies
            || args.IsPhysicalRoot || args.IsVf
            || Path.GetFileName(args.Path).Equals("trailers", StringComparison.OrdinalIgnoreCase))
            return null;

        var candidates = new TrailerFolder(fileSystem, namingOptions)
            .FindTrailers(args.Path, fileSystem.GetFileSystemEntries(args.Path),
                file => libraryManager.IgnoreFile(file, args.Parent));
        if (candidates.Count == 0) return null;

        // Keep the existing anchor when another trailer is added. No artificial media file is created.
        var anchor = candidates.FirstOrDefault(path => libraryManager.GetItemById(
            libraryManager.GetNewItemId(path, typeof(Movie))) is Movie movie
            && movie.ProviderIds.ContainsKey(TrailerFolder.ProviderKey)) ?? candidates[0];
        var folderName = Path.GetFileName(args.Path);
        var info = libraryManager.ParseName(ProviderIdPattern().Replace(folderName, "").Trim());
        var result = new Movie
        {
            Name = info.Name,
            ProductionYear = info.Year,
            Path = anchor,
            IsPlaceHolder = true,
            IsVirtualItem = true,
            // Lookup uses the movie's name, including when its anchor lives in trailers/.
            // Owned trailers are refreshed by TrailerMetadataProvider rather than mixed-folder rules.
            IsInMixedFolder = true,
        };
        result.ProviderIds[TrailerFolder.ProviderKey] = "1";
        foreach (Match match in ProviderIdPattern().Matches(folderName))
            result.ProviderIds[match.Groups[1].Value.Equals("tmdb", StringComparison.OrdinalIgnoreCase)
                ? "Tmdb" : "Imdb"] = match.Groups[2].Value;
        return result;
    }

    [GeneratedRegex(@"\[(tmdb|imdb)id[=-]([^\]]+)\]", RegexOptions.IgnoreCase)]
    private static partial Regex ProviderIdPattern();
}
