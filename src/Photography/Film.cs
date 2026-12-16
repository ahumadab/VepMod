using System;

namespace VepMod.Photography;

/// <summary>
///     The Photos a Photo Camera can still take. The caller gives the time (s), always from the same clock.
/// </summary>
public sealed class Film
{
    public enum Answer
    {
        Taken,
        TooSoon,
        Empty
    }

    public const int Capacity = 3; // Photos

    private const float Delay = 3f; // s, between two Photos

    private float _nextPhotoAt = float.NegativeInfinity;

    public Film(int photosLeft = Capacity)
    {
        PhotosLeft = photosLeft;
    }

    public int PhotosLeft { get; private set; }

    /// <summary>Before the next Photo, in s: 0 once the delay has passed.</summary>
    public float TimeLeft(float now)
    {
        return Math.Max(0f, _nextPhotoAt - now);
    }

    public Answer Ask(float now)
    {
        if (PhotosLeft == 0) return Answer.Empty;
        if (TimeLeft(now) > 0f) return Answer.TooSoon;

        _nextPhotoAt = now + Delay;
        PhotosLeft--;
        return Answer.Taken;
    }
}
