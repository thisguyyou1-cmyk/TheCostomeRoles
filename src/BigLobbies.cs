using AmongUs.GameOptions;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Hazel;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using InnerNet;
using UnityEngine;

namespace TheCustomRoles;

// Larger lobby support follows the approach of Overloaded (https://github.com/All-Of-Us-Mods/Overloaded),
// a fork of CrowdedMod. See THIRD_PARTY.md.
internal static class BigLobbies
{
    public const int Vanilla = 15;
    public const int Limit = 100;

    public static readonly (string Name, string Url)[] Regions =
    {
        ("Modded NA (MNA)", "https://aumods.org"),
        ("Modded EU (MEU)", "https://au-eu.duikbo.at"),
        ("Modded Asia (MAS)", "https://au-as.duikbo.at"),
    };

    private static ConfigEntry<string>? savedRegion;
    private static Il2CppStructArray<int>? maxImpostors, minPlayers, recImpostors, recCooldown, hnsMax, hnsMin;
    private static bool extended;
    private static int warned = int.MinValue;

    public static void Load(ConfigFile config) =>
        savedRegion = config.Bind("Internal", "ModdedRegion", "", "Last selected modded server.");

    public static bool IsOfficial(IRegionInfo? region)
    {
        if (region == null) return true;
        if (region.TranslateName is StringNames.ServerNA or StringNames.ServerEU or StringNames.ServerAS) return true;
        var servers = region.Servers;
        if (servers == null || servers.Length == 0) return true;
        foreach (var server in servers)
        {
            if (server == null) continue;
            var host = (server.Ip ?? "").ToLowerInvariant();
            if (host.Contains("among.us") || host.Contains("innersloth")) return true;
        }
        return false;
    }

    public static bool OfficialRegion => !ServerManager.InstanceExists || IsOfficial(ServerManager.Instance.CurrentRegion);

    public static bool Allowed
    {
        get
        {
            var client = AmongUsClient.Instance;
            if (client == null) return false;
            if (client.NetworkMode == NetworkModes.LocalGame) return true;
            return client.NetworkMode == NetworkModes.OnlineGame && !OfficialRegion;
        }
    }

    public static int Capacity
    {
        get
        {
            var logic = GameManager.Instance != null ? GameManager.Instance.LogicOptions : null;
            if (logic != null && logic.currentGameOptions != null) return logic.MaxPlayers;
            var options = GameOptionsManager.Instance != null ? GameOptionsManager.Instance.CurrentGameOptions : null;
            return options != null ? options.MaxPlayers : Vanilla;
        }
    }

    public static bool Crowded => Allowed && Capacity > Vanilla;

    public static int Wanted => Math.Clamp(RoleCatalog.LobbySize.Int, Vanilla, Limit);

    private static Il2CppStructArray<int> Extend(Il2CppStructArray<int> source, int fill)
    {
        var result = new Il2CppStructArray<int>(128);
        for (var i = 0; i < 128; i++) result[i] = i < source.Length ? source[i] : fill;
        return result;
    }

    public static void ExtendTables()
    {
        if (extended) return;
        maxImpostors = NormalGameOptionsV12.MaxImpostors;
        minPlayers = NormalGameOptionsV12.MinPlayers;
        recImpostors = NormalGameOptionsV12.RecommendedImpostors;
        recCooldown = NormalGameOptionsV12.RecommendedKillCooldown;
        hnsMax = HideNSeekGameOptionsV12.MaxImpostors;
        hnsMin = HideNSeekGameOptionsV12.MinPlayers;
        NormalGameOptionsV12.MaxImpostors = Extend(maxImpostors, maxImpostors[maxImpostors.Length - 1]);
        NormalGameOptionsV12.MinPlayers = Extend(minPlayers, 4);
        NormalGameOptionsV12.RecommendedImpostors = Extend(recImpostors, recImpostors[recImpostors.Length - 1]);
        NormalGameOptionsV12.RecommendedKillCooldown = Extend(recCooldown, recCooldown[recCooldown.Length - 1]);
        HideNSeekGameOptionsV12.MaxImpostors = Extend(hnsMax, hnsMax[hnsMax.Length - 1]);
        HideNSeekGameOptionsV12.MinPlayers = Extend(hnsMin, 4);
        extended = true;
    }

