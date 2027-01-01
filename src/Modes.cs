using System.Collections;
using AmongUs.GameOptions;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace TheCustomRoles;

internal enum Mode
{
    Classic,
    FreeForAll,
    TaskRace,
    Infection,
    Chaos,
}

internal static class Modes
{
    public static Mode Current = Mode.Classic;
    public static Mode Selected => (Mode)RoleCatalog.Mode.Int;

    public static bool IsClassic => Current is Mode.Classic or Mode.Chaos;
    public static bool HasMeetings => IsClassic;

    public static string Name(Mode mode) => RoleCatalog.Mode.Choices![(int)mode];

    public static string Describe(Mode mode) => mode switch
    {
        Mode.FreeForAll => "Everyone has a kill button. Be the last player alive to win.",
        Mode.TaskRace => "Nobody can kill. Be the first to finish all your tasks to win.",
        Mode.Infection => "The infected turn crewmates into more infected. Crewmates win by finishing all tasks.",
        Mode.Chaos => "Classic roles with random roles for everyone and wild settings.",
        _ => "Custom roles with Crewmates, Impostors, and Neutrals.",
    };

    public static Color Color(Mode mode) => mode switch
    {
        Mode.FreeForAll => new Color(1f, 0.35f, 0.3f),
        Mode.TaskRace => new Color(0.4f, 1f, 0.5f),
        Mode.Infection => new Color(0.6f, 0.9f, 0.2f),
        Mode.Chaos => new Color(0.9f, 0.4f, 1f),
        _ => new Color(1f, 0.83f, 0.29f),
    };

    private sealed class Saved
    {
        public byte Map;
        public float Cooldown, Speed, CrewLight, ImpLight;
        public int Impostors, Common, Short, Long;
        public readonly List<(RoleTypes Role, int Count, int Chance)> Roles = new();
    }

    private static Saved? saved;
    private static int rotation = -1;

    public static bool Prepared => saved != null;
    public static bool Dleks;
    public static int ShipToLoad = -1;

    public static void Prepare()
    {
        Restore();
        Current = Practice.Computer ? Mode.Classic : Selected;
        var options = GameOptionsManager.Instance.currentNormalGameOptions;
        if (options == null) return;

        saved = new Saved
        {
            Map = options.MapId,
            Cooldown = options.KillCooldown,
            Speed = options.PlayerSpeedMod,
            CrewLight = options.CrewLightMod,
            ImpLight = options.ImpostorLightMod,
            Impostors = options.NumImpostors,
            Common = options.NumCommonTasks,
            Short = options.NumShortTasks,
            Long = options.NumLongTasks,
        };

        var choice = RoleCatalog.Map.Int;
        CustomMaps.Current = CustomMaps.For(choice);
        if (choice == CustomMaps.RandomChoice) CustomMaps.Current = CustomMaps.All[UnityEngine.Random.Range(0, CustomMaps.All.Length)];
        var map = CustomMaps.Current != null ? (byte)CustomMaps.Current.Base : choice switch
        {
            1 => (byte)UnityEngine.Random.Range(0, 6),
            2 => (byte)(rotation = (rotation + 1) % 6),
            3 => (byte)MapNames.Dleks,
            _ => options.MapId,
        };
        Dleks = map == (byte)MapNames.Dleks;
        ShipToLoad = CustomMaps.Current != null || choice is 1 or 2 or 3 ? (Dleks ? (int)MapNames.Dleks : map) : -1;
        WriteMap(options, Dleks ? (byte)MapNames.Skeld : map);

        switch (Current)
        {
            case Mode.FreeForAll:
                options.KillCooldown = RoleCatalog.ModeCooldown.Value;
                options.PlayerSpeedMod = RoleCatalog.ModeSpeed.Value;
                options.CrewLightMod = 1.5f;
                options.ImpostorLightMod = 1.5f;
                options.NumImpostors = 1;
                break;
            case Mode.TaskRace:
                options.PlayerSpeedMod = RoleCatalog.ModeSpeed.Value;
                options.CrewLightMod = 2f;
                options.NumImpostors = 1;
                options.NumCommonTasks = 1;
                options.NumShortTasks = 4;
                options.NumLongTasks = 1;
                break;
            case Mode.Infection:
                options.KillCooldown = RoleCatalog.ModeCooldown.Value;
                options.PlayerSpeedMod = RoleCatalog.ModeSpeed.Value;
                options.NumImpostors = 1;
                options.NumCommonTasks = 1;
                options.NumShortTasks = 3;
                options.NumLongTasks = 1;
                break;
            case Mode.Chaos:
                options.KillCooldown = UnityEngine.Random.Range(8, 26);
                if (RoleCatalog.ChaosSpeed.On) options.PlayerSpeedMod = UnityEngine.Random.Range(4, 11) * 0.25f;
                options.CrewLightMod = UnityEngine.Random.Range(2, 9) * 0.25f;
                options.NumCommonTasks = UnityEngine.Random.Range(0, 3);
                options.NumShortTasks = UnityEngine.Random.Range(1, 6);
                options.NumLongTasks = UnityEngine.Random.Range(0, 3);
                break;
        }

        CustomMaps.Apply(options);
        var live = GameOptionsManager.Instance.CurrentGameOptions?.TryCast<NormalGameOptionsV12>();
        if (live != null && live.Pointer != options.Pointer)
        {
            live.MapId = options.MapId;
            live.KillCooldown = options.KillCooldown;
            live.PlayerSpeedMod = options.PlayerSpeedMod;
            live.CrewLightMod = options.CrewLightMod;
            live.ImpostorLightMod = options.ImpostorLightMod;
            live.NumImpostors = options.NumImpostors;
            live.NumCommonTasks = options.NumCommonTasks;
            live.NumShortTasks = options.NumShortTasks;
            live.NumLongTasks = options.NumLongTasks;
        }
        if (CustomMaps.Current != null)
            Plugin.Instance.Log.LogInfo($"Custom map: {CustomMaps.Current.Name} on {(MapNames)ShipToLoad}");

        if (!IsClassic)
            foreach (var role in VanillaRoles.Roles)
            {
                saved.Roles.Add((role, options.RoleOptions.GetNumPerGame(role), options.RoleOptions.GetChancePerGame(role)));
                options.RoleOptions.SetRoleRate(role, 0, 0);
            }

        if (GameManager.Instance != null && GameManager.Instance.LogicOptions != null)
            GameManager.Instance.LogicOptions.SyncOptions();
    }

