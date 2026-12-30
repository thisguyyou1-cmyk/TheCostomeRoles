using AmongUs.GameOptions;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using InnerNet;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal static class Practice
{
    private const string Prefix = "Bot ";
    private static float nextCheck;
    private static bool warned;
    public static bool EndGameAllowed;

    public static bool Enabled => RoleCatalog.PracticeBots.On;
    public static bool Local => AmongUsClient.Instance != null && AmongUsClient.Instance.NetworkMode == NetworkModes.LocalGame;
    public static bool Active => Enabled && Local && Net.IsHost;
    public static bool Computer => RoleCatalog.PracticeComputer.On && Local && Net.IsHost;

    public static bool IsBot(PlayerControl? player) => player != null && (player.isDummy || player.OwnerId < 0);

    public static void Tick()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 1f;
        if (LobbyBehaviour.Instance == null || !Net.IsHost || PlayerControl.LocalPlayer == null || GameData.Instance == null) return;

        if (!Local)
        {
            var any = Enabled || RoleCatalog.PracticeComputer.On;
            if (any && !warned && LobbyMessages.At <= 0f)
            {
                warned = true;
                Warn();
            }
            if (!any) warned = false;
            return;
        }

        if (GameStartManager.InstanceExists && GameStartManager.Instance.startState != GameStartManager.StartingStates.NotStarting) return;
        Sync();
    }

    public static void Warn()
    {
        var text = "Bots can't be added to online lobbies because the Among Us servers block them. Use Play > Local to play with bots.";
        if (PlayerControl.LocalPlayer != null) Net.Whisper(PlayerControl.LocalPlayer, text, "<#FF6666>Bots unavailable</color>");
        MiraBridge.Toast("Bots only work in a local lobby.", new Color(1f, 0.4f, 0.4f));
    }

    public static void Sync()
    {
        if (!Local || !Net.IsHost || GameData.Instance == null || PlayerControl.LocalPlayer == null) return;
        var bots = Net.Players().Where(IsBot).ToList();
        if (!Enabled && bots.Count == 0) return;
        var wanted = Enabled ? RoleCatalog.BotCount.Int : 0;
        var real = Net.Players().Count - bots.Count;
        wanted = Math.Min(wanted, Math.Max(15, BigLobbies.Capacity) - real);

        while (bots.Count > wanted)
        {
            var bot = bots[^1];
            bots.RemoveAt(bots.Count - 1);
            Remove(bot);
        }
        for (var i = bots.Count; i < wanted; i++)
        {
            try
            {
                if (!Spawn(i)) break;
            }
            catch (Exception ex)
            {
                Plugin.Error("SpawnBot", ex);
                break;
            }
        }
    }

    private static bool Spawn(int index)
    {
        var client = AmongUsClient.Instance;
        var id = GameData.Instance.GetAvailableId();
        if (id < 0 || id >= Math.Max(15, BigLobbies.Capacity)) return false;

        var used = Net.Players().Select(p => p.Data.DefaultOutfit.ColorId).ToHashSet();
        var color = Enumerable.Range(0, CustomColors.VanillaCount).FirstOrDefault(c => !used.Contains(c));
        var name = Prefix + id;

        var bot = Object.Instantiate(client.PlayerPrefab);
        bot.PlayerId = (byte)id;
        bot.isDummy = true;
        var data = GameData.Instance.AddDummy(bot);

        var outfit = data.DefaultOutfit;
        outfit.PlayerName = name;
        outfit.ColorId = color;
        outfit.HatId = HatData.EmptyId;
        outfit.PetId = PetData.EmptyId;
        outfit.SkinId = SkinData.EmptyId;
        outfit.VisorId = VisorData.EmptyId;
        outfit.NamePlateId = NamePlateData.EmptyId;
        data.PlayerLevel = 0;

        client.Spawn(data, -2, SpawnFlags.None);
        client.Spawn(bot, -2, SpawnFlags.None);
        bot.isDummy = true;

        bot.SetName(name);
        bot.SetColor(color);
        bot.SetHat(HatData.EmptyId, color);
        bot.SetPet(PetData.EmptyId, color);
        bot.SetSkin(SkinData.EmptyId, color);
        bot.SetVisor(VisorData.EmptyId, color);
        bot.SetNamePlate(NamePlateData.EmptyId);
        bot.SetLevel(0);
        data.RpcSetTasks(new Il2CppStructArray<byte>(0));
        data.MarkDirty();

        var behaviour = bot.GetComponent<DummyBehaviour>();
        if (behaviour != null) behaviour.enabled = true;

        Vector2 host = PlayerControl.LocalPlayer.transform.position;
        var spot = host + new Vector2(((index % 5) - 2) * 0.6f, -0.8f - (index / 5) * 0.5f);
        bot.transform.position = spot;
        if (bot.NetTransform != null) bot.NetTransform.SnapTo(spot);
        Plugin.Instance.Log.LogInfo($"Spawned practice bot {name}.");
        return true;
    }

    public static void RemoveAll()
    {
        foreach (var bot in Net.Players().Where(IsBot)) Remove(bot);
    }

    private static void Remove(PlayerControl bot)
    {
        var id = bot.PlayerId;
        var data = bot.Data;
        PlayerControl.AllPlayerControls.Remove(bot);
        bot.Despawn();
        if (data != null) AmongUsClient.Instance.Despawn(data);
        GameData.Instance.RemovePlayer(id);
    }

    public static void PlaceBots()
    {
        var ship = ShipStatus.Instance;
        if (!Active || ship == null) return;
        var spots = new List<Vector2>();
        if (ship.DummyLocations != null)
            foreach (var t in ship.DummyLocations) if (t != null) spots.Add(t.position);
        if (spots.Count == 0 && ship.AllVents != null)
            foreach (var v in ship.AllVents) if (v != null) spots.Add(v.transform.position);
        if (spots.Count == 0) return;
        var i = 0;
        foreach (var bot in Net.AlivePlayers().Where(IsBot))
        {
            var spot = spots[i++ % spots.Count];
            bot.transform.position = spot;
            if (bot.NetTransform != null) bot.NetTransform.SnapTo(spot);
        }
    }

    public static void SetRole(PlayerControl player, CustomRole role)
    {
        if (!Guard.Live || player == null || player.Data == null) return;
        if (player.Data.IsDead) Revive(player);
        if (Game.State(player.PlayerId) == null) Game.States[player.PlayerId] = new PlayerState();

        Game.Guarding.Remove(player.PlayerId);
        Game.InitState(player, role);
        var basis = RoleCatalog.TeamOf(role) == RoleTeam.Impostor ? RoleTypes.Impostor : RoleTypes.Crewmate;
        player.roleAssigned = false;
        Net.SetRoleGlobal(player, basis);

        Game.Later(0.3f, () =>
        {
            if (!Net.Alive(player)) return;
            Game.UnlockFinished(player);
            Game.ApplyView(player);
            if (player.AmOwner)
            {
                if (HudManager.InstanceExists && HudManager.Instance.KillButton != null && !Game.CanKill(player))
                    HudManager.Instance.KillButton.ToggleVisible(false);
                Game.Notify(player, $"You are now the {RoleCatalog.NameOf(role)}");
            }
            GameData.Instance.RecomputeTaskCounts();
            Game.RefreshNames(true);
        });
    }

    public static void Revive(PlayerControl player)
    {
        if (player == null || player.Data == null || !player.Data.IsDead) return;
        player.Revive();
        player.Data.IsDead = false;
        player.Data.WasEjected = false;
        var state = Game.State(player.PlayerId);
        if (state != null)
        {
            state.DeathInfo = "";
            state.Killer = byte.MaxValue;
        }
        foreach (var body in Object.FindObjectsOfType<DeadBody>())
            if (body != null && body.ParentId == player.PlayerId) Object.Destroy(body.gameObject);
    }

    public static void ReviveAll()
    {
        foreach (var player in Net.Players())
        {
            if (!player.Data.IsDead) continue;
            var role = Game.Role(player);
            SetRole(player, role);
        }
        Game.Later(0.5f, PlaceBots);
    }

    public static void ResetAbilities()
    {
        foreach (var player in Net.AlivePlayers())
        {
            var desynced = Game.State(player.PlayerId)?.Desynced ?? false;
            Game.InitState(player, Game.Role(player));
            Game.State(player.PlayerId)!.Desynced = desynced;
            Game.UnlockFinished(player);
        }
        Game.Shielded.Clear();
        Game.Guarding.Clear();
        Game.RefreshNames(true);
    }

    public static void GatherBots()
    {
        var host = PlayerControl.LocalPlayer;
        if (host == null) return;
        Vector2 center = host.transform.position;
        var i = 0;
        foreach (var bot in Net.AlivePlayers().Where(IsBot))
        {
            var angle = i++ * 0.8f;
            var spot = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.8f;
            bot.transform.position = spot;
            if (bot.NetTransform != null) bot.NetTransform.SnapTo(spot);
        }
    }
}