    public static void Unload()
    {
        var manager = GameOptionsManager.Instance;
        if (manager != null)
        {
            Clamp(manager.currentNormalGameOptions?.Cast<IGameOptions>());
            Clamp(manager.normalGameHostOptions?.Cast<IGameOptions>());
        }
        if (extended)
        {
            NormalGameOptionsV12.MaxImpostors = maxImpostors;
            NormalGameOptionsV12.MinPlayers = minPlayers;
            NormalGameOptionsV12.RecommendedImpostors = recImpostors;
            NormalGameOptionsV12.RecommendedKillCooldown = recCooldown;
            HideNSeekGameOptionsV12.MaxImpostors = hnsMax;
            HideNSeekGameOptionsV12.MinPlayers = hnsMin;
            extended = false;
        }
        RemoveRegions();
    }

    public static void Clamp(IGameOptions? options)
    {
        if (options != null && options.MaxPlayers > Vanilla) options.SetInt(Int32OptionNames.MaxPlayers, Vanilla);
    }

    public static void Apply(IGameOptions? options)
    {
        if (options == null) return;
        if (!Allowed || options.GameMode != GameModes.Normal)
        {
            Clamp(options);
            return;
        }
        var wanted = Wanted;
        if (wanted > Vanilla) options.SetInt(Int32OptionNames.MaxPlayers, wanted);
        else Clamp(options);
    }

    public static void Changed()
    {
        var client = AmongUsClient.Instance;
        if (client == null || !client.AmHost || LobbyBehaviour.Instance == null) return;
        var options = GameOptionsManager.Instance?.CurrentGameOptions;
        if (options == null) return;
        if (!Allowed)
        {
            if (Wanted > Vanilla) Warn(true);
            return;
        }
        if (client.NetworkMode == NetworkModes.OnlineGame)
        {
            if (PlayerControl.LocalPlayer != null)
                Net.Whisper(PlayerControl.LocalPlayer, $"Create a new lobby on this modded server to use {Wanted} players.");
            return;
        }
        Apply(options);
        var logic = GameManager.Instance != null ? GameManager.Instance.LogicOptions : null;
        if (logic != null)
        {
            Apply(logic.currentGameOptions);
            logic.SyncOptions();
        }
        if (GameStartManager.InstanceExists) GameStartManager.Instance.LastPlayerCount = -1;
    }

    public static void Warn(bool force = false)
    {
        var client = AmongUsClient.Instance;
        if (client == null || PlayerControl.LocalPlayer == null) return;
        if (!force && warned == client.GameId) return;
        warned = client.GameId;
        Net.Whisper(PlayerControl.LocalPlayer,
            "Official Among Us servers only allow 15 players. To use a bigger lobby, pick a Modded server (MNA, MEU, or MAS) when you create the game, or play in a local game.",
            "<#FFD54A>Bigger lobbies</color>");
    }

    private static bool Ours(IRegionInfo? region) => region != null && Regions.Any(r => r.Name == region.Name);

    public static void AddRegions()
    {
        if (!ServerManager.InstanceExists) return;
        var manager = ServerManager.Instance;
        if (manager.AvailableRegions == null) return;
        var list = manager.AvailableRegions.ToList();
        foreach (var (name, url) in Regions)
        {
            if (list.Any(r => r != null && (r.Name == name || (r.Servers != null && r.Servers.Any(s => s != null && s.Ip == url))))) continue;
            var server = new ServerInfo("Http-1", url, 443, false);
            var region = new StaticHttpRegionInfo(name, StringNames.NoTranslation, url, new Il2CppReferenceArray<ServerInfo>(new[] { server }), null);
            list.Add(region.Cast<IRegionInfo>());
        }
        manager.AvailableRegions = new Il2CppReferenceArray<IRegionInfo>(list.ToArray());
        var last = savedRegion?.Value ?? "";
        if (last.Length > 0 && manager.CurrentRegion?.Name != last)
        {
            var region = list.FirstOrDefault(r => r != null && r.Name == last);
            if (region != null) manager.SetRegion(region);
        }
    }