    public static void SaveSafely(NormalGameOptionsV12 target, Action save)
    {
        var map = target.MapId;
        var cooldown = target.KillCooldown;
        var speed = target.PlayerSpeedMod;
        var crew = target.CrewLightMod;
        var imp = target.ImpostorLightMod;
        var imps = target.NumImpostors;
        var common = target.NumCommonTasks;
        var shorts = target.NumShortTasks;
        var longs = target.NumLongTasks;
        var roles = new List<(RoleTypes Role, int Count, int Chance)>();
        var players = target.MaxPlayers;
        try
        {
            if (saved != null)
            {
                target.MapId = saved.Map;
                target.KillCooldown = saved.Cooldown;
                target.PlayerSpeedMod = saved.Speed;
                target.CrewLightMod = saved.CrewLight;
                target.ImpostorLightMod = saved.ImpLight;
                target.NumImpostors = saved.Impostors;
                target.NumCommonTasks = saved.Common;
                target.NumShortTasks = saved.Short;
                target.NumLongTasks = saved.Long;
                foreach (var (role, count, chance) in saved.Roles)
                {
                    roles.Add((role, target.RoleOptions.GetNumPerGame(role), target.RoleOptions.GetChancePerGame(role)));
                    target.RoleOptions.SetRoleRate(role, count, chance);
                }
            }
            if (target.MapId == (byte)MapNames.Dleks || target.MapId > (byte)MapNames.Fungle) target.MapId = (byte)MapNames.Skeld;
            if (target.MaxPlayers > BigLobbies.Vanilla) target.MaxPlayers = BigLobbies.Vanilla;
            save();
        }
        finally
        {
            target.MaxPlayers = players;
            target.MapId = map;
            target.KillCooldown = cooldown;
            target.PlayerSpeedMod = speed;
            target.CrewLightMod = crew;
            target.ImpostorLightMod = imp;
            target.NumImpostors = imps;
            target.NumCommonTasks = common;
            target.NumShortTasks = shorts;
            target.NumLongTasks = longs;
            foreach (var (role, count, chance) in roles) target.RoleOptions.SetRoleRate(role, count, chance);
        }
    }

