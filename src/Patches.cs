using AmongUs.GameOptions;
using HarmonyLib;
using Hazel;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using InnerNet;
using UnityEngine;

namespace TheCustomRoles;

internal static class Guard
{
    public static void Run(string where, Action action)
    {
        try { action(); }
        catch (Exception ex) { Plugin.Error(where, ex); }
    }

    public static bool Check(string where, Func<bool> action)
    {
        try { return action(); }
        catch (Exception ex)
        {
            Plugin.Error(where, ex);
            return true;
        }
    }

    public static bool Live => Game.Active && !Game.Ended && Net.IsHost;
}

[HarmonyPatch(typeof(VersionShower), nameof(VersionShower.Start))]
internal static class VersionPatch
{
    public static void Postfix(VersionShower __instance) =>
        Guard.Run("Version", () => __instance.text.text += $" - <color=#FFD54A>{Plugin.Name}</color> v{Plugin.Version}");
}

[HarmonyPatch(typeof(PingTracker), nameof(PingTracker.Update))]
internal static class PingPatch
{
    public static void Postfix(PingTracker __instance)
    {
        if (__instance.text != null) __instance.text.text += $"\n<color=#FFD54A>{Plugin.Name}</color>{Qol.PingExtra()}";
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
internal static class JoinPatch
{
    public static void Postfix() => Guard.Run("Join", () =>
    {
        Game.Reset();
        var id = AmongUsClient.Instance.GameId;
        if (id != VanillaRoles.LobbyId)
        {
            VanillaRoles.LobbyId = id;
            VanillaRoles.Pending = true;
            Game.LastResult = "";
            Game.LastSummary = "";
            LobbyMessages.Greeted.Clear();
            LobbyMessages.Waiting.Clear();
        }
    });
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected))]
internal static class DisconnectPatch
{
    public static void Postfix() => Guard.Run("Disconnect", () =>
    {
        Modes.Restore(false);
        RoleStart.Stop();
        LobbyBoard.Close();
        Game.Reset();
        RpcQueue.Clear();
        ChatQueue.Clear();
        LobbyMessages.Greeted.Clear();
        LobbyMessages.Waiting.Clear();
        EndQueue.Stop();
        VanillaRoles.LobbyId = int.MinValue;
    });
}

internal static class VanillaRoles
{
    public static bool Pending = true;
    public static int LobbyId = int.MinValue;

    public static readonly RoleTypes[] Roles =
    {
        RoleTypes.GuardianAngel, RoleTypes.Scientist, RoleTypes.Engineer, RoleTypes.Shapeshifter,
        RoleTypes.Noisemaker, RoleTypes.Phantom, RoleTypes.Tracker, RoleTypes.Detective,
        RoleTypes.Viper, RoleTypes.Judge, RoleTypes.SpiritGuide,
    };

    public static void Disable()
    {
        var manager = GameOptionsManager.Instance;
        if (manager == null || manager.CurrentGameOptions == null) return;
        if (manager.CurrentGameOptions.GameMode != GameModes.Normal) return;
        var options = manager.CurrentGameOptions.RoleOptions;
        if (options == null) return;
        foreach (var role in Roles) options.SetRoleRate(role, 0, 0);
        if (!Modes.Prepared) manager.GameHostOptions = manager.CurrentGameOptions;
        if (GameManager.Instance != null && GameManager.Instance.LogicOptions != null)
            GameManager.Instance.LogicOptions.SyncOptions();
    }
}

[HarmonyPatch(typeof(LobbyBehaviour), nameof(LobbyBehaviour.Start))]
internal static class LobbyStartPatch
{
    public static void Postfix()
    {
        Guard.Run("LobbyStart", () =>
        {
            Modes.Restore();
            Game.Reset();
            LobbyMessages.At = Time.time + 4f;
            if (Practice.Local && Net.IsHost && GameManager.Instance != null && GameManager.Instance.LogicOptions != null)
                BigLobbies.Apply(GameManager.Instance.LogicOptions.currentGameOptions);
        });
    }
}

internal static class LobbyMessages
{
    public const string Notice = "You are in a modded game running The Custom Roles. You will get a custom role when the game starts, and it will show above your name. Type /cmd myrole during a meeting to see your role privately.";

    public const string Discord = "discord.gg/KSGj48WcVa";
    public const string GitHub = "github.com/thisguyyou1-cmyk/TheCostomeRoles";
    public const string Links = "Join the Discord: " + Discord + "\nDownload this mod on GitHub: " + GitHub;

    private static string Greeting()
    {
        var mode = Modes.Selected;
        var text = mode == Mode.Classic
            ? Notice
            : $"You are in a modded game running The Custom Roles. Game mode: {Modes.Name(mode)}. {Modes.Describe(mode)}";
        if (CustomMaps.Selected is { } map) text += $"\nMap: {map.Name}. {map.Description}";
        return text + "\n" + Links;
    }

    public static float At;
    public static float NextCheck;
    public static readonly HashSet<int> Greeted = new();
    public static readonly Dictionary<int, float> Waiting = new();

