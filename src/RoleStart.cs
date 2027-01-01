using System.Collections;
using AmongUs.GameOptions;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using Hazel;
using UnityEngine;

namespace TheCustomRoles;

/// <summary>
/// Hands out the starting roles in a way that still lets the mod change them later in the game.
/// </summary>
internal static class RoleStart
{
    private static readonly Dictionary<byte, RoleTypes> Pending = new();
    private static readonly Dictionary<byte, RoleTypes> Published = new();
    private static int generation;

    public static bool Collecting;
    public static bool Masked;
    public static bool Running;
    public static bool IntroStarted;
    private static bool holdTasks;

    public static void Begin()
    {
        generation++;
        Pending.Clear();
        Masked = false;
        Running = false;
        IntroStarted = false;
        holdTasks = false;
        Published.Clear();
        Collecting = true;
    }

    public static void Collect(PlayerControl player, RoleTypes role) => Pending[player.PlayerId] = role;

    public static bool Redirect(PlayerControl player, RoleTypes role)
    {
        if (!Collecting || !Pending.ContainsKey(player.PlayerId)) return false;
        Pending[player.PlayerId] = role;
        return true;
    }

    public static void Stop()
    {
        generation++;
        Collecting = false;
        Masked = false;
        Running = false;
        holdTasks = false;
        Pending.Clear();
        Published.Clear();
    }

    public static void Publish()
    {
        if (!Collecting) return;
        Collecting = false;
        var client = AmongUsClient.Instance;
        var host = PlayerControl.LocalPlayer;
        var roles = new Dictionary<byte, RoleTypes>(Pending);
        Pending.Clear();
        Published.Clear();
        foreach (var pair in roles) Published[pair.Key] = pair.Value;
        if (client == null || host == null || roles.Count == 0) return;

        var players = Net.Players().Where(p => roles.ContainsKey(p.PlayerId)).ToList();
        foreach (var player in players)
        {
            if (player.PlayerId == host.PlayerId) continue;
            Apply(player, roles[player.PlayerId]);
            Send(player, roles[player.PlayerId]);
        }
        RpcQueue.FlushNow();

        var hostRole = roles.TryGetValue(host.PlayerId, out var mine) ? mine : RoleTypes.Crewmate;
        Running = true;
        holdTasks = true;
        client.StartCoroutine(Finish(generation, hostRole).WrapToIl2Cpp());
    }

    public static bool HoldTasks => holdTasks;

    private static bool Current(int id) =>
        id == generation && Net.IsHost && ShipStatus.Instance != null && GameData.Instance != null && PlayerControl.LocalPlayer != null;

    private static IEnumerator Finish(int id, RoleTypes hostRole)
    {
        yield return null;
        if (!Current(id)) yield break;

        var remote = Net.Players().Any(p => !p.AmOwner && p.OwnerId >= 0);
        var online = AmongUsClient.Instance.NetworkMode == NetworkModes.OnlineGame;
        if (remote)
        {
            var wait0 = Time.realtimeSinceStartup + (online ? 1f : 0.5f);
            while (Time.realtimeSinceStartup < wait0) yield return null;
            if (!Current(id)) yield break;
            Masked = true;
            Guard.Run("RoleStartMask", SendAllData);
            var wait1 = Time.realtimeSinceStartup + (online ? 3f : 1.5f);
            while (Time.realtimeSinceStartup < wait1) yield return null;
            if (!Current(id)) yield break;
        }

        Guard.Run("RoleStartIntro", () =>
        {
            var host = PlayerControl.LocalPlayer;
            Apply(host, hostRole);
            if (remote)
            {
                // Resend while players look disconnected so the intro starts
                // without locking roleAssigned. Later role changes still apply.
                foreach (var player in Net.Players())
                    if (Published.TryGetValue(player.PlayerId, out var role))
                        Send(player, role);
                RpcQueue.FlushNow();
            }
            foreach (var player in Net.Players())
            {
                player.roleAssigned = false;
                PlayerNameColor.Set(player);
            }
            var hud = HudManager.Instance;
            hud.StartCoroutine(hud.CoShowIntro());
            hud.HideGameLoader();
        });
        IntroStarted = true;

        if (remote)
        {
            var wait2 = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < wait2) yield return null;
            if (id != generation) yield break;
            Masked = false;
            if (Current(id)) Guard.Run("RoleStartRestore", SendAllData);
        }
        if (id != generation) yield break;
        Running = false;
        if (holdTasks)
        {
            holdTasks = false;
            if (Current(id)) Guard.Run("RoleStartTasks", () => ShipStatus.Instance.Begin());
        }
    }

    private static void Apply(PlayerControl player, RoleTypes role)
    {
        if (player.Data.Role != null) player.Data.Role.OnRoleSet();
        player.roleAssigned = false;
        player.StartCoroutine(player.CoSetRole(role, true));
    }

    private static void Send(PlayerControl player, RoleTypes role) =>
        RpcQueue.Add(-1, player.NetId, RpcCalls.SetRole, 8, w =>
        {
            w.Write((ushort)role);
            w.Write(true);
        });

    private static void SendAllData()
    {
        var client = AmongUsClient.Instance;
        var limit = Math.Max(1, client.GetMaxMessagePackingLimit());
        MessageWriter? writer = null;
        var count = 0;

        void Flush()
        {
            if (writer == null) return;
            writer.EndMessage();
            client.SendOrDisconnect(writer);
            writer.Recycle();
            writer = null;
            count = 0;
        }

        foreach (var info in GameData.Instance.AllPlayers)
        {
            if (info == null || info.Role == null) continue;
            if (writer != null && (writer.Length > 500 || count >= limit)) Flush();
            if (writer == null)
            {
                writer = MessageWriter.Get(SendOption.Reliable);
                writer.StartMessage(5);
                writer.Write(client.GameId);
            }
            writer.StartMessage(1);
            writer.WritePacked(info.NetId);
            info.Serialize(writer, false);
            writer.EndMessage();
            count++;
        }
        Flush();
    }
}

[HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.Serialize))]
internal static class RoleStartMaskPatch
{
    private static bool previous;
    private static bool active;

    public static void Prefix(NetworkedPlayerInfo __instance)
    {
        active = RoleStart.Masked;
        if (!active) return;
        previous = __instance.Disconnected;
        __instance.Disconnected = true;
    }

    public static void Finalizer(NetworkedPlayerInfo __instance)
    {
        if (!active) return;
        __instance.Disconnected = previous;
        active = false;
    }
}

[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Begin))]
internal static class RoleStartTasksPatch
{
    public static bool Prefix() => !RoleStart.HoldTasks;
}
