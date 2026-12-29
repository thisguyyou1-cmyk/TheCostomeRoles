using HarmonyLib;

namespace TheCustomRoles;

[HarmonyPatch(typeof(Constants), nameof(Constants.GetBroadcastVersion))]
internal static class BroadcastVersionPatch
{
    public static void Postfix(ref int __result)
    {
        var client = AmongUsClient.Instance;
        if (client == null || client.NetworkMode != NetworkModes.OnlineGame) return;
        if (__result % 50 < 25) __result += 25;
    }
}

[HarmonyPatch(typeof(Constants), nameof(Constants.IsVersionModded))]
internal static class VersionModdedPatch
{
    public static bool Prefix(ref bool __result)
    {
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(ModManager), nameof(ModManager.LateUpdate))]
internal static class ModStampPatch
{
    private static bool shown;

    public static void Postfix(ModManager __instance)
    {
        if (shown) return;
        shown = true;
        Guard.Run("ModStamp", () => __instance.ShowModStamp());
    }
}