    public static void CleanSavedOptions()
    {
        var manager = GameOptionsManager.Instance;
        if (manager == null) return;
        var host = manager.normalGameHostOptions;
        if (host == null) return;
        if (host.MapId != (byte)MapNames.Dleks && host.MapId <= (byte)MapNames.Fungle) return;
        host.MapId = (byte)MapNames.Skeld;
        manager.SaveNormalHostOptions();
        var current = manager.currentNormalGameOptions;
        if (current != null && current.MapId == (byte)MapNames.Dleks) current.MapId = (byte)MapNames.Skeld;
    }

    public static void Restore(bool sync = true)
    {
        Dleks = false;
        ShipToLoad = -1;
        CustomMaps.Clear();
        if (saved == null) return;
        var options = GameOptionsManager.Instance != null ? GameOptionsManager.Instance.currentNormalGameOptions : null;
        if (options != null)
        {
            options.MapId = saved.Map;
            options.KillCooldown = saved.Cooldown;
            options.PlayerSpeedMod = saved.Speed;
            options.CrewLightMod = saved.CrewLight;
            options.ImpostorLightMod = saved.ImpLight;
            options.NumImpostors = saved.Impostors;
            options.NumCommonTasks = saved.Common;
            options.NumShortTasks = saved.Short;
            options.NumLongTasks = saved.Long;
            foreach (var (role, count, chance) in saved.Roles) options.RoleOptions.SetRoleRate(role, count, chance);
            if (sync && GameManager.Instance != null && GameManager.Instance.LogicOptions != null && Net.IsHost)
                GameManager.Instance.LogicOptions.SyncOptions();
        }
        saved = null;
    }

    public static void WriteMap(NormalGameOptionsV12 options, byte map)
    {
        options.MapId = map;
        var manager = GameOptionsManager.Instance;
        var current = manager != null ? manager.CurrentGameOptions?.TryCast<NormalGameOptionsV12>() : null;
        if (current != null && current.Pointer != options.Pointer) current.MapId = map;
    }

    public static void Assign(List<PlayerControl> players, Dictionary<byte, RoleTypes> vanilla)
    {
        foreach (var player in players)
        {
            var state = Game.States[player.PlayerId];
            switch (Current)
            {
                case Mode.FreeForAll:
                    state.Role = CustomRole.SerialKiller;
                    if (vanilla[player.PlayerId] != RoleTypes.Crewmate) Net.SetRoleGlobal(player, RoleTypes.Crewmate);
                    break;
                case Mode.TaskRace:
                    state.Role = CustomRole.Crewmate;
                    if (vanilla[player.PlayerId] != RoleTypes.Crewmate) Net.SetRoleGlobal(player, RoleTypes.Crewmate);
                    break;
                case Mode.Infection:
                    var infected = state.Role == CustomRole.Impostor;
                    var basis = infected ? RoleTypes.Impostor : RoleTypes.Crewmate;
                    if (vanilla[player.PlayerId] != basis) Net.SetRoleGlobal(player, basis);
                    break;
            }
        }
    }

    public static string Label(PlayerControl player)
    {
        var state = Game.State(player.PlayerId);
        if (state == null) return "";
        return Current switch
        {
            Mode.FreeForAll => RoleCatalog.Paint(Color(Current), $"Fighter ({state.Progress} kills)"),
            Mode.TaskRace => RoleCatalog.Paint(Color(Current), $"Racer {Game.TaskText(player)}"),
            Mode.Infection => state.Role == CustomRole.Impostor
                ? RoleCatalog.Paint(Color(Current), "Infected")
                : RoleCatalog.Paint(RoleCatalog.TeamColor(RoleTeam.Crew), $"Survivor {Game.TaskText(player)}"),
            _ => "",
        };
    }

    public static Color PlayerColor(PlayerControl player) =>
        Current == Mode.Infection && Game.Role(player) != CustomRole.Impostor ? RoleCatalog.TeamColor(RoleTeam.Crew) : Color(Current);