    public static void Tick()
    {
        if (LobbyBehaviour.Instance == null)
        {
            At = 0f;
            Waiting.Clear();
            return;
        }
        if (PlayerControl.LocalPlayer == null || GameManager.Instance == null || !Net.IsHost) return;

        if (At > 0f)
        {
            if (Time.time < At) return;
            At = 0f;
            if (BigLobbies.Wanted > BigLobbies.Vanilla && !BigLobbies.Allowed && AmongUsClient.Instance.NetworkMode == NetworkModes.OnlineGame) BigLobbies.Warn();
            if (VanillaRoles.Pending)
            {
                VanillaRoles.Pending = false;
                if (RoleCatalog.DisableVanilla.On) VanillaRoles.Disable();
            }

            foreach (var player in Net.Players())
            {
                Greeted.Add(player.OwnerId);
                var name = player.Data.PlayerName ?? "";
                if (name.Contains('<') || name.Contains('\n'))
                {
                    var clean = name.Split('\n')[0];
                    var tag = clean.IndexOf('<');
                    if (tag >= 0) clean = clean[..tag];
                    if (clean.Trim().Length > 0) Net.SetNameGlobal(player, clean.Trim());
                }
            }
            if (RoleCatalog.ModNotice.On) Net.Broadcast(Greeting(), "<#FFD54A>Modded game: The Custom Roles</color>");

            if (Game.LastResult.Length > 0)
            {
                if (RoleCatalog.AnnounceResults.On)
                {
                    Net.Broadcast("Last game: " + Game.LastResult, RoleCatalog.Paint(Game.LastColor, Game.LastWinner));
                    Net.Broadcast(Game.LastSummary, "<#FFD54A>Last game's roles</color>");
                }
                Game.PreviousResult = Game.LastResult;
                Game.PreviousSummary = Game.LastSummary;
                Game.LastResult = "";
                Game.LastSummary = "";
            }
            return;
        }

        if (Time.time < NextCheck) return;
        NextCheck = Time.time + 1f;
        foreach (var player in Net.Players())
        {
            if (player.OwnerId < 0 || Greeted.Contains(player.OwnerId)) continue;
            if (!Waiting.TryGetValue(player.OwnerId, out var since))
            {
                Waiting[player.OwnerId] = Time.time;
                continue;
            }
            if (Time.time - since < 3f) continue;
            Waiting.Remove(player.OwnerId);
            Greeted.Add(player.OwnerId);
            if (RoleCatalog.ModNotice.On) Net.Whisper(player, Greeting(), "<#FFD54A>Modded game: The Custom Roles</color>");
        }
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoStartGame))]
internal static class StartGamePatch
{
    public static void Postfix() => Guard.Run("StartGame", () =>
    {
        Game.Reset();
        ChatQueue.Clear();
        RoleStart.Stop();
        SelectRolesPatch.Assigned.Clear();
        LobbyMessages.At = 0f;
    });
}

internal static class Round
{
    public static bool Allowed =>
        Net.IsHost && GameManager.Instance != null
        && AmongUsClient.Instance.NetworkMode != NetworkModes.FreePlay
        && GameOptionsManager.Instance.CurrentGameOptions != null
        && GameOptionsManager.Instance.CurrentGameOptions.GameMode == GameModes.Normal;
}

[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
internal static class SelectRolesPatch
{
    public static bool Selecting;
    public static readonly Dictionary<byte, RoleTypes> Assigned = new();

    public static void Prefix() => Guard.Run("SelectRolesPre", () =>
    {
        Assigned.Clear();
        Selecting = Round.Allowed;
        if (Selecting) RoleStart.Begin();
        if (Selecting && RoleCatalog.DisableVanilla.On && VanillaRoles.Pending)
        {
            VanillaRoles.Pending = false;
            VanillaRoles.Disable();
        }
    });

    public static void Postfix()
    {
        if (!Selecting) return;
        Selecting = false;
        Guard.Run("SelectRoles", () =>
        {
            if (Assigned.Count < Net.Players().Count) return;
            Game.Begin(Assigned);
        });
        Guard.Run("RoleStart", RoleStart.Publish);
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetRole))]
internal static class RecordRolePatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] RoleTypes roleType, [HarmonyArgument(1)] ref bool canOverride)
    {
        if (__instance == null) return true;
        if (SelectRolesPatch.Selecting)
        {
            SelectRolesPatch.Assigned[__instance.PlayerId] = roleType;
            if (RoleStart.Collecting && !RoleManager.IsGhostRole(roleType))
            {
                RoleStart.Collect(__instance, roleType);
                return false;
            }
            return true;
        }
        if (Guard.Live && !RoleManager.IsGhostRole(roleType)) canOverride = true;
        return true;
    }
}

