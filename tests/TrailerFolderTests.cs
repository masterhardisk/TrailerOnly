using Emby.Naming.Common;
using Jellyfin.Plugin.TrailerOnly;
using MediaBrowser.Model.IO;
using Moq;
using Xunit;

namespace TrailerOnly.Tests;

public sealed class TrailerFolderTests
{
    private const string Root = "/movies/Voltron (2027)";
    private static FileSystemMetadata File(string name, long size = 1024) => new()
    {
        Name = name, FullName = Root + "/" + name, Length = size, Exists = true,
    };
    private static FileSystemMetadata Directory(string name) => new()
    {
        Name = name, FullName = Root + "/" + name, IsDirectory = true, Exists = true,
    };
    private static TrailerFolder Scanner(Mock<IFileSystem>? fs = null) =>
        new((fs ?? new Mock<IFileSystem>(MockBehavior.Strict)).Object, new NamingOptions());

    [Theory]
    [InlineData("Voltron (2027)-trailer.mkv")]
    [InlineData("Voltron (2027).trailer.mp4")]
    [InlineData("Voltron (2027)_trailer.mov")]
    [InlineData("Voltron (2027)- trailer.mp4")]
    [InlineData("trailer.mp4")]
    [InlineData("Voltron (2027)-TRAILER.MKV")]
    public void RecognizesJellyfinTrailerNames(string name) =>
        Assert.Equal(new[] { Root + "/" + name }, Scanner().FindTrailers(Root, [File(name)]));

    [Theory]
    [InlineData("Voltron (2027).mkv")]
    [InlineData("Voltron (2027).disc")]
    [InlineData("Other Movie.mp4")]
    public void FullMovieOrDiscPreventsVirtualEntry(string name) =>
        Assert.Empty(Scanner().FindTrailers(Root, [File("trailer.mp4"), File(name)]));

    [Theory]
    [InlineData("BDMV")]
    [InlineData("VIDEO_TS")]
    [InlineData("Other movie")]
    public void UnknownSubdirectoryPreventsVirtualEntry(string name) =>
        Assert.Empty(Scanner().FindTrailers(Root, [File("trailer.mp4"), Directory(name)]));

    [Fact]
    public void ReadsOnlyImmediateVideosInsideTrailersDirectory()
    {
        var fs = new Mock<IFileSystem>(MockBehavior.Strict);
        fs.Setup(x => x.GetFiles(Root + "/trailers", null, false, false))
            .Returns([File("trailers/Official.mp4"), File("trailers/download.mkv.part"), File("trailers/empty.mp4", 0)]);
        Assert.Equal(new[] { Root + "/trailers/Official.mp4" },
            Scanner(fs).FindTrailers(Root, [Directory("trailers")]));
        fs.VerifyAll();
    }

    [Fact]
    public void IgnoresMetadataIncompleteAndEmptyTrailers() => Assert.Empty(Scanner().FindTrailers(Root,
        [File("movie.nfo"), File("poster.jpg"), File("trailer.mkv.part"), File("trailer.mp4", 0)]));

    [Fact]
    public void OrdinaryExtrasDoNotPreventTrailers() => Assert.Single(Scanner().FindTrailers(Root,
        [File("trailer.mp4"), File("Voltron (2027)-sample.mkv"), File("poster.jpg")]));

    [Fact]
    public void ChoosesDeterministicOrder() => Assert.Equal(
        new[] { Root + "/a-trailer.mp4", Root + "/z-trailer.mp4" },
        Scanner().FindTrailers(Root, [File("z-trailer.mp4"), File("a-trailer.mp4")]));

    [Theory]
    [InlineData("/movies/Film (2027)/Film-trailer.mkv", "/movies/Film (2027)")]
    [InlineData("/movies/Film (2027)/trailers/Official.mkv", "/movies/Film (2027)")]
    [InlineData("/movies/Film (2027)/TRAILERS/Official.mkv", "/movies/Film (2027)")]
    public void FindsMovieDirectory(string path, string expected) =>
        Assert.Equal(expected, TrailerFolder.GetMovieDirectory(path));
    [Fact]
    public void ExcludedTrailerCannotCreateEntry() => Assert.Empty(Scanner().FindTrailers(Root,
        [File("trailer.mp4")], _ => true));

    [Fact]
    public void ExcludedNestedTrailerCannotCreateEntry()
    {
        var fs = new Mock<IFileSystem>(MockBehavior.Strict);
        fs.Setup(x => x.GetFiles(Root + "/trailers", null, false, false))
            .Returns([File("trailers/Official.mp4")]);
        Assert.Empty(Scanner(fs).FindTrailers(Root, [Directory("trailers")], _ => true));
    }
}