    public static void Attack(PlayerControl killer, PlayerControl target)
    {
        var k = Game.State(killer.PlayerId);
        var t = Game.State(target.PlayerId);
        if (k == null || t == null) return;
        switch (Current)
        {
            case Mode.FreeForAll:
                if (Net.Protected(target))
                {
                    Net.Block(killer, target);
                    Game.Notify(target, "A Guardian Angel saved you!");
                    return;
                }
                k.Progress++;
                Game.RecordDeath(target, killer);
                Net.Kill(killer, target);
                Modes.CheckEnd();
                break;
            case Mode.Infection:
                if (k.Role != CustomRole.Impostor || t.Role == CustomRole.Impostor) return;
                if (Net.Protected(target))
                {
                    Net.Block(killer, target);
                    Game.Notify(target, "A Guardian Angel saved you!");
                    return;
                }
                t.Role = CustomRole.Impostor;
                Net.SetRoleGlobal(target, RoleTypes.Impostor);
                Net.Block(killer, target);
                Game.Later(0.3f, () =>
                {
                    if (!Net.Alive(target)) return;
                    if (target.AmOwner) target.SetKillTimer(GameManager.Instance.LogicOptions.GetKillCooldown());
                    else Net.Block(target, target);
                });
                Game.Notify(target, "You were infected!");
                GameData.Instance.RecomputeTaskCounts();
                Game.RefreshNames();
                break;
        }
    }

    public static void CheckEnd()
    {
        var alive = Net.AlivePlayers();
        if (alive.Count == 0) return;
        switch (Current)
        {
            case Mode.FreeForAll:
                if (alive.Count == 1 && Game.StartCount > 1) Game.EndMode(alive[0]);
                break;
            case Mode.TaskRace:
                foreach (var player in alive)
                {
                    var (done, total) = Game.Tasks(player);
                    if (total > 0 && done >= total)
                    {
                        Game.EndMode(player);
                        return;
                    }
                }
                if (alive.Count == 1 && Net.Players().Count > 1) Game.EndMode(alive[0]);
                break;
            case Mode.Infection:
                var data = GameData.Instance;
                if (data.TotalTasks > 0 && data.CompletedTasks >= data.TotalTasks)
                    Game.EndModeTeam(RoleTeam.Crew, GameOverReason.CrewmatesByTask, "Survivors win!");
                else if (alive.All(p => Game.Role(p) == CustomRole.Impostor))
                    Game.EndModeTeam(RoleTeam.Impostor, GameOverReason.ImpostorsByKill, "The Infected win!");
                else if (alive.All(p => Game.Role(p) != CustomRole.Impostor))
                    Game.EndModeTeam(RoleTeam.Crew, GameOverReason.CrewmatesByVote, "Survivors win!");
                break;
        }
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.FinallyBegin))]
internal static class FinallyBeginPatch
{
    public static void Prefix(GameStartManager __instance) => Guard.Run("FinallyBegin", () =>
    {
        if (Round.Allowed && __instance.startState == GameStartManager.StartingStates.Countdown)
        {
            Practice.Sync();
            Modes.Prepare();
        }
    });
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoStartGameHost))]
internal static class StartGameHostPatch
{
    public static void Prefix() => Guard.Run("StartGameHost", () =>
    {
        if (Round.Allowed && !Modes.Prepared) Modes.Prepare();
    });

    public static void Postfix(AmongUsClient __instance, ref Il2CppSystem.Collections.IEnumerator __result)
    {
        if (!Round.Allowed || __result == null) return;
        try
        {
            var ship = Modes.ShipToLoad;
            if (ship < 0 && Modes.Dleks) ship = (int)MapNames.Dleks;
            if (ship >= 0 && (__instance.ShipPrefabs == null || __instance.ShipPrefabs.Count <= ship)) ship = -1;
            __result = StartHost(__instance, __result, ship).WrapToIl2Cpp();
        }
        catch (Exception ex) { Plugin.Error("StartGameHost", ex); }
    }

    private static IEnumerator StartHost(AmongUsClient client, Il2CppSystem.Collections.IEnumerator original, int ship)
    {
        if (ship >= 0 && ShipStatus.Instance == null)
        {
            var started = false;
            try
            {
                if (LobbyBehaviour.Instance != null) LobbyBehaviour.Instance.Despawn();
                var options = GameOptionsManager.Instance != null ? GameOptionsManager.Instance.currentNormalGameOptions : null;
                if (options != null) Modes.WriteMap(options, ship == (int)MapNames.Dleks ? (byte)MapNames.Skeld : (byte)ship);
                client.ShipLoadingAsyncHandle = client.ShipPrefabs[ship].InstantiateAsync(null, false);
                started = true;
            }
            catch (Exception ex) { Plugin.Error("LoadMap", ex); }

            if (started)
            {
                yield return client.ShipLoadingAsyncHandle;
                try
                {
                    if (client != null && client.AmHost && ShipStatus.Instance == null && client.ShipLoadingAsyncHandle.IsValid())
                    {
                        var loaded = client.ShipLoadingAsyncHandle.Result;
                        client.ShipLoadingAsyncHandle = default;
                        var status = loaded != null ? loaded.GetComponent<ShipStatus>() : null;
                        if (status != null)
                        {
                            ShipStatus.Instance = status;
                            client.Spawn(status);
                        }
                    }
                }
                catch (Exception ex) { Plugin.Error("SpawnMap", ex); }
            }
        }
        while (original.MoveNext()) yield return original.Current;
        var limit = Time.realtimeSinceStartup + 15f;
        while (RoleStart.Running && !RoleStart.IntroStarted && Time.realtimeSinceStartup < limit) yield return null;
    }
}