[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SetRole))]
internal static class RecordLocalRolePatch
{
    public static void Prefix([HarmonyArgument(0)] PlayerControl targetPlayer, [HarmonyArgument(1)] RoleTypes roleType)
    {
        if (SelectRolesPatch.Selecting && targetPlayer != null && !SelectRolesPatch.Assigned.ContainsKey(targetPlayer.PlayerId))
            SelectRolesPatch.Assigned[targetPlayer.PlayerId] = roleType;
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.OnGameStart))]
internal static class HudStartPatch
{
    public static void Postfix() => IntroEndPatch.Postfix();
}

[HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.OnDestroy))]
internal static class IntroEndPatch
{
    public static void Postfix() => Guard.Run("IntroEnd", () =>
    {
        SelectRolesPatch.Selecting = false;
        if (Round.Allowed)
            foreach (var player in Net.Players()) player.roleAssigned = false;
        if (!Round.Allowed || Game.Ended || Game.Started || ShipStatus.Instance == null || LobbyBehaviour.Instance != null) return;
        if (!Game.Active) Game.Begin();
        Game.StartRound();
    });
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.FixedUpdate))]
internal static class TickPatch
{
    private static float nextError;

    public static void Postfix()
    {
        try
        {
            LobbyMessages.Tick();
            Guard.Run("LobbyBoard", LobbyBoard.Tick);
            Practice.Tick();
            EndQueue.Tick();
            ChatQueue.Tick();
            RpcQueue.Tick();
            if (!Game.Active && !Game.Ended && IntroCutscene.Instance != null && ShipStatus.Instance != null && Round.Allowed
                && Net.Players().All(p => p.Data.Role != null))
                Game.Begin(SelectRolesPatch.Assigned);
            if (Guard.Live)
            {
                if (!Game.Started) Visuals.UpdateIntro();
                Game.Tick();
                if (Game.Started)
                {
                    HostKill.Update();
                    Visuals.UpdateBanner();
                }
            }
        }
        catch (Exception ex)
        {
            if (Time.time < nextError) return;
            nextError = Time.time + 5f;
            Plugin.Error("Tick", ex);
        }
    }
}

internal static class HostKill
{
    public static void Keys(Rewired.Player? input)
    {
        if (input == null || !Guard.Live || !Game.Started || !HudManager.InstanceExists) return;
        var local = PlayerControl.LocalPlayer;
        if (!Net.Alive(local) || local.Data.Role == null || local.Data.Role.IsImpostor || !Game.HasDesyncKill(local)) return;
        var hud = HudManager.Instance;
        if (hud.Chat != null && hud.Chat.IsOpenOrOpening) return;
        if (input.GetButtonDown(RewiredConsts.Action.ActionSecondary) && hud.KillButton != null) hud.KillButton.DoClick();
        if (input.GetButtonDown(RewiredConsts.Action.UseVent) && Game.HostCanVent(local) && hud.ImpostorVentButton != null && hud.ImpostorVentButton.isActiveAndEnabled)
            hud.ImpostorVentButton.DoClick();
    }

    public static void Update()
    {
        var local = PlayerControl.LocalPlayer;
        if (!HudManager.InstanceExists || HudManager.Instance.KillButton == null) return;
        if (!Net.Alive(local) || !Game.HasDesyncKill(local))
        {
            if (local != null && local.Data != null && local.Data.IsDead && Game.HasDesyncKill(local) && HudManager.Instance.KillButton.gameObject.activeSelf)
            {
                HudManager.Instance.KillButton.ToggleVisible(false);
                if (HudManager.Instance.ImpostorVentButton != null) HudManager.Instance.ImpostorVentButton.ToggleVisible(false);
            }
            return;
        }
        if (Game.InMeeting || MeetingHud.Instance != null || ExileController.Instance != null || IntroCutscene.Instance != null) return;

        var hud = HudManager.Instance;
        if (hud.ReportButton != null && !hud.ReportButton.gameObject.activeInHierarchy) return;
        var button = hud.KillButton;
        if (local.Data.Role != null) local.Data.Role.CanUseKillButton = true;
        button.ToggleVisible(true);
        if (Game.HostCanVent(local) && local.Data.Role != null && hud.ImpostorVentButton != null)
        {
            local.Data.Role.CanVent = true;
            hud.ImpostorVentButton.ToggleVisible(true);
        }

        var range = GameManager.Instance.LogicOptions.GetKillDistance();
        PlayerControl? closest = null;
        var best = range;
        foreach (var other in Net.AlivePlayers())
        {
            if (other.PlayerId == local.PlayerId || other.inVent || other.inMovingPlat || other.onLadder || !other.Visible) continue;
            var from = local.GetTruePosition();
            var offset = other.GetTruePosition() - from;
            var distance = offset.magnitude;
            if (distance > best) continue;
            if (distance > 0.01f && PhysicsHelpers.AnyNonTriggersBetween(from, offset.normalized, distance, Constants.ShipAndObjectsMask)) continue;
            best = distance;
            closest = other;
        }

        if (button.currentTarget != null && button.currentTarget != closest)
            button.currentTarget.ToggleHighlight(false, RoleTeamTypes.Impostor);
        button.currentTarget = closest;
        if (closest != null)
        {
            closest.ToggleHighlight(true, RoleTeamTypes.Impostor);
            button.SetEnabled();
        }
        else button.SetDisabled();
    }
}

