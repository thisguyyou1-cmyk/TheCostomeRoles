using AmongUs.GameOptions;
using UnityEngine;

namespace TheCustomRoles;

internal sealed class PlayerState
{
    public CustomRole Role;
    public int Uses;
    public int RoundUses;
    public int Progress;
    public byte Target = byte.MaxValue;
    public bool Revealed;
    public string DeathInfo = "";
    public byte Killer = byte.MaxValue;
    public string Notice = "";
    public float NoticeUntil;
    public float LastAttack;
    public bool Desynced;
    public readonly HashSet<byte> Marks = new();
    public readonly List<string> Rooms = new();
    public readonly HashSet<byte> Nearby = new();
}

internal static class Game
{
    public static bool Active;
    public static bool Ended;
    public static bool InMeeting;
    public static bool FirstMeeting;
    public static string LastResult = "";
    public static string LastSummary = "";
    public static string PreviousResult = "";
    public static string PreviousSummary = "";
    public static Color LastColor = Color.white;
    public static string LastWinner = "";
    public static readonly List<(string Name, CustomRole Role, bool Winner)> LastRoles = new();
    public static bool Started;
    public static float InfoUntil;
    public static float NextNameSync;
    public static string EjectionText = "";
    public static byte ExileWinner = byte.MaxValue;
    public static readonly Dictionary<(byte Target, byte Viewer), string> SentNames = new();

    public static readonly Dictionary<byte, PlayerState> States = new();
    public static readonly Dictionary<byte, string> RealNames = new();
    public static readonly HashSet<byte> Shielded = new();
    public static readonly HashSet<byte> KilledThisRound = new();
    public static readonly HashSet<byte> KilledThisGame = new();
    public static readonly HashSet<byte> HiddenBodies = new();
    public static readonly List<string> DeathsThisRound = new();
    public static readonly Dictionary<byte, byte> Guarding = new();
    public static readonly List<(byte Victim, byte Killer, float At)> Blasts = new();
    public static readonly List<byte> PendingDeaths = new();
    public static readonly List<(float At, Action Run)> Scheduled = new();
    public static readonly List<(byte By, byte A, byte B)> Swaps = new();
    public static byte PendingExile = byte.MaxValue;
    public static float NextSample;
    public static float NextArrow;
    public static bool VoteDone;
    public static bool AfterMeeting;
    public static int StartCount;
    public static string PracticeNotice = "";
    public static readonly Dictionary<byte, byte> BlackoutFix = new();

    public static void Reset()
    {
        Active = false;
        Ended = false;
        InMeeting = false;
        FirstMeeting = true;
        States.Clear();
        RealNames.Clear();
        Shielded.Clear();
        KilledThisRound.Clear();
        KilledThisGame.Clear();
        HiddenBodies.Clear();
        DeathsThisRound.Clear();
        Guarding.Clear();
        Blasts.Clear();
        PendingDeaths.Clear();
        Scheduled.Clear();
        Swaps.Clear();
        PendingExile = byte.MaxValue;
        NextSample = 0f;
        NextArrow = 0f;
        VoteDone = false;
        AfterMeeting = false;
        PracticeNotice = "";
        BlackoutFix.Clear();
        Started = false;
        InfoUntil = 0f;
        NextNameSync = 0f;
        EjectionText = "";
        ExileWinner = byte.MaxValue;
        SentNames.Clear();
    }

    public static PlayerState? State(byte id) => States.TryGetValue(id, out var state) ? state : null;
    public static CustomRole Role(byte id) => State(id)?.Role ?? CustomRole.Crewmate;
    public static CustomRole Role(PlayerControl player) => Role(player.PlayerId);
    public static RoleTeam Team(byte id) => RoleCatalog.TeamOf(Role(id));
    public static bool Is(PlayerControl player, CustomRole role) => Role(player) == role;
    public static RoleOption Opt(CustomRole role, string key) => RoleCatalog.Opt(role, key);

    public static bool IsNeutralKiller(CustomRole role) => role == CustomRole.SerialKiller;

    public static bool HasDesyncKill(CustomRole role) =>
        role is CustomRole.Sheriff or CustomRole.Vigilante or CustomRole.SerialKiller or CustomRole.Bounty;

    public static bool HasDesyncKill(PlayerControl player)
    {
        var state = State(player.PlayerId);
        if (state == null) return false;
        return HasDesyncKill(state.Role) || (state.Role == CustomRole.Sprinter && state.Revealed);
    }

    public static bool HostCanVent(PlayerControl? player) =>
        player != null && player.AmOwner && Net.Alive(player) && CustomMaps.VentsAllowed && Role(player) == CustomRole.SerialKiller && Opt(CustomRole.SerialKiller, "vent").On;

    public static bool CanKill(PlayerControl player) => HasDesyncKill(player) || Team(player.PlayerId) == RoleTeam.Impostor;

    public static (int Done, int Total) Tasks(PlayerControl player)
    {
        var tasks = player.Data != null ? player.Data.Tasks : null;
        if (tasks == null) return (0, 0);
        var done = 0;
        foreach (var task in tasks) if (task.Complete) done++;
        return (done, tasks.Count);
    }

    public static string TaskText(PlayerControl player)
    {
        var (done, total) = Tasks(player);
        return total == 0 ? "" : $"({done}/{total})";
    }

    public static void Notify(PlayerControl player, string text, float seconds = 4f)
    {
        var state = State(player.PlayerId);
        if (state == null) return;
        if (player.AmOwner && ModSettings.Current.Alerts.Value)
        {
            MiraBridge.Toast(text, RoleCatalog.ColorOf(state.Role));
            return;
        }
        state.Notice = text;
        state.NoticeUntil = Time.time + seconds;
        RefreshTarget(player);
        Later(seconds + 0.1f, () => { if (player != null) RefreshTarget(player); });
    }

    private static readonly string[] Arrows = { "↑", "↗", "→", "↘", "↓", "↙", "←", "↖" };

    public static string Arrow(PlayerControl from, PlayerControl to)
    {
        Vector3 dir = to.transform.position - from.transform.position;
        if (dir.magnitude < 2f) return "・";
        var angle = Vector3.SignedAngle(Vector3.down, dir, Vector3.back) + 180f + 22.5f;
        return Arrows[(int)(angle / 45f) % 8];
    }

