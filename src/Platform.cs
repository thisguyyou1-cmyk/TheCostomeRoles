using BepInEx;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace TheCustomRoles;

internal static class Platform
{
    public static bool Epic;
    private static string warning = "";

    public static void Check()
    {
        try
        {
            var type = Constants.GetPlatformType();
            Epic = type == Platforms.StandaloneEpicPC;
            Plugin.Instance.Log.LogInfo($"Running on {type}.");

            if (Epic)
            {
                var args = Environment.GetCommandLineArgs();
                var fromLauncher = args.Any(a => a.StartsWith("-AUTH_", StringComparison.OrdinalIgnoreCase) || a.StartsWith("-epic", StringComparison.OrdinalIgnoreCase));
                if (!fromLauncher) warning = "Start Among Us from the Epic Games Launcher so your account can sign in.";
            }

            var probe = Path.Combine(Paths.ConfigPath, ".write-test");
            try
            {
                File.WriteAllText(probe, "");
                File.Delete(probe);
            }
            catch (Exception)
            {
                warning = "The mod can't save settings here. Move Among Us out of Program Files or run it as administrator.";
            }
            if (warning.Length > 0) Plugin.Instance.Log.LogWarning(warning);
        }
        catch (Exception ex) { Plugin.Error("Platform", ex); }
    }

    public static void Show(MainMenuManager menu)
    {
        if (warning.Length == 0) return;
        var go = new GameObject("CustomRolesPlatformWarning");
        go.transform.SetParent(menu.transform);
        go.transform.position = new Vector3(0f, 2.8f, 0f);
        var text = go.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 1.8f;
        text.color = new Color(1f, 0.45f, 0.4f);
        text.outlineColor = new Color32(0, 0, 0, 255);
        text.outlineWidth = 0.2f;
        text.enableWordWrapping = false;
        text.text = warning;
    }
}

[HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
internal static class PlatformMenuPatch
{
    public static void Postfix(MainMenuManager __instance) => Guard.Run("PlatformMenu", () =>
    {
        Platform.Show(__instance);
        BigLobbies.AddRegions();
    });
}