[HarmonyPatch(typeof(KeyboardJoystick), nameof(KeyboardJoystick.HandleHud))]
internal static class HostKillKeyPatch
{
    public static void Postfix() => Guard.Run("HostKillKey", () => HostKill.Keys(KeyboardJoystick.player));
}

[HarmonyPatch(typeof(ConsoleJoystick), nameof(ConsoleJoystick.HandleHUD))]
internal static class HostKillPadPatch
{
    public static void Postfix() => Guard.Run("HostKillPad", () => HostKill.Keys(ConsoleJoystick.player));
}

[HarmonyPatch(typeof(KillButton), nameof(KillButton.SetTarget))]
internal static class KillTargetPatch
{
    public static bool Prefix()
    {
        if (!Guard.Live || PlayerControl.LocalPlayer == null) return true;
        return !Game.HasDesyncKill(PlayerControl.LocalPlayer);
    }
}

[HarmonyPatch(typeof(KillButton), nameof(KillButton.DoClick))]
internal static class KillClickPatch
{
    public static bool Prefix(KillButton __instance)
    {
        var local = PlayerControl.LocalPlayer;
        if (!Guard.Live || local == null || !Game.HasDesyncKill(local)) return true;
        Guard.Run("KillClick", () =>
        {
            if (!__instance.isActiveAndEnabled || __instance.currentTarget == null || __instance.isCoolingDown) return;
            if (!Net.Alive(local) || !local.CanMove) return;
            local.CheckMurder(__instance.currentTarget);
        });
        return false;
    }
}

[HarmonyPatch(typeof(ChatController), nameof(ChatController.SendChat))]
internal static class LocalChatPatch
{
    public static bool Prefix(ChatController __instance) => Guard.Check("LocalChat", () =>
    {
        if (!Net.IsHost || PlayerControl.LocalPlayer == null) return true;
        if (__instance.quickChatField != null && __instance.quickChatField.visible) return true;
        var field = __instance.freeChatField;
        if (field == null || field.textArea == null) return true;
        var text = field.textArea.text;
        if (!Commands.TryHandle(PlayerControl.LocalPlayer, text)) return true;
        field.textArea.Clear();
        return false;
    });
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.HandleRpc))]
internal static class RemoteChatPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] byte callId, [HarmonyArgument(1)] MessageReader reader)
    {
        if (callId != (byte)RpcCalls.SendChat || !Net.IsHost || __instance == null || __instance.AmOwner) return true;
        var copy = MessageReader.Get(reader);
        try
        {
            var text = copy.ReadString();
            return !Commands.TryHandle(__instance, text);
        }
        catch (Exception ex)
        {
            Plugin.Error("RemoteChat", ex);
            return true;
        }
        finally
        {
            copy.Recycle();
        }
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CmdCheckMurder))]
internal static class CmdMurderPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
    {
        if (!Guard.Live) return true;
        __instance.CheckMurder(target);
        return false;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckMurder))]
internal static class MurderPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] PlayerControl target)
    {
        if (!Guard.Live) return true;
        Net.MurderSent = false;
        try { Combat.Attempt(__instance, target); }
        catch (Exception ex) { Plugin.Error("Murder", ex); }
        if (!Net.MurderSent) Guard.Run("CancelKill", () => Net.CancelKill(__instance, target));
        return false;
    }
}

internal static class Combat
{
    public static void Attempt(PlayerControl killer, PlayerControl target)
    {
        if (!Net.Alive(killer) || !Net.Alive(target) || killer.PlayerId == target.PlayerId) return;
        if (!Game.Started || Game.InMeeting || Game.AfterMeeting || MeetingHud.Instance != null || ExileController.Instance != null || IntroCutscene.Instance != null) return;
        if (target.inVent || target.inMovingPlat || target.onLadder || killer.inVent || killer.inMovingPlat || killer.onLadder) return;

        var k = Game.State(killer.PlayerId);
        var t = Game.State(target.PlayerId);
        if (k == null || t == null || !Game.CanKill(killer)) return;

        var range = GameManager.Instance.LogicOptions.GetKillDistance();
        if (Vector2.Distance(killer.GetTruePosition(), target.GetTruePosition()) > range + 1.5f) return;
        if (Time.time - k.LastAttack < 1f) return;
        k.LastAttack = Time.time;

        if (!Modes.IsClassic)
        {
            Modes.Attack(killer, target);
            return;
        }

        var kTeam = RoleCatalog.TeamOf(k.Role);
        var tTeam = RoleCatalog.TeamOf(t.Role);
        if (kTeam == RoleTeam.Impostor && tTeam == RoleTeam.Impostor) return;

        if (k.Role == CustomRole.Bounty && target.PlayerId != k.Target)
        {
            Kill(killer, killer);
            return;
        }

        var misfire = false;
        if (k.Role is CustomRole.Sheriff or CustomRole.Vigilante or CustomRole.Sprinter)
        {
            if (k.Uses <= 0)
            {
                Net.Block(killer, target);
                Game.Notify(killer, "You have no shots left.");
                return;
            }
            k.Uses--;
            var valid = tTeam == RoleTeam.Impostor || (tTeam == RoleTeam.Neutral && Game.Opt(k.Role, "killNeutrals").On);
            if (!valid)
            {
                if (k.Role == CustomRole.Sheriff && Game.Opt(k.Role, "misfireKillsTarget").On) misfire = true;
                else
                {
                    Kill(killer, killer);
                    return;
                }
            }
        }

        if (misfire)
        {
            try { Strike(killer, target, k, t); }
            finally { Kill(killer, killer); }
            return;
        }
        Strike(killer, target, k, t);
    }