    public static void Later(float seconds, Action run) => Scheduled.Add((Time.time + seconds, run));

    public static void Begin(Dictionary<byte, RoleTypes>? assigned = null)
    {
        Reset();
        var players = Net.Players();
        var vanilla = new Dictionary<byte, RoleTypes>();
        foreach (var player in players)
        {
            var type = assigned != null && assigned.TryGetValue(player.PlayerId, out var given) ? given : player.Data.RoleType;
            vanilla[player.PlayerId] = type;
            RealNames[player.PlayerId] = player.Data.PlayerName;
            var impostor = RoleManager.IsImpostorRole(type);
            States[player.PlayerId] = new PlayerState { Role = impostor ? CustomRole.Impostor : CustomRole.Crewmate };
        }

        var impostors = Shuffle(players.Where(p => RoleManager.IsImpostorRole(vanilla[p.PlayerId])));
        var crew = Shuffle(players.Where(p => !RoleManager.IsImpostorRole(vanilla[p.PlayerId]) && !RoleManager.IsGhostRole(vanilla[p.PlayerId])));

        if (Modes.Current == Mode.Chaos)
        {
            foreach (var player in impostors) States[player.PlayerId].Role = RandomRole(RoleTeam.Impostor);
            foreach (var player in crew)
                States[player.PlayerId].Role = RandomRole(UnityEngine.Random.value < 0.25f ? RoleTeam.Neutral : RoleTeam.Crew);
        }
        else if (Modes.IsClassic)
        {
            Deal(impostors, RoleTeam.Impostor, int.MaxValue, RoleCatalog.FillRoles.On);
            var neutralCap = Math.Min(RoleCatalog.MaxNeutrals.Int, Math.Max(0, (crew.Count - 1) / 2));
            Deal(crew, RoleTeam.Neutral, neutralCap, false);
            Deal(crew, RoleTeam.Crew, int.MaxValue, RoleCatalog.FillRoles.On);
        }
        else Modes.Assign(players, vanilla);

        foreach (var player in players)
            InitState(player, Role(player));

        Active = true;
        StartCount = players.Count;
        FirstMeeting = true;
        Plugin.Instance.Log.LogInfo("Roles: " + string.Join(", ", players.Select(p => $"{Net.Name(p)}={RoleCatalog.NameOf(Role(p))}")));
    }

    private static CustomRole RandomRole(RoleTeam team)
    {
        var roles = RoleCatalog.All.Where(r => r.Team == team && r.Count > 0 && r.Chance > 0).ToList();
        if (roles.Count == 0) return team == RoleTeam.Impostor ? CustomRole.Impostor : CustomRole.Crewmate;
        return roles[UnityEngine.Random.Range(0, roles.Count)].Id;
    }

    private static List<T> Shuffle<T>(IEnumerable<T> source) =>
        source.OrderBy(_ => UnityEngine.Random.value).ToList();

    private static void Deal(List<PlayerControl> pool, RoleTeam team, int limit, bool fill)
    {
        var roles = RoleCatalog.All.Where(r => r.Team == team && r.Count > 0 && r.Chance > 0).ToList();
        var given = roles.ToDictionary(r => r.Id, _ => 0);
        var total = 0;
        var scale = Math.Max(1, (States.Count + 14) / 15);

        void Give(RoleInfo role)
        {
            var player = pool[0];
            pool.RemoveAt(0);
            States[player.PlayerId].Role = role.Id;
            given[role.Id]++;
            total++;
        }

        for (var pass = 0; pass < RoleCatalog.MaxCount * scale; pass++)
        {
            foreach (var role in Shuffle(roles).OrderByDescending(r => r.Chance >= 100))
            {
                if (pool.Count == 0 || total >= limit) return;
                if (pass >= role.Count * scale) continue;
                if (!MiraAPI.Utilities.Helpers.CheckChance(role.Chance)) continue;
                Give(role);
            }
        }

        if (!fill) return;
        while (pool.Count > 0 && total < limit)
        {
            var open = roles.Where(r => given[r.Id] < r.Count * scale).ToList();
            if (open.Count == 0) return;
            var fewest = open.Min(r => given[r.Id]);
            open = open.Where(r => given[r.Id] == fewest).ToList();
            var roll = UnityEngine.Random.Range(0, open.Sum(r => r.Chance));
            var pick = open[^1];
            foreach (var role in open)
            {
                if (roll < role.Chance) { pick = role; break; }
                roll -= role.Chance;
            }
            Give(pick);
        }
    }

    public static void InitState(PlayerControl player, CustomRole role)
    {
        var state = States[player.PlayerId];
        state.Role = role;
        state.Uses = role switch
        {
            CustomRole.Sheriff or CustomRole.Vigilante => Opt(role, "shots").Int,
            CustomRole.Veteran => Opt(role, "alerts").Int,
            CustomRole.Survivor or CustomRole.Opportunist => Opt(role, "vests").Int,
            CustomRole.Guardian => Opt(role, "shields").Int,
            CustomRole.Sprinter => 1,
            CustomRole.Warper => Opt(role, "uses").Int,
            CustomRole.Vulture => Opt(role, "bodies").Int,
            CustomRole.Doomsayer => Opt(role, "guesses").Int,
            CustomRole.Medic or CustomRole.Swapper or CustomRole.Oracle or CustomRole.Cleaner
                or CustomRole.Janitor or CustomRole.Bomber or CustomRole.Escapist => Opt(role, "uses").Int,
            _ => 0,
        };
        state.Progress = 0;
        state.Target = byte.MaxValue;
        state.Revealed = false;
        state.Desynced = false;
        state.Marks.Clear();
        ResetRoundUses(state);

        if (role is CustomRole.Executioner or CustomRole.Bounty)
        {
            var targets = Net.AlivePlayers().Where(p => p.PlayerId != player.PlayerId
                && (role == CustomRole.Bounty || Team(p.PlayerId) == RoleTeam.Crew)).ToList();
            if (targets.Count > 0) state.Target = targets[UnityEngine.Random.Range(0, targets.Count)].PlayerId;
        }
    }

    public static void ResetRoundUses(PlayerState state)
    {
        state.RoundUses = state.Role switch
        {
            CustomRole.Tinkerer => Opt(state.Role, "vents").Int,
            CustomRole.Doomsayer => Opt(state.Role, "perMeeting").Int,
            CustomRole.Inspector or CustomRole.Bloodhound or CustomRole.Consigliere or CustomRole.Arsonist => Opt(state.Role, "uses").Int,
            _ => 1,
        };
    }

