using HarmonyLib;
using MiraAPI.Events;
using MiraAPI.Events.Vanilla.Gameplay;
using MiraAPI.Events.Vanilla.Map;
using MiraAPI.Events.Vanilla.Player;
using MiraAPI.Keybinds;
using MiraAPI.Utilities;
using Rewired;
using UnityEngine;

namespace TheCustomRoles;

[RegisterCustomKeybinds]
public static class Hotkeys
{
    public static MiraKeybind Ability { get; } = new("Use Role Ability", KeyboardKeyCode.F);
    public static MiraKeybind MyRole { get; } = new("Show My Role", KeyboardKeyCode.H);
    public static MiraKeybind CopyInvite { get; } = new("Copy Lobby Invite", KeyboardKeyCode.F7);
    public static MiraKeybind Practice { get; } = new("Open Practice Computer", KeyboardKeyCode.F8);
    public static MiraKeybind Banner { get; } = new("Toggle Host Banner", KeyboardKeyCode.F9);

    internal static bool Pressed(MiraKeybind bind)
    {
        if (!HudManager.InstanceExists || HexPicker.Capturing) return false;
        var hud = HudManager.Instance;
        if (hud.Chat != null && hud.Chat.IsOpenOrOpening) return false;
        if (hud.GameMenu != null && hud.GameMenu.IsOpen) return false;
        var action = bind.RewiredInputAction;
        if (action != null && ReInput.isReady) return ReInput.players.GetPlayer(0).GetButtonDown(action.id);
        return Enum.TryParse<KeyCode>(bind.DefaultKey.ToString(), out var key) && Input.GetKeyDown(key);
    }

    internal static string Label(MiraKeybind bind)
    {
        var key = bind.RewiredInputAction != null ? bind.CurrentKey : bind.DefaultKey;
        return key == KeyboardKeyCode.None ? "" : key.ToString();
    }
}

internal static class Qol
{
    private static float startedAt;
    private static float autoAt;
    private static bool autoCancelled;
    private static GameStartManager? autoOwner;
    private static int lastCount = -1;
    private static float fps;
    private static float nextFps;
    private static int frames;
    private static float fpsStart;

