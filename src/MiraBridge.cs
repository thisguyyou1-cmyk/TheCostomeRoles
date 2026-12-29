using System.Reflection;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using MiraAPI;
using MiraAPI.Keybinds;
using MiraAPI.LocalSettings;
using MiraAPI.Utilities;
using Reactor;
using UnityEngine;

namespace TheCustomRoles;

// Mira API and Reactor are designed for mods that every player installs.
// This keeps their client-side features and removes the gameplay and
// networking patches that would stop unmodded players from joining.
internal static class MiraBridge
{
    private static readonly string[] KeepMira =
    {
        "MiraAPI.Patches.LocalSettings.",
        "MiraAPI.Patches.Keybinds.",
        "MiraAPI.Patches.Menu.",
        "MiraAPI.Patches.Accessibility.",
        "MiraAPI.Patches.ServerDropdownPatch",
        "MiraAPI.Patches.ChatControllerPatch",
        "MiraAPI.Patches.MinigameBeginErrorPatch",
        "MiraAPI.Patches.TmpAwakePatch",
        "MiraAPI.Patches.AmongUsClientSyncPatch2",
        "MiraAPI.Patches.Events.EndGamePatches",
        "MiraAPI.Patches.Events.SabotageEventPatches",
    };

    private static readonly string[] DropReactor =
    {
        "Reactor.Networking.Patches.",
        "Reactor.Networking.Rpc.",
        "Reactor.Patches.Miscellaneous.DisableServerAuthorityPatch",
        "Reactor.Patches.Miscellaneous.FreeNamePatch",
        "Reactor.Patches.Miscellaneous.PingTrackerPatch",
    };

    public static void Install()
    {
        var harmony = new Harmony(Plugin.Id + ".bridge");
        var removed = 0;
        foreach (var original in Harmony.GetAllPatchedMethods().ToList())
        {
            var info = Harmony.GetPatchInfo(original);
            if (info == null) continue;
            var patches = info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers).Concat(info.ILManipulators);
            foreach (var patch in patches.ToList())
            {
                var type = patch.PatchMethod.DeclaringType?.FullName ?? "";
                var drop = patch.owner == MiraApiPlugin.Id
                    ? !KeepMira.Any(type.StartsWith)
                    : patch.owner == ReactorPlugin.Id && DropReactor.Any(type.StartsWith);
                if (!drop) continue;
                try
                {
                    harmony.Unpatch(original, patch.PatchMethod);
                    removed++;
                }
                catch (Exception ex) { Plugin.Instance.Log.LogWarning($"Could not remove {type}.{patch.PatchMethod.Name}: {ex.Message}"); }
            }
        }
        Plugin.Instance.Log.LogInfo($"Mira API {MiraApiPlugin.Version} connected in host-only mode ({removed} patches skipped).");

        foreach (var bind in new[]
        {
            MiraGlobalKeybinds.PrimaryAbility, MiraGlobalKeybinds.SecondaryAbility, MiraGlobalKeybinds.TertiaryAbility,
            MiraGlobalKeybinds.ModifierPrimaryAbility, MiraGlobalKeybinds.ModifierSecondaryAbility, MiraGlobalKeybinds.ModifierTertiaryAbility,
        })
            KeybindManager.Keybinds.Remove(bind);

        var manager = typeof(LocalSettingsManager);
        foreach (var field in new[] { "Tabs", "AvailableTabs" })
        {
            if (manager.GetField(field, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null) is not List<LocalSettingsTab> tabs) continue;
            var ours = tabs.OfType<ModSettings>().FirstOrDefault();
            if (ours == null) continue;
            tabs.Remove(ours);
            tabs.Insert(0, ours);
        }

        var mira = LocalSettingsTabSingleton<MiraApiSettings>.Instance;
        var hidden = new object[]
        {
            mira.TopRightButtonsFactorSlider, mira.ModifiersHudLeftSide, mira.ShowKeybinds, mira.MatchInfoGuideScaleFactor,
            mira.WikiOnBottomRow, mira.WikiTabPosition, mira.EnableVariableColors,
        };
        mira.Settings.RemoveAll(s => hidden.Contains(s.ConfigEntry));
        if (Mathf.Approximately(mira.ButtonUIFactorSlider.Value, 0.75f) && !ModSettings.Current.ScaleMigrated.Value)
            mira.ButtonUIFactorSlider.Value = 1f;
        ModSettings.Current.ScaleMigrated.Value = true;

        IL2CPPChainloader.Instance.Finished += () => Guard.Run("MiraFinished", () =>
        {
            var list = typeof(Reactor.Networking.ModList);
            var flag = list.GetProperty("IsAnyModRequiredOnAllClients", BindingFlags.Static | BindingFlags.NonPublic);
            flag?.SetValue(null, false);
        });
    }

    public static void Toast(string text, Color? color = null)
    {
        if (!HudManager.InstanceExists || HudManager.Instance.Notifier == null) return;
        Guard.Run("Toast", () => Helpers.CreateAndShowNotification(text, color ?? new Color(1f, 0.83f, 0.29f)));
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.Start))]
internal static class ButtonScalePatch
{
    public static void Postfix() => Guard.Run("ButtonScale", () =>
    {
        var scale = LocalSettingsTabSingleton<MiraApiSettings>.Instance.ButtonUIFactorSlider.Value;
        if (!Mathf.Approximately(scale, 1f)) Reactor.Utilities.Coroutines.Start(MiraAPI.Patches.HudManagerPatches.CoResizeUI());
    });
}