[HarmonyPatch(typeof(DummyBehaviour), nameof(DummyBehaviour.Update))]
internal static class BotVotePatch
{
    private static float nextVote;

    public static bool Prefix(DummyBehaviour __instance)
    {
        if (!Practice.Active || RoleCatalog.BotVotes.Int == 2) return true;
        var meeting = MeetingHud.Instance;
        var bot = __instance.Player;
        if (meeting == null || !Net.Alive(bot)) return false;
        if (meeting.state is not (MeetingHud.MeetingStates.NotVoted or MeetingHud.MeetingStates.Voted)) return false;
        if (meeting.DidVote(bot.PlayerId) || Time.time < nextVote) return false;

        var vote = PlayerVoteArea.SkippedVote;
        var host = PlayerControl.LocalPlayer;
        if (RoleCatalog.BotVotes.Int == 0 && Net.Alive(host))
        {
            if (!meeting.DidVote(host.PlayerId)) return false;
            foreach (var area in meeting.playerStates)
            {
                if (area == null || area.PlayerId.Value != host.PlayerId) continue;
                var chosen = area.VotedForId.Value;
                if (chosen < PlayerVoteArea.DeadVote || chosen == PlayerVoteArea.SkippedVote) vote = chosen;
            }
        }
        nextVote = Time.time + (BigLobbies.Crowded ? 0.05f : 0.3f);
        meeting.CmdCastVote(bot.PlayerId, vote);
        return false;
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
internal static class BotBeginPatch
{
    public static void Prefix() => Guard.Run("BotBegin", () =>
    {
        if (!Net.IsHost) return;
        if (Practice.Local) Practice.Sync();
        else if (Practice.Enabled) Practice.Warn();
    });
}
