using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using VepMod.VepFramework;

namespace VepMod.Photography;

/// <summary>
///     A Photo on its Photographer's client, from the lens pose to the end of its preview. It sits on an object of its
///     own in the level: the Photo Camera may be gone before the render, and a level change takes the preview away.
/// </summary>
internal sealed class Photo : MonoBehaviour
{
    private const float PreviewDuration = 4f; // s
    private const float PreviewHeight = 0.3f; // of the screen's
    private const float PreviewMargin = 0.02f; // of the screen's height

    private static readonly VepLogger LOG = VepLogger.Create<Photo>();

    private static readonly PhotoAlbum Album =
        new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "REPO"));

    private static Photo? _onScreen;

    // One write after the other, so two Photos of the same second are numbered in the order they were taken.
    private static Task _lastSave = Task.CompletedTask;

    private Texture2D? _pixels;
    private float _shownAt;
    private string _removalReason = "level change";

    private void OnDestroy()
    {
        if (!_pixels) return;

        LOG.Debug($"Photo preview removed after {Time.time - _shownAt:F1} s: {_removalReason}");
        Destroy(_pixels);
    }

    private void OnGUI()
    {
        var height = Screen.height * PreviewHeight;
        var width = height * _pixels!.width / _pixels.height;
        var margin = Screen.height * PreviewMargin;
        GUI.DrawTexture(new Rect(Screen.width - width - margin, Screen.height - height - margin, width, height),
            _pixels);
    }

    public static void Take(PhotoLens lens, IReadOnlyList<Renderer> hidden)
    {
        var photo = new GameObject("Photo").AddComponent<Photo>();
        // Nothing to draw yet. A disabled component still runs its coroutines.
        photo.enabled = false;
        photo.useGUILayout = false;
        photo.StartCoroutine(photo.Develop(lens, hidden));
    }

    private IEnumerator Develop(PhotoLens lens, IReadOnlyList<Renderer> hidden)
    {
        // The game still poses the bodies in LateUpdate.
        yield return new WaitForEndOfFrame();

        var pixels = PhotoRender.Render(lens, hidden);
        Save(pixels.EncodeToPNG());
        Show(pixels);
        yield return new WaitForSeconds(PreviewDuration);
        Remove("time up");
    }

    private void Show(Texture2D pixels)
    {
        if (_onScreen) _onScreen!.Remove("replaced by a newer Photo");

        _onScreen = this;
        _pixels = pixels;
        _shownAt = Time.time;
        enabled = true;
        LOG.Debug($"Photo preview shown for {PreviewDuration:F0} s");
    }

    private void Remove(string reason)
    {
        _removalReason = reason;
        Destroy(gameObject);
    }

    private static void Save(byte[] png)
    {
        // The player looks for a Photo at the time their own clock showed.
        var takenAt = DateTime.UtcNow.ToLocalTime();
        _lastSave = _lastSave.ContinueWith(_ =>
        {
            try
            {
                LOG.Debug($"Photo saved: {Album.Save(png, takenAt)}");
            }
            catch (Exception ex)
            {
                LOG.Warning($"Photo not saved: {ex.Message}");
            }
        });
    }
}
