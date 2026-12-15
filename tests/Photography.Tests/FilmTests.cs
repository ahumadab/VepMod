using System.Collections.Generic;
using System.Linq;
using VepMod.Photography;
using Xunit;

namespace Photography.Tests;

public sealed class FilmTests
{
    private const float Start = 100f; // s

    private readonly Film _film = new();

    [Fact]
    public void GivesThreePhotosThreeSecondsApartThenIsEmpty()
    {
        var answers = new[] { 0f, 3.5f, 7f, 10.5f, 60f }.Select(elapsed => _film.Ask(Start + elapsed)).ToArray();

        Assert.Equal([Film.Answer.Taken, Film.Answer.Taken, Film.Answer.Taken, Film.Answer.Empty, Film.Answer.Empty],
            answers);
    }

    [Fact]
    public void TheBouncesOfAFallTakeOnePhoto()
    {
        var answers = new[] { 0f, 0.3f, 1f }.Select(elapsed => _film.Ask(Start + elapsed)).ToArray();

        Assert.Equal([Film.Answer.Taken, Film.Answer.TooSoon, Film.Answer.TooSoon], answers);
        Assert.Equal(2, _film.PhotosLeft);
    }

    [Fact]
    public void ARequestAtExactlyThreeSecondsIsTaken()
    {
        _film.Ask(Start);

        Assert.Equal(Film.Answer.Taken, _film.Ask(Start + 3f));
    }

    [Fact]
    public void SaysHowLongToWaitBeforeTheNextPhoto()
    {
        Assert.Equal(0f, _film.TimeLeft(Start));

        _film.Ask(Start);
        _film.Ask(Start + 1f);

        Assert.Equal(2f, _film.TimeLeft(Start + 1f));
        Assert.Equal(0f, _film.TimeLeft(Start + 5f));
    }

    [Fact]
    public void AnEmptyFilmIsEmptyNotTooSoonRightAfterItsLastPhoto()
    {
        foreach (var elapsed in new[] { 0f, 3f, 6f })
        {
            _film.Ask(Start + elapsed);
        }

        Assert.Equal(Film.Answer.Empty, _film.Ask(Start + 6.1f));
    }

    [Fact]
    public void CountsThePhotosLeftDownToNone()
    {
        var left = new List<int> { _film.PhotosLeft };
        foreach (var elapsed in new[] { 0f, 3f, 6f, 9f })
        {
            _film.Ask(Start + elapsed);
            left.Add(_film.PhotosLeft);
        }

        Assert.Equal([3, 2, 1, 0, 0], left);
    }
}
