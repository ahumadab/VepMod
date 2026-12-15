using System;
using System.Globalization;
using System.IO;

namespace VepMod.Photography;

/// <summary>
///     The folder a Photographer's Photos are kept in. The Photos are the player's: the mod never deletes one.
/// </summary>
public sealed class PhotoAlbum
{
    private readonly string _folder;

    public PhotoAlbum(string folder)
    {
        _folder = folder;
    }

    /// <summary>Throws when the Photo cannot be written.</summary>
    /// <returns>The path of the new file: no existing one is ever overwritten.</returns>
    public string Save(byte[] png, DateTime takenAt)
    {
        Directory.CreateDirectory(_folder);
        using var file = CreateFile(takenAt);
        file.Write(png, 0, png.Length);
        return file.Name;
    }

    private FileStream CreateFile(DateTime takenAt)
    {
        var name = takenAt.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture);
        for (var number = 1; ; number++)
        {
            // Both Explorer and an ordinal sort put "45_2.png" right after "45.png"; "45 (2).png" would come before it.
            var path = Path.Combine(_folder, number == 1 ? $"{name}.png" : $"{name}_{number}.png");
            try
            {
                // Another game instance on this PC can take the name at any moment: the file system alone can tell.
                return new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            }
            catch (IOException) when (File.Exists(path))
            {
            }
        }
    }
}