    public static string Timer()
    {
        var seconds = Mathf.Max(0, (int)(Time.time - startedAt));
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    public static void RoundStarted()
    {
        startedAt = Time.time;
        var me = PlayerControl.LocalPlayer;
        if (me == null || !ModSettings.Current.Alerts.Value) return;
        var key = Hotkeys.Label(Hotkeys.MyRole);
        var hint = key.Length > 0 ? $" Press {key} to see it again." : "";
        if (Modes.IsClassic)
        {
            var role = Game.Role(me);
            MiraBridge.Toast($"You are the {RoleCatalog.Colored(role)}.{hint}", RoleCatalog.ColorOf(role));
        }
        else MiraBridge.Toast($"{Modes.Name(Modes.Current)} has started.{hint}", Modes.Color(Modes.Current));
    }

    public static void Update(HudManager hud)
    {
        frames++;
        if (Time.unscaledTime >= nextFps)
        {
            fps = frames / Mathf.Max(0.001f, Time.unscaledTime - fpsStart);
            frames = 0;
            fpsStart = Time.unscaledTime;
            nextFps = Time.unscaledTime + 0.5f;
        }

        var me = PlayerControl.LocalPlayer;
        if (me == null || !Net.IsHost) return;

        if (Hotkeys.Pressed(Hotkeys.MyRole))
        {
            if (Guard.Live && Game.State(me.PlayerId) is { } state)
            {
                if (Modes.IsClassic) MiraBridge.Toast($"{RoleCatalog.Colored(state.Role)}: {RoleCatalog.Describe(state.Role)}", RoleCatalog.ColorOf(state.Role));
                else MiraBridge.Toast($"{Modes.Name(Modes.Current)}: {Modes.Describe(Modes.Current)}", Modes.Color(Modes.Current));
            }
            else MiraBridge.Toast($"Next game mode: {Modes.Name(Modes.Selected)}", Modes.Color(Modes.Selected));
        }
        if (Hotkeys.Pressed(Hotkeys.CopyInvite) && LobbyBoard.Code() != null)
        {
            GUIUtility.systemCopyBuffer = LobbyBoard.Invite();
            MiraBridge.Toast("Lobby invite copied.");
        }
        if (Hotkeys.Pressed(Hotkeys.Practice) && Practice.Computer && Guard.Live && MeetingHud.Instance == null) PracticeComputer.Open();
        if (Hotkeys.Pressed(Hotkeys.Banner))
        {
            RoleCatalog.HostBanner.Value = RoleCatalog.HostBanner.On ? 0f : 1f;
            MiraBridge.Toast($"Host banner {(RoleCatalog.HostBanner.On ? "on" : "off")}.");
        }
    }

    public static string PingExtra() => ModSettings.Current.Fps.Value ? $"  {Mathf.RoundToInt(fps)} FPS" : "";

    public static bool AutoPending => autoAt > 0f && !autoCancelled;

    public static void CancelAuto()
    {
        if (AutoPending) MiraBridge.Toast("Auto start is off for this lobby.");
        autoCancelled = true;
        autoAt = 0f;
    }

    public static void AutoStart(GameStartManager manager)
    {
        if (autoOwner != manager)
        {
            autoOwner = manager;
            autoAt = 0f;
            autoCancelled = false;
            lastCount = -1;
        }
        var settings = ModSettings.Current;
        if (!settings.AutoStart.Value || autoCancelled || GameData.Instance == null) { autoAt = 0f; return; }
        if (manager.startState != GameStartManager.StartingStates.NotStarting) return;

        var count = GameData.Instance.PlayerCount;
        var needed = Mathf.Clamp(Mathf.RoundToInt(settings.AutoStartPlayers.Value), manager.MinPlayers, Math.Max(manager.MinPlayers, BigLobbies.Capacity));
        if (count < needed)
        {
            if (autoAt > 0f && lastCount >= needed) MiraBridge.Toast("Auto start paused. Waiting for more players.");
            autoAt = 0f;
            lastCount = count;
            return;
        }
        lastCount = count;
        if (autoAt <= 0f)
        {
            var delay = Mathf.Clamp(settings.AutoStartDelay.Value, 5f, 60f);
            autoAt = Time.time + delay;
            Net.Broadcast($"Enough players joined. The game starts in {Mathf.RoundToInt(delay)} seconds.");
            return;
        }
        if (Time.time < autoAt) return;
        autoAt = 0f;
        Practice.Sync();
        manager.ReallyBegin(false);
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
internal static class QolPatch
{
    private static float nextError;

    public static void Postfix(HudManager __instance)
    {
        try { Qol.Update(__instance); }
        catch (Exception ex)
        {
            if (Time.time < nextError) return;
            nextError = Time.time + 5f;
            Plugin.Error("Qol", ex);
        }
    }
}

[RegisterEventContainer]
public static class ModEvents
{
    [RegisterEvent]
    public static void OnPlayerLeave(PlayerLeaveEvent e)
    {
        if (!Plugin.IsActive || !Net.IsHost || e.ClientData == null) return;
        LobbyMessages.Greeted.Remove(e.ClientData.Id);
        LobbyMessages.Waiting.Remove(e.ClientData.Id);
        if (Guard.Live && Game.Started) Game.Later(0.5f, () => Game.RefreshNames());
    }

    [RegisterEvent]
    public static void OnGameEnd(GameEndEvent e)
    {
        if (Plugin.IsActive) Visuals.EndScreen(e.EndGameManager);
    }

    [RegisterEvent]
    public static void OnSystemUpdate(UpdateSystemEvent e)
    {
        if (!Plugin.IsActive || e.Player == null || Sabotage.Allowed(e.SystemType, e.Player)) return;
        e.Cancel();
        if (ModSettings.Current.Alerts.Value) MiraBridge.Toast("Your role can't sabotage.", new Color(1f, 0.4f, 0.4f));
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
internal static class SkipWarningPatch
{
    public static void Postfix(GameStartManager __instance) => Guard.Run("SkipWarning", () =>
    {
        if (!Net.IsHost || !ModSettings.Current.SkipWarning.Value) return;
        if (__instance.startState == GameStartManager.StartingStates.NotStarting && __instance.GameSizePopup != null && __instance.GameSizePopup.activeSelf)
            __instance.ReallyBegin(false);
    });
}