    private static void RemoveRegions()
    {
        if (!ServerManager.InstanceExists || ServerManager.Instance.AvailableRegions == null) return;
        var manager = ServerManager.Instance;
        var keep = manager.AvailableRegions.Where(r => !Ours(r)).ToArray();
        if (keep.Length == 0) return;
        var wasOurs = Ours(manager.CurrentRegion);
        manager.AvailableRegions = new Il2CppReferenceArray<IRegionInfo>(keep);
        if (wasOurs) manager.SetRegion(keep[0]);
    }

    public static bool SaveWithoutOurs(ServerManager manager)
    {
        var all = manager.AvailableRegions;
        if (all == null || !all.Any(Ours)) return true;
        var current = manager.CurrentRegion;
        var udp = manager.CurrentUdpServer;
        if (savedRegion != null) savedRegion.Value = Ours(current) ? current!.Name : "";
        var keep = all.Where(r => !Ours(r)).ToArray();
        if (keep.Length == 0) return false;
        try
        {
            manager.AvailableRegions = new Il2CppReferenceArray<IRegionInfo>(keep);
            if (Ours(current)) manager.CurrentRegion = keep[0];
            manager.SaveServers();
        }
        finally
        {
            manager.AvailableRegions = all;
            manager.CurrentRegion = current;
            manager.CurrentUdpServer = udp;
        }
        return false;
    }
}

[HarmonyPatch(typeof(ServerManager), nameof(ServerManager.LoadServers))]
internal static class AddRegionsPatch
{
    public static void Postfix() => Guard.Run("AddRegions", BigLobbies.AddRegions);
}

[HarmonyPatch(typeof(ServerManager), nameof(ServerManager.SaveServers))]
internal static class SaveRegionsPatch
{
    public static bool Prefix(ServerManager __instance) => Guard.Check("SaveRegions", () => BigLobbies.SaveWithoutOurs(__instance));
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.HostGame))]
internal static class HostCapacityPatch
{
    public static void Prefix([HarmonyArgument(0)] IGameOptions settings) => Guard.Run("HostCapacity", () =>
    {
        BigLobbies.ExtendTables();
        BigLobbies.Apply(settings);
    });
}

[HarmonyPatch(typeof(CreateGameOptions), nameof(CreateGameOptions.Confirm))]
internal static class ConfirmCapacityPatch
{
    public static void Prefix() => Guard.Run("ConfirmCapacity", () =>
    {
        BigLobbies.ExtendTables();
        BigLobbies.Clamp(GameOptionsManager.Instance?.GameHostOptions);
    });
}

[HarmonyPatch(typeof(CreateOptionsPicker), nameof(CreateOptionsPicker.Awake))]
internal static class PickerCapacityPatch
{
    public static void Prefix() => Guard.Run("PickerCapacity", () =>
    {
        BigLobbies.ExtendTables();
        BigLobbies.Clamp(GameOptionsManager.Instance?.GameHostOptions);
    });
}

[HarmonyPatch(typeof(NormalGameOptionsV12), nameof(NormalGameOptionsV12.AreInvalid))]
internal static class InvalidOptionsPatch
{
    public static bool Prefix(NormalGameOptionsV12 __instance, ref bool __result)
    {
        if (__instance.MaxPlayers <= BigLobbies.Vanilla || __instance.MaxPlayers > BigLobbies.Limit || !BigLobbies.Allowed) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.GetConnectionData))]
internal static class ModdedHandshakePatch
{
    private const ulong Magic = 0x72656163746f72;

    public static void Prefix(InnerNetClient __instance, [HarmonyArgument(0)] ref bool useDtlsLayout)
    {
        if (__instance.NetworkMode == NetworkModes.OnlineGame && !BigLobbies.OfficialRegion) useDtlsLayout = __instance.useDtls;
    }