[HarmonyPatch(typeof(Vent), nameof(Vent.UpdateArrows))]
internal static class DleksVentPatch
{
    public static bool Prefix(Vent __instance)
    {
        if (!Modes.Dleks || __instance.NearbyVents == null || __instance.Buttons == null) return true;
        return __instance.NearbyVents.Length <= __instance.Buttons.Length;
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.UpdateMapImage))]
internal static class MapImagePatch
{
    private static TextMeshPro? label;

    public static void Prefix(GameStartManager __instance, [HarmonyArgument(0)] ref MapNames map)
    {
        try
        {
            var custom = CustomMaps.Selected;
            if (custom != null) map = custom.Base == MapNames.Dleks ? MapNames.Skeld : custom.Base;
            else if (RoleCatalog.Map.Int == 3) map = MapNames.Dleks;
            if (__instance.AllMapIcons == null) return;
            foreach (var icon in __instance.AllMapIcons)
                if (icon != null && icon.Name == map) return;
            map = MapNames.Skeld;
        }
        catch (Exception ex) { Plugin.Error("MapPreview", ex); }
    }

    public static void Postfix(GameStartManager __instance) => Guard.Run("MapLabel", () =>
    {
        if (__instance.MapImage == null) return;
        var choice = RoleCatalog.Map.Int;
        var text = CustomMaps.Selected?.Name ?? choice switch
        {
            1 => "Random",
            2 => "Rotation",
            3 => "Dleks",
            _ => choice == CustomMaps.RandomChoice ? "Random custom" : "",
        };
        if (text.Length == 0)
        {
            if (label != null) label.gameObject.SetActive(false);
            return;
        }
        if (label == null || label.transform.parent != __instance.MapImage.transform)
        {
            var go = new GameObject("CustomMapLabel");
            go.transform.SetParent(__instance.MapImage.transform, false);
            go.transform.localPosition = new Vector3(0f, -0.55f, -1f);
            label = go.AddComponent<TextMeshPro>();
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 1.6f;
            label.color = Color.white;
            label.outlineWidth = 0.2f;
            label.outlineColor = Color.black;
        }
        label.gameObject.SetActive(true);
        label.text = text;
    });
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
internal static class LobbyRestorePatch
{
    public static void Prefix() => Guard.Run("LobbyRestore", () =>
    {
        Modes.Restore(false);
        var options = GameOptionsManager.Instance != null ? GameOptionsManager.Instance.currentNormalGameOptions : null;
        if (options != null && Net.IsHost && options.MapId == (byte)MapNames.Dleks) options.MapId = (byte)MapNames.Skeld;
    });
}

[HarmonyPatch(typeof(GameOptionsManager), nameof(GameOptionsManager.SaveNormalHostOptions))]
internal static class SaveHostOptionsPatch
{
    private static bool saving;

    public static bool Prefix(GameOptionsManager __instance)
    {
        if (saving || __instance.normalGameHostOptions == null) return true;
        saving = true;
        try
        {
            Modes.SaveSafely(__instance.normalGameHostOptions, () => __instance.SaveNormalHostOptions());
            return false;
        }
        catch (Exception ex)
        {
            Plugin.Error("SaveHostOptions", ex);
            return true;
        }
        finally { saving = false; }
    }
}

[HarmonyPatch(typeof(CreateGameMapPicker), nameof(CreateGameMapPicker.Initialize))]
internal static class CreateGamePatch
{
    public static void Prefix() => Guard.Run("CreateGame", () =>
    {
        Modes.Restore(false);
        Modes.CleanSavedOptions();
    });
}
