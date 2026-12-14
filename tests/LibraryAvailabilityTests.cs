using Emby.Naming.Common;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.TrailerOnly;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using Moq;
using Xunit;

public sealed class LibraryAvailabilityTests
{
    [Theory]
    [InlineData("/movies/Film/Film-trailer.mkv")]
    [InlineData("/movies/Film/Film.trailer.mp4")]
    [InlineData("/movies/Film/trailers/Official.mp4")]
    public void TrailerFilesAreUnavailableEvenWithoutPlaceholderFlags(string path)
    {
        Assert.False(Policy().IsAvailable(new Movie { Path = path }));
    }

    [Fact]
    public void FullMoviesRemainAvailableAndPlaceholdersDoNot()
    {
        var policy = Policy();
        Assert.True(policy.IsAvailable(new Movie { Path = "/movies/Film/Film.mkv" }));
        Assert.False(policy.IsAvailable(new Movie { Path = "/movies/Film/Film.mkv", IsPlaceHolder = true }));
        Assert.False(policy.IsAvailable(new Movie { Path = "/movies/Film/Film.mkv", IsVirtualItem = true }));
        Assert.False(policy.IsAvailable(new Movie()));
        Assert.False(policy.IsAvailable(new Episode { Path = "/tv/Show/S01E01.mkv", ExtraType = ExtraType.Trailer }));
    }

    [Fact]
    public void EmptySeriesAndSeriesWithOnlyTrailersAreUnavailable()
    {
        var library = new Mock<ILibraryManager>(MockBehavior.Strict);
        library.Setup(x => x.GetItemList(It.IsAny<InternalItemsQuery>())).Returns([
            new Episode { Path = "/tv/Show/trailers/Official.mp4" },
            new Episode { Path = "/tv/Show/S01E01.mkv", IsVirtualItem = true },
        ]);
        Assert.False(Policy(library.Object).IsAvailable(new Series()));
        library.Setup(x => x.GetItemList(It.IsAny<InternalItemsQuery>())).Returns([]);
        Assert.False(Policy(library.Object).IsAvailable(new Series()));
    }

    [Fact]
    public void RealEpisodeAfterAFullPageOfTrailersKeepsSeriesAvailable()
    {
        var id = Guid.NewGuid();
        var library = new Mock<ILibraryManager>(MockBehavior.Strict);
        var firstPage = Enumerable.Range(0, 32).Select(_ => (BaseItem)new Episode
            { Path = "/tv/Show/trailers/Official.mp4" }).ToArray();
        library.Setup(x => x.GetItemList(It.Is<InternalItemsQuery>(q => q.ParentId == id && q.StartIndex == 0
            && q.Recursive && q.IsVirtualItem == false && q.IsPlaceHolder == false
            && q.IncludeItemTypes.SequenceEqual(new[] { BaseItemKind.Episode })))).Returns(firstPage);
        library.Setup(x => x.GetItemList(It.Is<InternalItemsQuery>(q => q.ParentId == id && q.StartIndex == 32)))
            .Returns([new Episode { Path = "/tv/Show/S01E01.mkv" }]);
        Assert.True(Policy(library.Object).IsAvailable(new Series { Id = id }));
        library.VerifyAll();
    }

    internal static LibraryAvailability Policy(ILibraryManager? library = null) => new(
        library ?? new Mock<ILibraryManager>(MockBehavior.Strict).Object,
        new Mock<IFileSystem>(MockBehavior.Strict).Object, new NamingOptions());
}