    public static void Postfix(InnerNetClient __instance, ref Il2CppStructArray<byte> __result)
    {
        try
        {
            if (__instance.NetworkMode != NetworkModes.OnlineGame || BigLobbies.OfficialRegion) return;
            if (IL2CPPChainloader.Instance.Plugins.ContainsKey("gg.reactor.api")) return;
            var writer = new MessageWriter(1000);
            writer.Write(__result);
            writer.Write((Magic << 8) | 2UL);
            writer.WritePacked(1);
            writer.Write(Plugin.Id);
            writer.Write(Plugin.Version);
            writer.Write((ushort)((1 << 2) | (1 << 3)));
            __result = writer.ToByteArray(true);
            writer.Recycle();
        }
        catch (Exception ex) { Plugin.Error("Handshake", ex); }
    }
}

[HarmonyPatch(typeof(SecurityLogger), nameof(SecurityLogger.Awake))]
internal static class SecurityLoggerPatch
{
    public static void Postfix(SecurityLogger __instance) => Guard.Run("SecurityLogger", () =>
    {
        if (!BigLobbies.Crowded) return;
        __instance.Timers = new Il2CppStructArray<float>(128);
        if (SecurityLogger.hits.Length < 128) SecurityLogger.hits = new Il2CppReferenceArray<Collider2D>(128);
    });
}

[HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.UpdateAvailableColors))]
internal static class SharedColorsPatch
{
    public static bool Prefix(PlayerTab __instance)
    {
        if (!BigLobbies.Crowded) return true;
        __instance.AvailableColors.Clear();
        var local = PlayerControl.LocalPlayer;
        for (var i = 0; i < Palette.PlayerColors.Length; i++)
            if (local == null || local.CurrentOutfit.ColorId != i) __instance.AvailableColors.Add(i);
        return false;
    }
}

[HarmonyPatch(typeof(InnerNetServer), nameof(InnerNetServer.HandleNewGameJoin))]
internal static class LocalJoinPatch
{
    public static bool Prefix(InnerNetServer __instance, [HarmonyArgument(0)] InnerNetServer.Player client)
    {
        var count = __instance.Clients.Count;
        if (count < BigLobbies.Vanilla || count >= BigLobbies.Capacity) return true;
        __instance.Clients.Add(client);
        client.LimboState = LimboStates.PreSpawn;
        if (__instance.HostId == -1) __instance.HostId = __instance.Clients[0].Id;
        if (__instance.HostId == client.Id) client.LimboState = LimboStates.NotLimbo;
        var writer = MessageWriter.Get(SendOption.Reliable);
        try
        {
            __instance.WriteJoinedMessage(client, writer, true);
            client.Connection.Send(writer);
            __instance.BroadcastJoinMessage(client, writer);
        }
        catch (Exception ex) { Plugin.Error("LocalJoin", ex); }
        finally { writer.Recycle(); }
        return false;
    }
}

[HarmonyPatch(typeof(InnerNetServer), nameof(InnerNetServer.HandleRejoin))]
internal static class LocalRejoinPatch
{
    public static bool Prefix(InnerNetServer __instance, [HarmonyArgument(0)] InnerNetServer.Player client)
    {
        var count = __instance.Clients.Count;
        if (client.Id == __instance.HostId || count < BigLobbies.Vanilla - 1 || count >= BigLobbies.Capacity - 1) return true;
        __instance.Clients.Add(client);
        client.LimboState = LimboStates.WaitingForHost;
        var writer = MessageWriter.Get(SendOption.Reliable);
        try
        {
            writer.StartMessage(12);
            writer.Write(InnerNetServer.LocalGameId);
            writer.Write(client.Id);
            writer.EndMessage();
            client.Connection.Send(writer);
            __instance.BroadcastJoinMessage(client, writer);
        }
        catch (Exception ex) { Plugin.Error("LocalRejoin", ex); }
        finally { writer.Recycle(); }
        return false;
    }
}

internal static class Paging
{
    public const int PerPage = 15;