    public static void StartRound()
    {
        if (Started) return;
        Started = true;
        if (RoleCatalog.ShowRoleInfo.On)
        {
            InfoUntil = Time.time + 20f;
            Later(20.1f, () => RefreshNames(true));
        }
        Later(1f, ApplyViews);
        Practice.EndGameAllowed = false;
        if (Practice.Active) Later(1.5f, Practice.PlaceBots);
        else if (RoleCatalog.RandomSpawn.On || Modes.Current == Mode.FreeForAll || CustomMaps.Current is { Scatter: true }) Later(1.5f, ScatterPlayers);
        Guard.Run("MapBegin", CustomMaps.Begin);
        Later(3f, () => RefreshNames(true));
        Later(7f, () => RefreshNames(true));
        NextNameSync = Time.time + 20f;
        if (GameData.Instance != null) GameData.Instance.RecomputeTaskCounts();
        Guard.Run("RoundStarted", Qol.RoundStarted);
    }

    public static void ScatterPlayers()
    {
        var ship = ShipStatus.Instance;
        if (ship == null || ship.AllVents == null || ship.AllVents.Length == 0) return;
        if (GameOptionsManager.Instance.CurrentGameOptions.MapId == (byte)MapNames.Airship) return;
        var spots = new List<Vector2>();
        foreach (var vent in ship.AllVents) if (vent != null) spots.Add(vent.transform.position);
        spots = Shuffle(spots);
        var i = 0;
        foreach (var player in Net.AlivePlayers())
        {
            if (player.inVent || player.onLadder || player.inMovingPlat || player.NetTransform == null) continue;
            player.NetTransform.RpcSnapTo(spots[i++ % spots.Count]);
        }
    }

    public static void ApplyViews()
    {
        foreach (var player in Net.AlivePlayers())
        {
            try { ApplyView(player); }
            catch (Exception ex) { Plugin.Error("ApplyView", ex); }
        }
        RefreshNames(true);
    }

    public static void ApplyView(PlayerControl player)
    {
        var role = Role(player);
        if (HasDesyncKill(player))
        {
            if (player.AmOwner)
            {
                EnableHostKill(player);
                return;
            }
            foreach (var other in Net.AlivePlayers())
                if (other.PlayerId != player.PlayerId && RoleManager.IsImpostorRole(other.Data.RoleType))
                    Net.SetRoleFor(other, RoleTypes.Crewmate, player);
            var state = State(player.PlayerId)!;
            if (!state.Desynced)
            {
                state.Desynced = true;
                Net.SetRoleFor(player, RoleTypes.Impostor, player);
            }
            return;
        }

        var basis = role switch
        {
            CustomRole.Tinkerer => RoleTypes.Engineer,
            CustomRole.Analyst => RoleTypes.Scientist,
            CustomRole.Jester or CustomRole.Jinx when Opt(role, "vent").On => RoleTypes.Engineer,
            _ => (RoleTypes?)null,
        };
        if (basis.HasValue && player.Data.RoleType != basis.Value)
            Net.SetRoleGlobal(player, basis.Value);
    }

    public static void EnableHostKill(PlayerControl player)
    {
        if (player.Data.Role == null) return;
        player.Data.Role.CanUseKillButton = true;
        player.SetKillTimer(GameManager.Instance.LogicOptions.GetKillCooldown());
        if (HudManager.InstanceExists && HudManager.Instance.KillButton != null)
            HudManager.Instance.KillButton.ToggleVisible(true);
    }

    public static bool CanSeeRole(PlayerControl target, PlayerControl viewer)
    {
        if (!Active || Ended || !RoleCatalog.ShowRoleOnName.On) return false;
        if (!States.ContainsKey(target.PlayerId)) return false;
        if (!Modes.IsClassic) return true;
        if (Practice.Computer && viewer.AmOwner) return true;
        return target.PlayerId == viewer.PlayerId
            || (Team(viewer.PlayerId) == RoleTeam.Impostor && Team(target.PlayerId) == RoleTeam.Impostor)
            || (viewer.Data != null && viewer.Data.IsDead)
            || (State(viewer.PlayerId) is { Role: CustomRole.Snitch, Revealed: true } && SnitchSees(Role(target)));
    }

    public static string RoleLabel(PlayerControl target)
    {
        var state = State(target.PlayerId);
        if (state == null) return "";
        if (!Modes.IsClassic) return Modes.Label(target);
        var label = RoleCatalog.NameOf(state.Role);
        var extra = state.Role switch
        {
            CustomRole.Vulture or CustomRole.Doomsayer => $" ({state.Progress}/{state.Uses})",
            CustomRole.Sheriff or CustomRole.Vigilante or CustomRole.Medic or CustomRole.Oracle
                or CustomRole.Swapper or CustomRole.Veteran or CustomRole.Survivor or CustomRole.Guardian => $" ({state.Uses})",
            CustomRole.Arsonist => $" ({state.Marks.Count})",
            _ => "",
        };
        var text = RoleCatalog.Colored(state.Role, label + extra);
        if (RoleCatalog.ShowTasks.On && RoleCatalog.TeamOf(state.Role) == RoleTeam.Crew)
        {
            var (done, total) = Tasks(target);
            if (total > 0) text += $" <#{(done >= total ? "66FF66" : "FFFF66")}>({done}/{total})</color>";
        }
        return text;
    }

