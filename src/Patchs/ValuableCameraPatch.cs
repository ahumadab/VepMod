using HarmonyLib;
using VepMod.Photography;

namespace VepMod.Patchs;

[HarmonyPatch(typeof(ValuableCamera), "Start")]
internal static class ValuableCameraPatch
{
    private static void Postfix(ValuableCamera __instance)
    {
        __instance.gameObject.AddComponent<PhotoCamera>();
    }
}