    public static int Step(int page, int pages)
    {
        if (!HudManager.InstanceExists) return page;
        var hud = HudManager.Instance;
        if ((hud.Chat != null && hud.Chat.IsOpenOrOpening) || (hud.GameMenu != null && hud.GameMenu.IsOpen)) return page;
        var scroll = Input.mouseScrollDelta.y;
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.LeftArrow) || scroll > 0f) page--;
        else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.RightArrow) || scroll < 0f) page++;
        return Mathf.Clamp(page, 0, Math.Max(0, pages - 1));
    }

    public static void Layout(IList<Transform> items, int page, Func<int, int, float, Vector3> place)
    {
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item == null) continue;
            var visible = i / PerPage == page;
            item.gameObject.SetActive(visible);
            if (!visible) continue;
            var slot = i % PerPage;
            item.localPosition = place(slot % 3, slot / 3, item.localPosition.z);
        }
    }
}

[HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
internal static class MeetingPagesPatch
{
    private static MeetingHud? owner;
    private static int page;
    private static bool dirty;

    public static void Dirty() => dirty = true;

    public static void Postfix(MeetingHud __instance)
    {
        var states = __instance.playerStates;
        if (states == null || states.Length <= Paging.PerPage) return;
        Guard.Run("MeetingPages", () =>
        {
            if (owner != __instance)
            {
                owner = __instance;
                page = 0;
                dirty = true;
            }
            var pages = (states.Length + Paging.PerPage - 1) / Paging.PerPage;
            var next = Paging.Step(page, pages);
            if (next != page || dirty)
            {
                page = next;
                dirty = false;
                var items = states.Where(s => s != null).OrderBy(s => s.AmDead ? 1 : 0).ThenBy(s => s.PlayerId.Value).Select(s => s.transform).ToList();
                Paging.Layout(items, page, (c, r, z) => __instance.VoteOrigin + new Vector3(__instance.VoteButtonOffsets.x * c, __instance.VoteButtonOffsets.y * r, z));
            }
            if (__instance.state is MeetingHud.MeetingStates.Animating or MeetingHud.MeetingStates.Proceeding || __instance.TimerText == null) return;
            var tag = $" (page {page + 1}/{pages}, scroll)";
            var text = __instance.TimerText.text ?? "";
            if (text.EndsWith(tag)) return;
            var cut = text.IndexOf(" (page ", StringComparison.Ordinal);
            __instance.TimerText.text = (cut >= 0 ? text[..cut] : text) + tag;
        });
    }
}

[HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.SortButtons))]
internal static class MeetingSortPatch
{
    public static void Postfix() => MeetingPagesPatch.Dirty();
}

[HarmonyPatch(typeof(VitalsMinigame), nameof(VitalsMinigame.Update))]
internal static class VitalsPagesPatch
{
    private static VitalsMinigame? owner;
    private static int page;

    public static void Postfix(VitalsMinigame __instance)
    {
        var vitals = __instance.vitals;
        if (vitals == null || vitals.Length <= Paging.PerPage) return;
        Guard.Run("VitalsPages", () =>
        {
            var fresh = owner != __instance;
            if (fresh) { owner = __instance; page = 0; }
            var next = Paging.Step(page, (vitals.Length + Paging.PerPage - 1) / Paging.PerPage);
            if (!fresh && next == page) return;
            page = next;
            Paging.Layout(vitals.Select(v => v.transform).ToList(), page,
                (c, r, z) => new Vector3(__instance.XStart + __instance.XOffset * c, __instance.YStart + __instance.YOffset * r, z));
        });
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
internal static class ShapeshiftPagesPatch
{
    private static ShapeshifterMinigame? owner;
    private static int page;

    public static void Postfix()
    {
        var current = Minigame.Instance;
        if (current == null) return;
        var game = current.TryCast<ShapeshifterMinigame>();
        if (game == null || game.potentialVictims == null || game.potentialVictims.Count <= Paging.PerPage) return;
        Guard.Run("ShapeshiftPages", () =>
        {
            var fresh = owner != game;
            if (fresh) { owner = game; page = 0; }
            var next = Paging.Step(page, (game.potentialVictims.Count + Paging.PerPage - 1) / Paging.PerPage);
            if (!fresh && next == page) return;
            page = next;
            Paging.Layout(game.potentialVictims.ToArray().Select(v => v.transform).ToList(), page,
                (c, r, z) => new Vector3(game.XStart + game.XOffset * c, game.YStart + game.YOffset * r, z));
        });
    }
}
