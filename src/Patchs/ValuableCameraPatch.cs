using HarmonyLib;
using VepMod.Photography;

namespace VepMod.Patchs;

[HarmonyPatch(typeof(ValuableCamera))]
internal static class ValuableCameraPatch
{
    [HarmonyPostfix]
    [HarmonyPatch("Start")]
    private static void AddPhotoCamera(ValuableCamera __instance)
    {
        __instance.gameObject.AddComponent<PhotoCamera>();
    }

    // The game calls it on every client, from medium and heavy breaks alone.
    [HarmonyPostfix]
    [HarmonyPatch(nameof(ValuableCamera.Explosion))]
    private static void TakeShock(ValuableCamera __instance)
    {
        __instance.GetComponent<PhotoCamera>().TakeShock();
    }
}
