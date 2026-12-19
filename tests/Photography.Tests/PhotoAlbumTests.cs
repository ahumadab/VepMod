using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using VepMod.Photography;
using Xunit;

namespace Photography.Tests;

public sealed class PhotoAlbumTests : IDisposable
{
    private static readonly DateTime Evening = new(2026, 12, 15, 21, 3, 45);

    private readonly string _pictures = Path.Combine(Path.GetTempPath(), $"PhotoAlbumTests-{Guid.NewGuid():N}");
    private readonly PhotoAlbum _album;

    public PhotoAlbumTests()
    {
        _album = new PhotoAlbum(Path.Combine(_pictures, "REPO"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_pictures)) Directory.Delete(_pictures, true);
    }

    [Fact]
    public void CreatesTheMissingFolder()
    {
        _album.Save([1, 2, 3], Evening);

        Assert.Single(Directory.GetFiles(Path.Combine(_pictures, "REPO")));
    }

    [Fact]
    public void NamesTheFileAfterTheDateAndTime()
    {
        var path = _album.Save([1, 2, 3], Evening);

        Assert.Equal("2026-12-15 21-03-45.png", Path.GetFileName(path));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(path));
    }

    [Fact]
    public void TwoPhotosInTheSameSecondGiveTwoFiles()
    {
        var first = _album.Save([1], Evening);
        var second = _album.Save([2], Evening.AddMilliseconds(400));

        Assert.NotEqual(first, second);
        Assert.Equal([1], File.ReadAllBytes(first));
        Assert.Equal([2], File.ReadAllBytes(second));
    }

    [Fact]
    public void NamesSortInTheOrderThePhotosWereTaken()
    {
        string[] taken =
        [
            _album.Save([1], Evening.AddSeconds(-1)),
            _album.Save([2], Evening),
            _album.Save([3], Evening),
            _album.Save([4], Evening),
            _album.Save([5], Evening.AddSeconds(1)),
            _album.Save([6], Evening.AddHours(6))
        ];

        Assert.Equal(taken, taken.OrderBy(path => path, StringComparer.Ordinal));
    }

    [Fact]
    public void TwoGameInstancesSharingTheFolderNeverOverwriteEachOther()
    {
        const int photosEach = 20;
        var other = new PhotoAlbum(Path.Combine(_pictures, "REPO"));

        Parallel.Invoke(
            () => SaveMany(_album, 1, photosEach),
            () => SaveMany(other, 2, photosEach));

        var kept = Directory.GetFiles(Path.Combine(_pictures, "REPO")).Select(path => File.ReadAllBytes(path)[0]).ToList();
        Assert.Equal(photosEach, kept.Count(photo => photo == 1));
        Assert.Equal(photosEach, kept.Count(photo => photo == 2));
    }

    [Fact]
    public void FailsWhenAPlainFileTakesTheFoldersPlace()
    {
        Directory.CreateDirectory(_pictures);
        var plainFile = Path.Combine(_pictures, "REPO");
        File.WriteAllText(plainFile, "not a folder");

        Assert.Throws<IOException>(() => _album.Save([1], Evening));
        Assert.Equal("not a folder", File.ReadAllText(plainFile));
    }

    private static void SaveMany(PhotoAlbum album, byte photo, int count)
    {
        for (var i = 0; i < count; i++)
        {
            album.Save([photo], Evening);
        }
    }
}