    private static void Strike(PlayerControl killer, PlayerControl target, PlayerState k, PlayerState t)
    {

        var miner = k.Role == CustomRole.Miner;

        if (t.Role == CustomRole.Veteran && t.Uses > 0 && !(miner && Game.Opt(CustomRole.Miner, "veteran").On))
        {
            t.Uses--;
            Kill(target, killer);
            Game.Notify(target, "Your alert stopped an attacker!");
            return;
        }

        if (t.Role is CustomRole.Survivor or CustomRole.Opportunist or CustomRole.Guardian && t.Uses > 0)
        {
            t.Uses--;
            Net.Block(killer, target);
            Game.Notify(target, "Your shield blocked an attack!");
            Game.Notify(killer, "Your attack was blocked!");
            return;
        }

        if (!miner && Game.Shielded.Remove(target.PlayerId))
        {
            Net.Block(killer, target);
            Game.Notify(target, "A Medic shield saved you!");
            Game.Notify(killer, "Your attack was blocked!");
            return;
        }

        foreach (var pair in Game.Guarding.ToList())
        {
            if (pair.Value != target.PlayerId) continue;
            var guard = Net.Find(pair.Key);
            Game.Guarding.Remove(pair.Key);
            if (!Net.Alive(guard) || guard!.PlayerId == killer.PlayerId) continue;
            Kill(guard, guard);
            if (Game.Opt(CustomRole.Bodyguard, "killAttacker").On) Kill(guard, killer);
            else Net.Block(killer, target);
            Game.Notify(target, "A Bodyguard saved you!");
            return;
        }

        if (t.Role == CustomRole.Jinx)
        {
            if (Kill(killer, target)) Game.EndSolo(target);
            return;
        }

        var victimSpot = target.GetTruePosition();

        if (Net.Protected(target))
        {
            Net.Block(killer, target);
            Game.Notify(target, "A Guardian Angel saved you!");
            Game.Notify(killer, "Your attack was blocked!");
            return;
        }

        if (k.Role == CustomRole.Cleaner && k.Uses > 0)
        {
            k.Uses--;
            Game.RecordDeath(target, killer);
            Net.Exile(target);
            Net.Block(killer, killer);
            return;
        }

        if (k.Role == CustomRole.Vampire)
        {
            if (Game.Blasts.Any(b => b.Victim == target.PlayerId)) return;
            Game.Blasts.Add((target.PlayerId, killer.PlayerId, Time.time + Game.Opt(CustomRole.Vampire, "delay").Value));
            Net.Block(killer, killer);
            Game.Notify(killer, $"You bit {Net.Name(target)}.");
            return;
        }

        var killed = Kill(killer, target);

        if (killed && k.Role == CustomRole.Bounty)
        {
            Game.EndSolo(killer);
            return;
        }
        if (!killed) return;

        if (k.Role == CustomRole.Warper && k.Uses > 0 && ShipStatus.Instance != null && ShipStatus.Instance.AllVents.Length > 0)
        {
            k.Uses--;
            var vents = ShipStatus.Instance.AllVents;
            Vector2 spot = vents[UnityEngine.Random.Range(0, vents.Length)].transform.position;
            Game.Later(0.6f, () =>
            {
                if (Net.Alive(killer) && !killer.inVent && !Game.InMeeting && killer.NetTransform != null) killer.NetTransform.RpcSnapTo(spot);
            });
        }

        if (k.Role == CustomRole.Janitor && k.Uses > 0)
        {
            k.Uses--;
            Game.HiddenBodies.Add(target.PlayerId);
        }

        if (k.Role == CustomRole.Bomber && k.Uses > 0)
        {
            var radius = Game.Opt(CustomRole.Bomber, "radius").Value;
            var delay = Game.Opt(CustomRole.Bomber, "delay").Value;
            var caught = Net.AlivePlayers().Where(p => p.PlayerId != killer.PlayerId
                && Game.Team(p.PlayerId) != RoleTeam.Impostor
                && Vector2.Distance(p.GetTruePosition(), victimSpot) <= radius).ToList();
            if (caught.Count > 0)
            {
                k.Uses--;
                foreach (var p in caught) Game.Blasts.Add((p.PlayerId, killer.PlayerId, Time.time + delay));
            }
        }
    }