    public static string DisplayNameFor(PlayerControl target, PlayerControl viewer)
    {
        var name = Net.Name(target);
        if (!Active || Ended) return name;

        var viewerState = State(viewer.PlayerId);
        var targetState = State(target.PlayerId);
        if (viewerState == null || targetState == null) return name;

        var self = target.PlayerId == viewer.PlayerId;
        var meeting = InMeeting;
        if (meeting && RoleCatalog.ShowIds.On) name = $"<#AAAAAA>{target.PlayerId}</color> {name}";
        var mark = "";
        if (!self && Modes.IsClassic)
        {
            if (viewerState.Role is CustomRole.Executioner or CustomRole.Bounty && viewerState.Target == target.PlayerId)
                mark = RoleCatalog.Colored(viewerState.Role, " (Target)");
            else if (viewerState.Role == CustomRole.Arsonist && viewerState.Marks.Contains(target.PlayerId))
                mark = RoleCatalog.Colored(CustomRole.Arsonist, " *");
            else if (viewerState.Role == CustomRole.Bodyguard && Guarding.TryGetValue(viewer.PlayerId, out var guarded) && guarded == target.PlayerId)
                mark = RoleCatalog.Colored(CustomRole.Bodyguard, " +");
            else if (targetState is { Role: CustomRole.Snitch, Revealed: true } && SnitchSees(viewerState.Role) && Opt(CustomRole.Snitch, "warn").On)
                return RoleCatalog.Colored(CustomRole.Snitch, $"! {name} !");
        }

        string text;
        if (CanSeeRole(target, viewer))
        {
            var color = Modes.IsClassic ? RoleCatalog.ColorOf(targetState.Role) : Modes.PlayerColor(target);
            var size = meeting ? "1.4" : "1.7";
            text = $"<size={size}>{RoleLabel(target)}</size>\r\n{RoleCatalog.Paint(color, name)}{mark}";

            if (target.Data.IsDead && viewer.Data.IsDead && RoleCatalog.DeathReasons.On && targetState.DeathInfo.Length > 0)
                text += $"\r\n<size=1.2><#BBBBBB>{targetState.DeathInfo}</color></size>";
        }
        else text = name + mark;

        if (!self || meeting || !Net.Alive(target)) return text;

        if (Time.time < targetState.NoticeUntil)
            text += $"\r\n<size=1.5><#FFFFFF>{targetState.Notice}</color></size>";

        if (targetState.Role == CustomRole.Bounty && Opt(CustomRole.Bounty, "arrow").On && Net.Find(targetState.Target) is { } prey && Net.Alive(prey))
            text += $"\r\n<size=1.6>{RoleCatalog.Colored(CustomRole.Bounty, $"{Arrow(target, prey)} {Net.Name(prey)}")}</size>";

        if (!Modes.IsClassic)
        {
            var alive = Net.AlivePlayers();
            var status = Modes.Current switch
            {
                Mode.FreeForAll => $"{alive.Count} players left",
                Mode.Infection => $"{alive.Count(p => Role(p) == CustomRole.Impostor)} infected, {alive.Count(p => Role(p) != CustomRole.Impostor)} survivors",
                _ => "",
            };
            if (status.Length > 0) text += $"\r\n<size=1.3><#FFFFFF>{status}</color></size>";
        }

        if (Time.time < InfoUntil)
        {
            string teamText;
            string info;
            Color teamColor;
            if (Modes.IsClassic)
            {
                var team = RoleCatalog.TeamOf(targetState.Role);
                info = Wrap(RoleCatalog.Describe(targetState.Role), 48);
                if (targetState.Role is CustomRole.Executioner or CustomRole.Bounty && targetState.Target != byte.MaxValue)
                    info += $"\nYour target is {Net.Name(targetState.Target)}.";
                teamText = team switch
                {
                    RoleTeam.Impostor => "You are on the Impostor team",
                    RoleTeam.Neutral => "You are Neutral and play for yourself",
                    _ => "You are on the Crewmate team",
                };
                teamColor = RoleCatalog.TeamColor(team);
            }
            else
            {
                teamText = Modes.Name(Modes.Current);
                teamColor = Modes.Color(Modes.Current);
                info = Wrap(Modes.Describe(Modes.Current), 48);
            }
            text += $"\r\n<size=1.3>{RoleCatalog.Paint(teamColor, teamText)}\n<#FFFFFF>{info}</color>";
            if (CustomMaps.Current is { } map)
                text += $"\n{RoleCatalog.Paint(map.Tint, map.Name)}\n<#FFFFFF>{Wrap(map.Description, 48)}</color>";
            if (RoleCatalog.ModNotice.On)
                text += Modes.IsClassic
                    ? "\n<#FFD54A>Modded game: The Custom Roles. Type /cmd myrole in meetings.</color>"
                    : "\n<#FFD54A>Modded game: The Custom Roles</color>";
            text += "</size>";
        }
        return text;
    }

