using Emby.Naming.Common;
using Emby.Naming.Video;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;

namespace Jellyfin.Plugin.TrailerOnly;

/// <summary>Conservative, read-only detection using Jellyfin's own video naming rules.</summary>
public sealed class TrailerFolder(IFileSystem fileSystem, NamingOptions namingOptions)
{
    public const string ProviderKey = "TrailerOnly";

    public bool IsTrailerPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var parent = Path.GetDirectoryName(path);
        return (string.Equals(Path.GetFileName(parent), "trailers", StringComparison.OrdinalIgnoreCase)
                && VideoResolver.IsVideoFile(path, namingOptions))
            || VideoResolver.ResolveFile(path, namingOptions, parent)?.ExtraType == ExtraType.Trailer;
    }

    public static string GetMovieDirectory(string trailerPath)
    {
        var parent = Path.GetDirectoryName(trailerPath)!;
        return string.Equals(Path.GetFileName(parent), "trailers", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(parent)!
            : parent;
    }

    public IReadOnlyList<string> FindTrailers(string directory, IEnumerable<FileSystemMetadata> children,
        Func<FileSystemMetadata, bool>? isIgnored = null)
    {
        var trailers = new List<string>();
        foreach (var child in children)
        {
            if (child.IsDirectory)
            {
                // Do not mistake a collection, disc or nested movie folder for one movie.
                if (child.Name.Equals("trailers", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var file in fileSystem.GetFiles(child.FullName, null, false, false))
                    {
                        if (VideoResolver.IsVideoFile(file.FullName, namingOptions) && file.Length > 0
                            && !(isIgnored?.Invoke(file) ?? false))
                            trailers.Add(file.FullName);
                    }
                }
                else if (!namingOptions.AllExtrasTypesFolderNames.ContainsKey(child.Name)
                    && !child.Name.Equals("extrafanart", StringComparison.OrdinalIgnoreCase)
                    && !child.Name.Equals("extrathumbs", StringComparison.OrdinalIgnoreCase))
                {
                    return Array.Empty<string>();
                }
                continue;
            }

            var video = VideoResolver.ResolveFile(child.FullName, namingOptions, directory);
            if (video is null) continue;
            if (video.IsStub || video.ExtraType is null) return Array.Empty<string>();
            if (video.ExtraType == ExtraType.Trailer && child.Length > 0
                && !(isIgnored?.Invoke(child) ?? false))
                trailers.Add(child.FullName);
        }
        return trailers.Order(StringComparer.Ordinal).ToArray();
    }
}