    private static bool Kill(PlayerControl killer, PlayerControl target)
    {
        if (!Net.Alive(target)) return false;
        if (Net.Protected(target))
        {
            Net.Block(killer, target);
            Game.Notify(target, "A Guardian Angel saved you!");
            Game.Notify(killer, "Your attack was blocked!");
            return false;
        }
        Game.RecordDeath(target, killer);
        Net.Kill(killer, target);
        return true;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.ReportDeadBody))]
internal static class ReportPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] NetworkedPlayerInfo target) => Guard.Check("Report", () =>
    {
        if (!Guard.Live) return true;
        if (!Modes.HasMeetings || !Game.Started || Game.AfterMeeting || !Net.Alive(__instance)) return false;
        if (Game.InMeeting || MeetingHud.Instance != null || ExileController.Instance != null) return false;
        if (target == null)
        {
            var host = PlayerControl.LocalPlayer;
            if (host != null && host.myTasks != null)
                foreach (var task in host.myTasks)
                    if (task != null && PlayerTask.TaskIsEmergency(task)) return true;
            Game.PrepareMeeting();
            return true;
        }
        if (Game.HiddenBodies.Contains(target.PlayerId)) return false;
        var state = Game.State(__instance.PlayerId);
        if (state is { Role: CustomRole.Vulture } && Net.Alive(__instance))
        {
            Game.HiddenBodies.Add(target.PlayerId);
            state.Progress++;
            if (state.Progress >= state.Uses) Game.EndSolo(__instance);
            else Game.RefreshTarget(__instance);
            return false;
        }
        if (state is { Role: CustomRole.Detective } && Game.State(target.PlayerId) is { } victim && victim.Killer != byte.MaxValue)
        {
            var killer = Net.Find(victim.Killer);
            if (killer != null && killer.Data != null)
            {
                var clue = $"Clue: the killer is the {RoleCatalog.NameOf(Game.Role(killer))}.";
                if (Game.Opt(CustomRole.Detective, "room").On) clue += $" They were last seen in {Game.RoomOf(killer)}.";
                var reporter = __instance;
                Game.Later(3.5f, () => { if (MeetingHud.Instance != null) Net.Whisper(reporter, clue); });
            }
        }
        Game.PrepareMeeting();
        return true;
    });
}

[HarmonyPatch(typeof(CrewmateRole), nameof(CrewmateRole.CanUse))]
internal static class HostVentPatch
{
    public static void Postfix([HarmonyArgument(0)] IUsable usable, ref bool __result)
    {
        if (__result || usable == null || !Guard.Live) return;
        if (usable.TryCast<Vent>() != null && Game.HostCanVent(PlayerControl.LocalPlayer)) __result = true;
    }
}

[HarmonyPatch(typeof(Vent), nameof(Vent.EnterVent))]
internal static class VentPatch
{
    public static void Postfix(Vent __instance, [HarmonyArgument(0)] PlayerControl pc) => Guard.Run("Vent", () =>
    {
        if (!Guard.Live || pc == null) return;
        var state = Game.State(pc.PlayerId);
        if (state == null) return;
        if (!CustomMaps.VentsAllowed && pc.MyPhysics != null)
        {
            pc.MyPhysics.RpcBootFromVent(__instance.Id);
            Game.Notify(pc, "Vents are locked on this map.");
            return;
        }
        var allowed = state.Role switch
        {
            CustomRole.Sheriff or CustomRole.Vigilante or CustomRole.Sprinter or CustomRole.Bounty => false,
            CustomRole.SerialKiller => Game.Opt(CustomRole.SerialKiller, "vent").On,
            CustomRole.Tinkerer => state.RoundUses-- > 0,
            _ => true,
        };
        if (!allowed && pc.MyPhysics != null) pc.MyPhysics.RpcBootFromVent(__instance.Id);
    });
}

internal static class Sabotage
{
    public static bool Allowed(SystemTypes type, PlayerControl player)
    {
        if (!Guard.Live || type != SystemTypes.Sabotage || player == null) return true;
        if (!Modes.IsClassic || CustomMaps.Current is { Sabotage: false }) return false;
        return Game.Team(player.PlayerId) == RoleTeam.Impostor;
    }
}

[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.UpdateSystem), typeof(SystemTypes), typeof(PlayerControl), typeof(byte))]
internal static class SabotagePatch
{
    public static bool Prefix([HarmonyArgument(0)] SystemTypes systemType, [HarmonyArgument(1)] PlayerControl player) =>
        Guard.Check("Sabotage", () => Sabotage.Allowed(systemType, player));
}

[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.UpdateSystem), typeof(SystemTypes), typeof(PlayerControl), typeof(MessageReader))]
internal static class SabotageReaderPatch
{
    public static bool Prefix([HarmonyArgument(0)] SystemTypes systemType, [HarmonyArgument(1)] PlayerControl player, [HarmonyArgument(2)] MessageReader reader) =>
        Guard.Check("SabotageReader", () =>
        {
            if (Sabotage.Allowed(systemType, player)) return true;
            reader.Recycle();
            return false;
        });
}

