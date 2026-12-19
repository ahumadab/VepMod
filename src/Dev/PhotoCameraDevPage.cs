#if DEBUG
using System.Linq;
using UnityEngine;
using VepMod.Photography;
using VepMod.VepFramework;
using static VepMod.Dev.DevTools;

namespace VepMod.Dev;

/// <summary>Spawns Photo Cameras, changes their Film and shocks them. Every key acts on the Master only.</summary>
internal sealed class PhotoCameraDevPage : IDevPage
{
    private const float PhotoCameraDropHeight = 0.5f; // m, above the aim

    private static readonly VepLogger LOG = VepLogger.Create<PhotoCameraDevPage>();

    private readonly DevTools _tools;

    public PhotoCameraDevPage(DevTools tools)
    {
        _tools = tools;
    }

    public string Title => "Photo Cameras";

    public void ReadKeys()
    {
        if (Pressed(KeyCode.Keypad0)) SpawnPhotoCamera(PhotoLens.ArcticValuable);
        if (Pressed(KeyCode.Keypad0, true)) SpawnPhotoCamera(PhotoLens.ManorValuable);
        if (Pressed(KeyCode.Keypad1)) ReplaceNearestFilm(Film.Capacity);
        if (Pressed(KeyCode.Keypad1, true)) ReplaceNearestFilm(0);
        if (Pressed(KeyCode.Keypad2)) ShockNearestPhotoCamera(false);
        if (Pressed(KeyCode.Keypad2, true)) ShockNearestPhotoCamera(true);
    }

    public void WriteHud(DevHud hud)
    {
        hud.Key("Num0", "spawn the arctic Photo Camera at the aim (Master)", "the manor's (Master)");
        hud.Key("Num1", "refill the nearest one's Film (Master)", "empty it (Master)");
        hud.Key("Num2", "give the nearest one a medium shock (Master)", "one that destroys it (Master)");

        var photoCamera = _tools.NearestPhotoCamera;
        if (photoCamera == null)
        {
            hud.Status("Nearest Photo Camera: none");
            return;
        }

        hud.Status($"Nearest Photo Camera: {photoCamera.DebugName}");
        hud.Status(SemiFunc.IsMasterClientOrSingleplayer()
            ? $"  {photoCamera.DebugFilm}"
            : "  Film known to the Master only");
        hud.Status($"  Photographer: {photoCamera.DebugPhotographer}");
    }

    // Its lens faces where the tester looks.
    private static void SpawnPhotoCamera(string valuable)
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer() || !TryGetAimPoint(out var point)) return;

        var prefab = REPOLib.Modules.Valuables.AllValuables.FirstOrDefault(prefab => prefab.PrefabName == valuable);
        if (prefab == null)
        {
            LOG.Warning($"DevTools: {valuable} not found among the game's valuables.");
            return;
        }

        var yaw = Camera.main!.transform.eulerAngles.y;
        var position = point + Vector3.up * PhotoCameraDropHeight;
        REPOLib.Modules.Valuables.SpawnValuable(prefab, position, Quaternion.Euler(0f, yaw, 0f));
        LOG.Info($"DevTools: spawned {valuable} at {position}.");
    }

    /// <summary>Null on a client, or with a warning naming the action when there is no Photo Camera.</summary>
    private static PhotoCamera? NearestPhotoCameraOfMaster(string action)
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer()) return null;

        var photoCamera = FindNearestPhotoCamera();
        if (photoCamera == null) LOG.Warning($"DevTools: no Photo Camera to {action}.");
        return photoCamera;
    }

    private static void ReplaceNearestFilm(int photosLeft)
    {
        var photoCamera = NearestPhotoCameraOfMaster("change the Film of");
        if (photoCamera == null) return;

        photoCamera.DebugReplaceFilm(photosLeft);
        LOG.Info($"DevTools: Film of {photoCamera.DebugName} set to {photosLeft}/{Film.Capacity}.");
    }

    private static void ShockNearestPhotoCamera(bool destroying)
    {
        var photoCamera = NearestPhotoCameraOfMaster("give a shock to");
        if (photoCamera == null) return;

        LOG.Info($"DevTools: {(destroying ? "destroying" : "medium")} shock given to {photoCamera.DebugName}.");
        var body = photoCamera.GetComponent<PhysGrabObject>();
        if (destroying)
        {
            var value = photoCamera.GetComponent<ValuableObject>().dollarValueOriginal;
            body.impactDetector.BreakHeavy(body.centerPoint, true, value);
        }
        else
        {
            body.impactDetector.BreakMedium(body.centerPoint, true);
        }
    }
}
#endif