    public static string Wrap(string text, int width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' '))
        {
            if (line.Length > 0 && line.Length + word.Length + 1 > width)
            {
                lines.Add(line);
                line = word;
            }
            else line = line.Length == 0 ? word : line + " " + word;
        }
        if (line.Length > 0) lines.Add(line);
        return string.Join("\n", lines);
    }

    public static bool SnitchSees(CustomRole role) =>
        RoleCatalog.TeamOf(role) == RoleTeam.Impostor || (Opt(CustomRole.Snitch, "neutrals").On && IsNeutralKiller(role));

    public static void RefreshNames(bool force = false)
    {
        if (!Active || Ended) return;
        var players = Net.Players();
        foreach (var viewer in players)
        {
            if (viewer.AmOwner || viewer.OwnerId < 0) continue;
            foreach (var target in players) SyncName(target, viewer, force);
        }
        DrawHostNames();
    }

    public static void RefreshTarget(PlayerControl target, bool force = true)
    {
        if (!Active || Ended) return;
        foreach (var viewer in Net.Players())
            if (!viewer.AmOwner && viewer.OwnerId >= 0) SyncName(target, viewer, force);
    }

    public static void NotifySelf(PlayerControl player, string text, float seconds)
    {
        var state = State(player.PlayerId);
        if (state == null) return;
        if (player.AmOwner)
        {
            Notify(player, text, seconds);
            return;
        }
        if (player.OwnerId < 0) return;
        state.Notice = text;
        state.NoticeUntil = Time.time + seconds;
        SyncName(player, player, true);
        Later(seconds + 0.1f, () => { if (player != null && player.Data != null && !player.Data.Disconnected) SyncName(player, player, true); });
    }

    private static void SyncName(PlayerControl target, PlayerControl viewer, bool force)
    {
        var key = (target.PlayerId, viewer.PlayerId);
        var shown = DisplayNameFor(target, viewer);
        var previous = SentNames.TryGetValue(key, out var last) ? last : Net.Name(target);
        if (shown == previous && (!force || shown == Net.Name(target))) return;
        SentNames[key] = shown;
        Net.SetNameFor(target, shown, viewer);
    }

    public static void DrawHostNames()
    {
        var local = PlayerControl.LocalPlayer;
        if (!Active || Ended || local == null || local.Data == null) return;
        foreach (var target in Net.Players()) DrawHostName(target, local);
    }

    public static void DrawHostName(PlayerControl target, PlayerControl local)
    {
        if (target.Data == null || target.cosmetics == null || target.cosmetics.nameText == null) return;
        var shown = DisplayNameFor(target, local);
        var label = target.cosmetics.nameText;
        if (label.text != shown) label.text = shown;
        if (CanSeeRole(target, local) && label.color != Color.white) label.color = Color.white;
    }

    public static string RoleMessage(PlayerControl player)
    {
        var state = State(player.PlayerId);
        if (state == null) return "";
        if (!Modes.IsClassic) return $"{Modes.Name(Modes.Current)}: {Modes.Describe(Modes.Current)}";
        var team = RoleCatalog.TeamName(RoleCatalog.TeamOf(state.Role));
        var text = $"You are the {RoleCatalog.NameOf(state.Role)} ({team}).\n{RoleCatalog.Describe(state.Role)}";
        if (state.Role is CustomRole.Executioner or CustomRole.Bounty && state.Target != byte.MaxValue)
            text += $"\nYour target is {Net.Name(state.Target)}.";
        return text;
    }

    public static void TellRole(PlayerControl player)
    {
        var state = State(player.PlayerId);
        if (state == null) return;
        var title = $"<#7FD4FF>Private: your role is</color> {RoleCatalog.Colored(state.Role)}";
        Net.Whisper(player, RoleMessage(player) + "\nOnly you can see this message.", title);
    }

    public static string RoomOf(PlayerControl player)
    {
        if (ShipStatus.Instance == null) return "Hallway";
        var point = player.GetTruePosition();
        foreach (var room in ShipStatus.Instance.AllRooms)
            if (room != null && room.roomArea != null && room.roomArea.OverlapPoint(point))
                return room.RoomId.ToString();
        return "Hallway";
    }

    public static void Tick()
    {
        if (!Active || Ended) return;
        var now = Time.time;

        for (var i = Scheduled.Count - 1; i >= 0; i--)
        {
            if (i >= Scheduled.Count || now < Scheduled[i].At) continue;
            var run = Scheduled[i].Run;
            Scheduled.RemoveAt(i);
            try { run(); } catch (Exception ex) { Plugin.Error("Scheduled", ex); }
            if (!Active || Ended) return;
        }

        if (!Started) return;
        if (InMeeting || AfterMeeting || MeetingHud.Instance != null || ExileController.Instance != null) return;

        CustomMaps.Tick();

        if (now >= NextNameSync && !RpcQueue.Busy)
        {
            NextNameSync = now + (BigLobbies.Crowded ? 45f : 15f);
            RefreshNames(true);
        }

        if (ResolveBlasts(Time.time)) return;

        if (now < NextSample) return;
        NextSample = now + 0.5f;

        if (now >= NextArrow && !RpcQueue.Busy)
        {
            NextArrow = now + 1f;
            foreach (var hunter in Net.AlivePlayers())
                if (Role(hunter) == CustomRole.Bounty && !hunter.AmOwner) SyncName(hunter, hunter, false);
        }

        var alive = Net.AlivePlayers();
        foreach (var player in alive)
        {
            var state = State(player.PlayerId);
            if (state == null) continue;
            var room = RoomOf(player);
            if (room != "Hallway" && (state.Rooms.Count == 0 || state.Rooms[^1] != room))
            {
                state.Rooms.Add(room);
                if (state.Rooms.Count > 6) state.Rooms.RemoveAt(0);
            }

            if (state.Role == CustomRole.Lookout)
            {
                var range = Opt(CustomRole.Lookout, "range").Value;
                foreach (var other in alive)
                    if (other.PlayerId != player.PlayerId && Vector2.Distance(player.GetTruePosition(), other.GetTruePosition()) <= range)
                        state.Nearby.Add(other.PlayerId);
            }
        }

        foreach (var pair in Guarding.ToList())
            if (!Net.Alive(Net.Find(pair.Key)) || !Net.Alive(Net.Find(pair.Value))) Guarding.Remove(pair.Key);
        CheckExecutioners();
        CheckEnd();
    }

    public static void RecordDeath(PlayerControl victim, PlayerControl? killer)
    {
        DeathsThisRound.Add($"{Net.Name(victim)} in {RoomOf(victim)}");
        var victimState = State(victim.PlayerId);
        if (victimState != null)
        {
            var byOther = killer != null && killer.PlayerId != victim.PlayerId;
            victimState.Killer = byOther ? killer!.PlayerId : byte.MaxValue;
            victimState.DeathInfo = byOther ? $"Killed by {Net.Name(killer!)}" : "Died";
        }
        Later(0.5f, () => RefreshNames());
        Guarding.Remove(victim.PlayerId);
        Shielded.Remove(victim.PlayerId);
        if (killer != null && killer.PlayerId != victim.PlayerId)
        {
            KilledThisRound.Add(killer.PlayerId);
            KilledThisGame.Add(killer.PlayerId);
        }
    }

    public static void CheckExecutioners()
    {
        foreach (var player in Net.AlivePlayers())
        {
            var state = State(player.PlayerId);
            if (state is { Role: CustomRole.Bounty })
            {
                if (!Net.Alive(Net.Find(state.Target)) && Net.AlivePlayers().Count > 1)
                {
                    var desynced = state.Desynced;
                    InitState(player, CustomRole.Bounty);
                    state.Desynced = desynced;
                    if (state.Target != byte.MaxValue)
                    {
                        Notify(player, $"New target: {Net.Name(state.Target)}");
                        RefreshNames();
                    }
                }
                continue;
            }
            if (state is not { Role: CustomRole.Executioner }) continue;
            if (state.Target == byte.MaxValue)
            {
                InitState(player, CustomRole.Jester);
                ApplyView(player);
                Notify(player, "No target left. You are now the Jester!");
                RefreshNames();
                continue;
            }
            if (state.Target == PendingExile) continue;
            if (Net.Alive(Net.Find(state.Target))) continue;
            if (Opt(CustomRole.Executioner, "jester").On)
            {
                InitState(player, CustomRole.Jester);
                ApplyView(player);
                Notify(player, "Your target died. You are now the Jester!");
            }
            else
            {
                InitState(player, CustomRole.Executioner);
                if (state.Target != byte.MaxValue) Notify(player, $"New target: {Net.Name(state.Target)}");
            }
            RefreshNames();
        }
    }

    public static void OnTaskDone(PlayerControl player)
    {
        var state = State(player.PlayerId);
        if (state == null) return;
        Later(0.2f, () =>
        {
            if (player == null || player.Data == null) return;
            if (state.Role == CustomRole.Sprinter && !state.Revealed && Net.Alive(player))
            {
                var (done, total) = Tasks(player);
                if (total > 0 && done >= total)
                {
                    state.Revealed = true;
                    ApplyView(player);
                    Notify(player, "You now have a kill button!");
                }
            }
            if (RoleCatalog.ShowTasks.On || !Modes.IsClassic) RefreshTarget(player, false);
        });
        if (state is not { Role: CustomRole.Snitch, Revealed: false } || !Net.Alive(player) || player.Data.Tasks == null) return;
        var left = 0;
        foreach (var task in player.Data.Tasks)
            if (!task.Complete) left++;
        if (left > Opt(CustomRole.Snitch, "tasksLeft").Int) return;
        state.Revealed = true;
        Notify(player, "The enemies are revealed!");
        RefreshNames();
    }

    public static void UnlockFinished(PlayerControl player)
    {
        var state = State(player.PlayerId);
        if (state == null || state.Revealed || player.Data == null || player.Data.Tasks == null) return;
        var (done, total) = Tasks(player);
        if (total <= 0) return;
        if (state.Role == CustomRole.Sprinter && done >= total) state.Revealed = true;
        if (state.Role == CustomRole.Snitch && total - done <= Opt(CustomRole.Snitch, "tasksLeft").Int) state.Revealed = true;
    }

    public static void PrepareMeeting()
    {
        if (InMeeting || MeetingHud.Instance != null) return;
        InMeeting = true;
        InfoUntil = 0f;
        RefreshNames(true);
        RpcQueue.FlushNow();
        InMeeting = false;
    }

    public static void OnMeetingStart()
    {
        InMeeting = true;
        VoteDone = false;
        ResolveBlasts(float.MaxValue);
        Swaps.Clear();
        PendingExile = byte.MaxValue;
        EjectionText = "";
        InfoUntil = 0f;
        RefreshNames();
        RpcQueue.FlushNow();

        var first = FirstMeeting;
        FirstMeeting = false;
        var deaths = DeathsThisRound.ToList();
        Later(3f, () =>
        {
            if (MeetingHud.Instance == null) return;
            if (first && RoleCatalog.ModNotice.On)
                Net.Broadcast("This is a modded game running The Custom Roles. Your role is shown above your name. Type /cmd myrole to see your role privately.\n" + LobbyMessages.Links);
            foreach (var player in Net.AlivePlayers())
            {
                var state = State(player.PlayerId);
                if (state == null) continue;
                if (first) TellRole(player);
                if (state.Role == CustomRole.Analyst)
                {
                    var detail = deaths.Count == 0 ? "Nobody died this round."
                        : Opt(CustomRole.Analyst, "rooms").On ? "Died this round: " + string.Join(", ", deaths)
                        : $"{deaths.Count} died this round.";
                    Net.Whisper(player, detail);
                }
            }
        });
    }

    public static void OnMeetingEnd()
    {
        InMeeting = false;
        AfterMeeting = true;
        ChatQueue.Clear();
        KilledThisRound.Clear();
        DeathsThisRound.Clear();
        HiddenBodies.Clear();
        Swaps.Clear();
        foreach (var state in States.Values)
        {
            state.Rooms.Clear();
            state.Nearby.Clear();
            if (state.Role == CustomRole.Swapper) state.Target = byte.MaxValue;
            ResetRoundUses(state);
        }
    }

    public static void AfterExile()
    {
        AfterMeeting = false;
        CustomMaps.AfterMeeting();
        if (PendingExile != byte.MaxValue && State(PendingExile) is { } exiledState)
        {
            exiledState.DeathInfo = "Voted out";
            Shielded.Remove(PendingExile);
        }
        if (EjectionText.Length > 0 && PendingExile != byte.MaxValue)
        {
            var exiled = Net.Find(PendingExile);
            if (exiled != null && exiled.Data != null)
            {
                Net.SetNameGlobal(exiled, Net.Name(exiled));
                foreach (var viewer in Net.Players()) SentNames[(exiled.PlayerId, viewer.PlayerId)] = Net.Name(exiled);
            }
        }
        PendingExile = byte.MaxValue;
        EjectionText = "";
        if (ExileWinner != byte.MaxValue)
        {
            var winner = Net.Find(ExileWinner);
            ExileWinner = byte.MaxValue;
            if (winner != null && winner.Data != null && !winner.Data.Disconnected)
            {
                EndSolo(winner);
                if (Ended) return;
            }
        }
        foreach (var id in PendingDeaths.ToList())
        {
            var player = Net.Find(id);
            if (Net.Alive(player))
            {
                if (State(id) is { } st) st.DeathInfo = "Wrong guess";
                Net.Exile(player!);
            }
        }
        PendingDeaths.Clear();
        CheckExecutioners();
        CheckEnd();
        if (Ended) return;
        RestoreBlackout();
        ApplyViews();
        if (Practice.Active) Later(1f, Practice.PlaceBots);
        else if (RoleCatalog.RandomSpawn.On || CustomMaps.Current is { Scatter: true }) Later(1f, ScatterPlayers);
        Later(1f, () => RefreshNames(true));
        Later(3f, () => RefreshNames(true));
    }

    public static void GuardBlackout()
    {
        BlackoutFix.Clear();
        var survivors = Net.AlivePlayers().Where(p => p.PlayerId != PendingExile).ToList();
        if (survivors.Count < 3) return;
        var impostors = survivors.Count(p => RoleManager.IsImpostorRole(p.Data.RoleType));
        foreach (var viewer in survivors)
        {
            if (viewer.AmOwner || viewer.OwnerId < 0) continue;
            var desync = HasDesyncKill(viewer);
            var seen = desync ? 1 : impostors;
            if (seen > 0 && seen < survivors.Count - seen) continue;
            var dummy = desync ? viewer : survivors.First(p => p.PlayerId != viewer.PlayerId);
            BlackoutFix[viewer.PlayerId] = dummy.PlayerId;
            foreach (var other in survivors)
                Net.SetRoleFor(other, other.PlayerId == dummy.PlayerId ? RoleTypes.Impostor : RoleTypes.Crewmate, viewer);
        }
        RpcQueue.FlushNow();
    }

    private static void RestoreBlackout()
    {
        foreach (var pair in BlackoutFix)
        {
            var viewer = Net.Find(pair.Key);
            if (viewer == null || viewer.Data == null || viewer.Data.Disconnected) continue;
            foreach (var other in Net.AlivePlayers())
                Net.SetRoleFor(other, other.Data.RoleType, viewer);
            if (State(viewer.PlayerId) is { } state) state.Desynced = false;
        }
        BlackoutFix.Clear();
    }

    public static bool ResolveBlasts(float now)
    {
        for (var i = Blasts.Count - 1; i >= 0; i--)
        {
            var blast = Blasts[i];
            if (now < blast.At) continue;
            Blasts.RemoveAt(i);
            var victim = Net.Find(blast.Victim);
            if (!Net.Alive(victim)) continue;
            if (Net.Protected(victim))
            {
                Net.Block(victim!, victim!);
                Notify(victim!, "A Guardian Angel saved you!");
                continue;
            }
            RecordDeath(victim!, Net.Find(blast.Killer));
            Net.Kill(victim!, victim!);
            if (Role(victim!) == CustomRole.Jinx)
            {
                EndSolo(victim!);
                return true;
            }
        }
        return false;
    }

    public static void CheckEnd()
    {
        if (!Active || Ended || !Started || InMeeting || AfterMeeting || ExileWinner != byte.MaxValue || MeetingHud.Instance != null || ExileController.Instance != null) return;
        if (ShipStatus.Instance == null || GameData.Instance == null) return;
        if (!Modes.IsClassic)
        {
            Modes.CheckEnd();
            return;
        }

        if (GameData.Instance.TotalTasks > 0 && GameData.Instance.CompletedTasks >= GameData.Instance.TotalTasks)
        {
            EndTeam(RoleTeam.Crew, GameOverReason.CrewmatesByTask);
            return;
        }
        if (SabotageLost())
        {
            EndTeam(RoleTeam.Impostor, GameOverReason.ImpostorsBySabotage);
            return;
        }

        var alive = Net.AlivePlayers();
        if (alive.Count == 0) return;

        var impostors = alive.Count(p => Team(p.PlayerId) == RoleTeam.Impostor);
        var killers = alive.Where(p => IsNeutralKiller(Role(p))).ToList();
        var others = alive.Count - impostors - killers.Count;

        if (StartCount <= 2)
        {
            if (alive.Count > 1) return;
            if (Role(alive[0]) is CustomRole.SerialKiller or CustomRole.Bounty) EndSolo(alive[0]);
            else if (impostors == 0) EndTeam(RoleTeam.Crew, GameOverReason.CrewmatesByVote);
            else EndTeam(RoleTeam.Impostor, GameOverReason.ImpostorsByKill);
            return;
        }

        if (killers.Count > 0)
        {
            if (impostors == 0 && killers.Count == 1 && others <= 1 && alive.All(p => Role(p) != CustomRole.Bounty))
                EndSolo(killers[0]);
            return;
        }
        if (alive.Count == 1 && Role(alive[0]) == CustomRole.Bounty)
        {
            EndSolo(alive[0]);
            return;
        }
        if (impostors == 0 && alive.All(p => Role(p) != CustomRole.Bounty))
            EndTeam(RoleTeam.Crew, GameOverReason.CrewmatesByVote);
        else if (alive.All(p => Role(p) != CustomRole.Bounty) && impostors >= others)
            EndTeam(RoleTeam.Impostor, GameOverReason.ImpostorsByKill);
    }

    private static bool SabotageLost()
    {
        var systems = ShipStatus.Instance.Systems;
        if (systems == null) return false;
        if (systems.ContainsKey(SystemTypes.LifeSupp))
        {
            var oxygen = systems[SystemTypes.LifeSupp].TryCast<LifeSuppSystemType>();
            if (oxygen != null && oxygen.Countdown <= 0f)
            {
                oxygen.Countdown = 10000f;
                return true;
            }
        }
        foreach (var type in new[] { SystemTypes.Reactor, SystemTypes.Laboratory, SystemTypes.HeliSabotage })
        {
            if (!systems.ContainsKey(type)) continue;
            var critical = systems[type].TryCast<ICriticalSabotage>();
            if (critical != null && critical.Countdown <= 0f)
            {
                critical.ClearSabotage();
                return true;
            }
        }
        return false;
    }

    public static void ForceEnd()
    {
        Practice.EndGameAllowed = true;
        Finish(new HashSet<byte>(), GameOverReason.CrewmatesByVote, "The host ended the game.", "Game ended", Color.white, true, true);
    }

    public static void EndTeam(RoleTeam team, GameOverReason reason)
    {
        var winners = Net.Players().Where(p => Team(p.PlayerId) == team).Select(p => p.PlayerId).ToHashSet();
        var label = team == RoleTeam.Crew ? "Crewmates win!" : "Impostors win!";
        Finish(winners, reason, label, label, RoleCatalog.TeamColor(team), false);
    }

    public static void EndSolo(PlayerControl winner)
    {
        var role = Role(winner);
        var name = RoleCatalog.NameOf(role);
        Finish(new HashSet<byte> { winner.PlayerId }, GameOverReason.ImpostorsByKill,
            $"{Net.Name(winner)} wins as the {name}!", $"The {name} wins!", RoleCatalog.ColorOf(role), true);
    }

    public static void EndMode(PlayerControl winner)
    {
        var mode = Modes.Name(Modes.Current);
        Finish(new HashSet<byte> { winner.PlayerId }, GameOverReason.ImpostorsByKill,
            $"{Net.Name(winner)} wins {mode}!", $"{Net.Name(winner)} wins!", Modes.Color(Modes.Current), true);
    }

    public static void EndModeTeam(RoleTeam team, GameOverReason reason, string label)
    {
        var winners = Net.Players().Where(p => Team(p.PlayerId) == team).Select(p => p.PlayerId).ToHashSet();
        Finish(winners, reason, label, label, Modes.Color(Modes.Current), false);
    }

    private static void Finish(HashSet<byte> winners, GameOverReason reason, string text, string headline, Color color, bool solo, bool forced = false)
    {
        if (Ended) return;
        if (Practice.Computer && !Practice.EndGameAllowed)
        {
            var host = PlayerControl.LocalPlayer;
            if (host != null && PracticeNotice != text)
            {
                PracticeNotice = text;
                Notify(host, $"Practice: {text}", 4f);
            }
            return;
        }
        foreach (var player in forced ? new List<PlayerControl>() : Net.AlivePlayers())
        {
            var extra = Role(player);
            if (extra is not (CustomRole.Survivor or CustomRole.Opportunist) || winners.Contains(player.PlayerId)) continue;
            winners.Add(player.PlayerId);
            text += $" {Net.Name(player)} also wins as the {RoleCatalog.NameOf(extra)}.";
        }

        var players = Net.Players();
        var announce = InMeeting || MeetingHud.Instance != null;
        ChatQueue.Clear();
        if (announce)
        {
            Net.Broadcast(text, RoleCatalog.Paint(color, headline));
            ChatQueue.FlushNow();
        }

        Ended = true;
        Scheduled.Clear();
        LastResult = text;
        LastWinner = headline;
        LastColor = color;
        LastSummary = string.Join("\n", players.Select(p =>
        {
            var st = State(p.PlayerId);
            var role = Modes.IsClassic ? RoleCatalog.NameOf(Role(p)) : Modes.Current == Mode.FreeForAll ? $"{st?.Progress ?? 0} kills" : Modes.Current == Mode.TaskRace ? $"tasks {TaskText(p)}" : Role(p) == CustomRole.Impostor ? "Infected" : "Survivor";
            var death = st != null && st.DeathInfo.Length > 0 ? $" ({st.DeathInfo})" : "";
            return $"{Net.Name(p)}: {role}{death}";
        }));
        LastRoles.Clear();
        foreach (var p in players) LastRoles.Add((Net.Name(p), Role(p), winners.Contains(p.PlayerId)));
        GameManager.Instance.ShouldCheckForGameEnd = false;
        if (ShipStatus.Instance != null) ShipStatus.Instance.enabled = false;

        if (!announce)
        {
            var banner = $"<size=2.4>{RoleCatalog.Paint(color, headline)}</size>\r\n<size=1.5><#FFFFFF>{Wrap(text, 50)}</color></size>";
            foreach (var viewer in players)
            {
                Net.SetNameFor(viewer, banner, viewer);
                foreach (var other in players)
                    if (other.PlayerId != viewer.PlayerId)
                        Net.SetNameFor(other, $"<size=1.7>{EndLabel(other)}</size>\r\n{Net.Name(other)}", viewer);
            }
        }
        RpcQueue.FlushNow();

        var crewWin = reason is GameOverReason.CrewmatesByVote or GameOverReason.CrewmatesByTask;
        var revive = new List<byte>();
        var ghosts = new List<(byte Id, RoleTypes Role)>();
        foreach (var player in players)
        {
            if (!player.Data.IsDead) revive.Add(player.PlayerId);
            var wins = winners.Contains(player.PlayerId);
            var asCrew = wins == crewWin;
            ghosts.Add((player.PlayerId, asCrew ? RoleTypes.CrewmateGhost : RoleTypes.ImpostorGhost));
        }

        var endNames = new Dictionary<byte, string>();
        foreach (var player in players)
        {
            var role = Role(player);
            var name = Net.Name(player);
            endNames[player.PlayerId] = !Modes.IsClassic ? $"{name}\n{EndLabel(player)}" : solo && winners.Contains(player.PlayerId)
                ? $"{name}\n{RoleCatalog.Colored(role, RoleCatalog.NameOf(role) + " wins!")}"
                : $"{name}\n{RoleCatalog.Colored(role)}";
        }

        EndQueue.Start(revive, ghosts, endNames, reason, solo || announce ? 3.5f : 2f);
    }

    private static string EndLabel(PlayerControl player) => Modes.IsClassic ? RoleCatalog.Colored(Role(player)) : Modes.Label(player);
}