[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.CloseDoorsOfType))]
internal static class DoorsPatch
{
    public static bool Prefix() => !Guard.Live || CustomMaps.Triggering || (Modes.IsClassic && CustomMaps.Current is not { Doors: false });
}

[HarmonyPatch(typeof(GameData), nameof(GameData.CompleteTask))]
internal static class TaskPatch
{
    public static void Postfix([HarmonyArgument(0)] PlayerControl pc) => Guard.Run("Task", () =>
    {
        if (Guard.Live && pc != null) Game.OnTaskDone(pc);
    });
}

[HarmonyPatch(typeof(GameData), nameof(GameData.RecomputeTaskCounts))]
internal static class TaskCountPatch
{
    public static bool Prefix(GameData __instance) => Guard.Check("TaskCount", () =>
    {
        if (!Guard.Live) return true;
        __instance.TotalTasks = 0;
        __instance.CompletedTasks = 0;
        foreach (var info in __instance.AllPlayers)
        {
            if (info == null || info.Disconnected || info.Tasks == null) continue;
            if (Game.Team(info.PlayerId) != RoleTeam.Crew) continue;
            var owner = info.Object;
            if (!info.IsDead && owner != null && !owner.AmOwner && Game.HasDesyncKill(owner)) continue;
            if (Practice.IsBot(info.Object)) continue;
            foreach (var task in info.Tasks)
            {
                __instance.TotalTasks++;
                if (task.Complete) __instance.CompletedTasks++;
            }
        }
        return false;
    });
}

[HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
internal static class MeetingStartPatch
{
    public static void Prefix() => Guard.Run("MeetingStart", () =>
    {
        if (Guard.Live) Game.OnMeetingStart();
    });

    public static void Postfix(MeetingHud __instance) => Guard.Run("MeetingLabels", () =>
    {
        if (Guard.Live) Visuals.MeetingLabels(__instance);
    });
}

[HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.CheckForEndVoting))]
internal static class VotePatch
{
    public static bool Prefix(MeetingHud __instance)
    {
        if (!Guard.Live) return true;
        if (Game.VoteDone) return false;
        try
        {
            foreach (var area in __instance.playerStates)
            {
                if (area == null || area.AmDead || area.DidVote) continue;
                var player = Net.Find(area.PlayerId.Value);
                if (player != null && player.Data != null && !player.Data.Disconnected && !player.Data.IsDead) return false;
            }

            var states = new List<MeetingHud.VoterState>();
            var tally = new Dictionary<byte, int>();
            foreach (var area in __instance.playerStates)
            {
                if (area == null) continue;
                var voter = area.PlayerId.Value;
                var vote = area.VotedForId.Value;
                if (vote < PlayerVoteArea.DeadVote && !Net.Alive(Net.Find(vote))) vote = PlayerVoteArea.SkippedVote;
                if (area.AmDead && vote < PlayerVoteArea.DeadVote) vote = PlayerVoteArea.DeadVote;
                foreach (var swap in Game.Swaps)
                {
                    if (vote == swap.A) vote = swap.B;
                    else if (vote == swap.B) vote = swap.A;
                }

                var weight = Game.Role(voter) == CustomRole.Mayor ? Game.Opt(CustomRole.Mayor, "votes").Int : 1;
                var counts = vote != PlayerVoteArea.HasNotVoted && vote != PlayerVoteArea.MissedVote && vote != PlayerVoteArea.DeadVote;
                if (!counts)
                {
                    states.Add(new MeetingHud.VoterState { VoterId = voter, VotedForId = vote });
                    continue;
                }
                for (var i = 0; i < weight; i++)
                    states.Add(new MeetingHud.VoterState { VoterId = voter, VotedForId = vote });
                tally[vote] = tally.GetValueOrDefault(vote) + weight;
            }

            foreach (var id in tally.Keys.ToList())
                if (id < PlayerVoteArea.DeadVote && Game.Role(id) == CustomRole.Politician)
                    tally[id] = Math.Max(0, tally[id] - Game.Opt(CustomRole.Politician, "reduce").Int);

            var best = byte.MaxValue;
            var max = 0;
            var tie = false;
            foreach (var pair in tally)
            {
                if (pair.Value > max) { best = pair.Key; max = pair.Value; tie = false; }
                else if (pair.Value == max && max > 0) tie = true;
            }

            NetworkedPlayerInfo? exiled = tie || best >= PlayerVoteArea.DeadVote ? null : GameData.Instance.GetPlayerById(best);
            var overruled = false;
            ushort nonce = 0;
            if (__instance.TryGetWinningOverrule(out var rule, out var judge, out var target) && target != null)
            {
                overruled = true;
                nonce = rule.OverruleNonce;
                exiled = Game.Team(target.PlayerId) == RoleTeam.Crew ? judge : target;
            }

            if (exiled != null && Game.State(exiled.PlayerId) is { Role: CustomRole.Escapist, Uses: > 0 } escapist)
            {
                escapist.Uses--;
                exiled = null;
                overruled = false;
                nonce = 0;
            }

            Game.VoteDone = true;
            Game.PendingExile = exiled != null ? exiled.PlayerId : byte.MaxValue;
            if (exiled != null) OnExiled(exiled.PlayerId);
            __instance.RpcVotingComplete(new Il2CppStructArray<MeetingHud.VoterState>(states.ToArray()), exiled, tie, overruled, nonce);
            return false;
        }
        catch (Exception ex)
        {
            Plugin.Error("Vote", ex);
            return true;
        }
    }

