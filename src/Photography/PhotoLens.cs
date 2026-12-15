using UnityEngine;

namespace VepMod.Photography;

/// <summary>
///     Where a Photo Camera's lens is, where it faces, how wide it sees (°, vertical) and the look it gives its Photos.
/// </summary>
internal readonly struct PhotoLens
{
    /// <summary>The names of the game's two prefabs.</summary>
    public const string ArcticValuable = "Valuable Arctic Camera";

    public const string ManorValuable = "Valuable Manor Old Camera";

    private const float StartingFieldOfView = 60f; // °

    // In the prefab root's space: the centre and the normal of the glass, read from the two meshes.
    private static readonly PhotoLens Arctic =
        new(new Vector3(0f, 0.145f, 0.264f), Quaternion.identity, StartingFieldOfView);
    private static readonly PhotoLens Manor =
        new(new Vector3(-0.11f, 0.258f, 0.628f), Quaternion.Euler(-4.8f, 0f, 0f), StartingFieldOfView, true);

    private PhotoLens(Vector3 position, Quaternion rotation, float fieldOfView, bool blackAndWhite = false)
    {
        Position = position;
        Rotation = rotation;
        FieldOfView = fieldOfView;
        BlackAndWhite = blackAndWhite;
    }

    public Vector3 Position { get; }

    public Quaternion Rotation { get; }

    public float FieldOfView { get; }

    /// <summary>Yellowed black and white rather than colour.</summary>
    public bool BlackAndWhite { get; }

    /// <summary>The lens of a Photo Camera as it stands in the level now.</summary>
    public static PhotoLens Of(PhysGrabObject photoCamera)
    {
        var lens = ModelLens(photoCamera);
        var body = photoCamera.transform;
        return new PhotoLens(body.TransformPoint(lens.Position), body.rotation * lens.Rotation, lens.FieldOfView,
            lens.BlackAndWhite);
    }

    private static PhotoLens ModelLens(PhysGrabObject photoCamera)
    {
        if (photoCamera.name.StartsWith(ArcticValuable)) return Arctic;
        if (photoCamera.name.StartsWith(ManorValuable)) return Manor;

        // Another mod's valuable that reuses ValuableCamera: its lens is unknown, its middle is inside its own hidden
        // meshes.
        return new PhotoLens(photoCamera.midPointOffset, Quaternion.identity, StartingFieldOfView);
    }
}