internal static class EndQueue
{
    private static List<byte>? revive;
    private static List<(byte Id, RoleTypes Role)>? ghosts;
    private static Dictionary<byte, string>? names;
    private static GameOverReason reason;
    private static float at;
    private static int stage;

    public static void Start(List<byte> players, List<(byte Id, RoleTypes Role)> roles, Dictionary<byte, string> endNames, GameOverReason endReason, float delay)
    {
        revive = players;
        ghosts = roles;
        names = endNames;
        reason = endReason;
        stage = 1;
        at = Time.realtimeSinceStartup + delay;
    }

    public static void Stop() => stage = 0;

    public static void Tick()
    {
        if (stage == 0 || Time.realtimeSinceStartup < at) return;
        var client = AmongUsClient.Instance;
        if (client == null || !client.AmHost || GameData.Instance == null)
        {
            stage = 0;
            return;
        }
        if (stage == 1)
        {
            foreach (var (id, role) in ghosts!)
            {
                var player = Net.Find(id);
                if (player != null && player.Data != null && !player.Data.Disconnected) Net.SetRoleGlobal(player, role);
            }
            RpcQueue.FlushNow();
            stage = 2;
            at = Time.realtimeSinceStartup + 0.3f;
            return;
        }
        if (stage == 2)
        {
            foreach (var id in revive!)
            {
                var info = GameData.Instance.GetPlayerById(id);
                if (info == null) continue;
                info.IsDead = false;
                info.SetDirtyBit(1u << (id % 32));
            }
            client.SendAllStreamedObjects();
            stage = 3;
            at = Time.realtimeSinceStartup + 0.3f;
            return;
        }
        if (stage == 3)
        {
            foreach (var pair in names!)
            {
                var player = Net.Find(pair.Key);
                if (player != null && player.Data != null && !player.Data.Disconnected) Net.SetNameGlobal(player, pair.Value);
            }
            RpcQueue.FlushNow();
            stage = 4;
            at = Time.realtimeSinceStartup + 0.4f;
            return;
        }
        stage = 0;
        var writer = client.StartEndGame();
        writer.Write((byte)reason);
        writer.Write(false);
        client.FinishEndGame(writer);
    }
}