    private static void OnExiled(byte id)
    {
        var player = Net.Find(id);
        if (player == null) return;
        var role = Game.Role(id);
        var name = Net.Name(id);
        var roleName = RoleCatalog.NameOf(role);
        var text = "";

        if (role == CustomRole.Jester)
        {
            Game.ExileWinner = id;
            text = $"{name} was the {RoleCatalog.Colored(role)}!\n{RoleCatalog.Colored(role, "The Jester wins!")}";
        }
        else
        {
            foreach (var other in Net.AlivePlayers())
            {
                if (Game.State(other.PlayerId) is not { Role: CustomRole.Executioner } state || state.Target != id) continue;
                Game.ExileWinner = other.PlayerId;
                text = $"{name} was ejected.\n{RoleCatalog.Colored(CustomRole.Executioner, "The Executioner wins!")}";
                break;
            }
        }

        if (text.Length == 0 && RoleCatalog.EjectText.On && GameManager.Instance.LogicOptions.GetConfirmImpostor())
            text = $"{name} was the {RoleCatalog.Colored(role, roleName)}.";

        Game.EjectionText = text;
    }
}

[HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.RpcClose))]
internal static class MeetingClosePatch
{
    public static void Prefix() => Guard.Run("MeetingClose", () =>
    {
        if (!Guard.Live || Game.EjectionText.Length == 0 || Game.PendingExile == byte.MaxValue) return;
        var player = Net.Find(Game.PendingExile);
        if (player == null || player.Data == null) return;
        Net.SetNameGlobal(player, Game.EjectionText + "<size=0>");
        RpcQueue.FlushNow();
    });
}

[HarmonyPatch(typeof(ExileController), nameof(ExileController.Begin))]
internal static class ExileTextPatch
{
    public static void Postfix(ExileController __instance, [HarmonyArgument(0)] ExileController.InitProperties init) => Guard.Run("ExileText", () =>
    {
        if (!Guard.Live || Game.EjectionText.Length == 0 || init == null || init.outfit == null) return;
        __instance.completeString = Game.EjectionText;
    });
}

[HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.OnDestroy))]
internal static class MeetingEndPatch
{
    public static void Postfix() => Guard.Run("MeetingEnd", () =>
    {
        if (!Guard.Live) return;
        Game.OnMeetingEnd();
        if (Game.ExileWinner == byte.MaxValue) Game.GuardBlackout();
        Game.Later(1f, WaitForExile);
    });

    private static void WaitForExile()
    {
        if (!Guard.Live) return;
        if (ExileController.Instance != null)
        {
            Game.Later(0.5f, WaitForExile);
            return;
        }
        Game.AfterExile();
    }
}

[HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.CheckEndCriteria))]
internal static class EndCriteriaPatch
{
    public static bool Prefix() => Guard.Check("EndCriteria", () =>
    {
        if (!Game.Active || !Net.IsHost) return true;
        if (Game.Ended) return false;
        Game.CheckEnd();
        return false;
    });
}

[HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.EndGameForSabotage))]
internal static class SabotageEndPatch
{
    public static bool Prefix() => Guard.Check("SabotageEnd", () =>
    {
        if (!Game.Active || !Net.IsHost) return true;
        if (Modes.IsClassic) Game.EndTeam(RoleTeam.Impostor, GameOverReason.ImpostorsBySabotage);
        return false;
    });
}

[HarmonyPatch(typeof(GameManager), nameof(GameManager.CheckEndGameViaTasks))]
internal static class TaskEndPatch
{
    public static bool Prefix(ref bool __result)
    {
        if (!Game.Active || !Net.IsHost) return true;
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.IsGameOverDueToDeath))]
internal static class BlackoutPatch
{
    public static void Postfix(ref bool __result)
    {
        if (Game.Active) __result = false;
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameEnd))]
internal static class GameEndPatch
{
    public static void Postfix() => Guard.Run("GameEnd", () =>
    {
        Modes.Restore(false);
        RoleStart.Stop();
        Game.Active = false;
        Game.Ended = true;
        Visuals.ClearBanner();
        Game.Scheduled.Clear();
        RpcQueue.Clear();
        ChatQueue.Clear();
        EndQueue.Stop();
    });
}

