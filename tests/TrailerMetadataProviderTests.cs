using Emby.Naming.Common;
using Jellyfin.Plugin.TrailerOnly;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.IO;
using Moq;
using Xunit;

namespace TrailerOnly.Tests;

public sealed class TrailerMetadataProviderTests
{
    [Fact]
    public async Task OrdinaryMoviesAreNeverChanged()
    {
        var library = new Mock<ILibraryManager>(MockBehavior.Strict);
        var fs = new Mock<IFileSystem>(MockBehavior.Strict);
        var directory = new Mock<IDirectoryService>(MockBehavior.Strict);
        var provider = new TrailerMetadataProvider(library.Object, fs.Object, new NamingOptions());
        var movie = new Movie { Path = "/movies/Film/Film.mkv" };
        Assert.Equal(ItemUpdateType.None, await provider.FetchAsync(movie,
            new MetadataRefreshOptions(directory.Object), CancellationToken.None));
        library.VerifyNoOtherCalls(); fs.VerifyNoOtherCalls(); directory.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task PlaceholderFromAnotherSourceIsNeverChanged()
    {
        var provider = new TrailerMetadataProvider(new Mock<ILibraryManager>(MockBehavior.Strict).Object,
            new Mock<IFileSystem>(MockBehavior.Strict).Object, new NamingOptions());
        var movie = new Movie { Path = "/movies/Film/Film.disc", IsPlaceHolder = true };
        Assert.Equal(ItemUpdateType.None, await provider.FetchAsync(movie,
            new MetadataRefreshOptions(new Mock<IDirectoryService>(MockBehavior.Strict).Object), CancellationToken.None));
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void MonitorDetectsTrailerAdditions(bool added, bool expected)
    {
        var id = Guid.NewGuid();
        var directory = new Mock<IDirectoryService>(MockBehavior.Strict);
        var library = new Mock<ILibraryManager>(MockBehavior.Strict);
        var metadata = new FileSystemMetadata
        {
            Name = "trailer.mp4", FullName = "/movies/Film/trailer.mp4", Length = 1024,
            Exists = true, LastWriteTimeUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        directory.Setup(x => x.GetFileSystemEntries("/movies/Film")).Returns([metadata]);
        directory.Setup(x => x.GetFile(metadata.FullName)).Returns(metadata);
        library.Setup(x => x.IgnoreFile(metadata, It.IsAny<MediaBrowser.Controller.Entities.BaseItem>())).Returns(false);
        library.Setup(x => x.GetNewItemId(metadata.FullName, typeof(MediaBrowser.Controller.Entities.Trailer))).Returns(id);
        var movie = new Movie
        {
            Path = metadata.FullName, IsPlaceHolder = true, IsVirtualItem = true,
            DateLastRefreshed = metadata.LastWriteTimeUtc.AddDays(1),
            ExtraIds = added ? [] : [id],
        };
        movie.ProviderIds[TrailerFolder.ProviderKey] = "1";
        var provider = new TrailerMetadataProvider(library.Object,
            new Mock<IFileSystem>(MockBehavior.Strict).Object, new NamingOptions());
        Assert.Equal(expected, provider.HasChanged(movie, directory.Object));
    }

    [Fact]
    public void MonitorIgnoresOrdinaryMovies()
    {
        var provider = new TrailerMetadataProvider(new Mock<ILibraryManager>(MockBehavior.Strict).Object,
            new Mock<IFileSystem>(MockBehavior.Strict).Object, new NamingOptions());
        Assert.False(provider.HasChanged(new Movie(), new Mock<IDirectoryService>(MockBehavior.Strict).Object));
    }
    [Fact]
    public void ExistingNonVirtualTrailerOnlyMovieRequiresRefresh()
    {
        var movie = new Movie { IsPlaceHolder = true };
        movie.ProviderIds[TrailerFolder.ProviderKey] = "1";
        var provider = new TrailerMetadataProvider(new Mock<ILibraryManager>(MockBehavior.Strict).Object,
            new Mock<IFileSystem>(MockBehavior.Strict).Object, new NamingOptions());
        Assert.True(provider.HasChanged(movie, new Mock<IDirectoryService>(MockBehavior.Strict).Object));
    }

    [Fact]
    public async Task ClassificationUpgradeIsSavedEvenWhenTrailerIdsHaveNotChanged()
    {
        var movie = new Movie { Path = "/movies/Film/trailer.mp4", IsPlaceHolder = true };
        movie.ProviderIds[TrailerFolder.ProviderKey] = "1";
        var library = new Mock<ILibraryManager>(MockBehavior.Strict);
        var directory = new Mock<IDirectoryService>(MockBehavior.Strict);
        directory.Setup(x => x.GetFileSystemEntries("/movies/Film"))
            .Returns(Array.Empty<FileSystemMetadata>());
        var provider = new TrailerMetadataProvider(library.Object,
            new Mock<IFileSystem>(MockBehavior.Strict).Object, new NamingOptions());
        var change = await provider.FetchAsync(movie, new MetadataRefreshOptions(directory.Object), CancellationToken.None);
        Assert.True(movie.IsVirtualItem);
        Assert.Equal(ItemUpdateType.MetadataImport, change);
        Assert.Empty(movie.ExtraIds);
        library.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FullMovieWithRetainedProviderMarkerIsNeverMadeVirtual()
    {
        var movie = new Movie { Path = "/movies/Film/Film.mkv" };
        movie.ProviderIds[TrailerFolder.ProviderKey] = "1";
        var provider = new TrailerMetadataProvider(new Mock<ILibraryManager>(MockBehavior.Strict).Object,
            new Mock<IFileSystem>(MockBehavior.Strict).Object, new NamingOptions());
        Assert.Equal(ItemUpdateType.None, await provider.FetchAsync(movie,
            new MetadataRefreshOptions(new Mock<IDirectoryService>(MockBehavior.Strict).Object), CancellationToken.None));
        Assert.False(movie.IsVirtualItem);
    }
}
