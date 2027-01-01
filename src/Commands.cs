namespace TheCustomRoles;

internal static class Commands
{
    private static readonly HashSet<string> Known = new()
    {
        "help", "roles", "myrole", "id", "shield", "check", "oracle", "swap", "guard",
        "track", "watch", "douse", "ignite", "remember", "guess", "last", "mode", "r", "invite", "alive", "end", "discord", "download", "map", "maps",
    };

    public static bool TryHandle(PlayerControl sender, string raw)
    {
        if (!Net.IsHost || sender == null || string.IsNullOrWhiteSpace(raw)) return false;
        var text = raw.Trim();
        if (!text.StartsWith("/")) return false;
        var hidden = sender.AmOwner;
        if (text.StartsWith("/cmd", StringComparison.OrdinalIgnoreCase))
        {
            text = "/" + text[4..].TrimStart().TrimStart('/');
            hidden = true;
        }
        if (text.StartsWith("/my role", StringComparison.OrdinalIgnoreCase)) text = "/myrole";

        var space = text.IndexOf(' ');
        var command = (space < 0 ? text[1..] : text[1..space]).ToLowerInvariant();
        var args = space < 0 ? "" : text[(space + 1)..].Trim();
        if (command is "m" or "mr" or "role") command = "myrole";
        if (command == "oracle" && args.Length == 0 && !(Game.Active && Game.Role(sender) == CustomRole.Oracle))
        {
            command = "r";
            args = "Oracle";
        }
        if (!Known.Contains(command) && RoleCatalog.TryParse(text[1..], out var named))
        {
            command = "r";
            args = RoleCatalog.NameOf(named);
        }
        if (!Known.Contains(command))
        {
            if (!raw.Trim().StartsWith("/cmd", StringComparison.OrdinalIgnoreCase)) return false;
            Reply(sender, "Unknown command. Type /cmd help to see the commands.");
            return true;
        }
        if (!hidden) Reply(sender, $"Other players could see that you typed /{command}. Use /cmd {command} to keep the command hidden.");

        try
        {
            Run(sender, command, args);
        }
        catch (Exception ex)
        {
            Plugin.Error("Command " + command, ex);
            Reply(sender, "That command failed.");
        }
        return true;
    }

    private static void Reply(PlayerControl sender, string text) => Net.Whisper(sender, text);

    private static void Run(PlayerControl sender, string command, string args)
    {
        switch (command)
        {
            case "help":
                Reply(sender, "This is a modded game running The Custom Roles.\n/cmd myrole shows your role privately.\n/cmd roles lists the modded roles.\n/cmd RoleName explains what that role does.\n/cmd id lists player numbers.\n/cmd last shows the last game's results.\n/cmd mode shows the game mode.\n/cmd map shows the map.\n/cmd maps lists the custom maps.\n/cmd alive shows how many players are alive.\n/cmd discord shows the Discord and download links.\n/cmd download shows the same links.\nUse /cmd so other players cannot see your commands.");
                return;
            case "discord":
            case "download":
                Reply(sender, LobbyMessages.Links);
                return;
            case "r":
                if (args.Length == 0) goto case "roles";
                if (!RoleCatalog.TryParse(args, out var wanted))
                {
                    Reply(sender, "I couldn't find that role. Type /cmd roles to see the list.");
                    return;
                }
                Net.Whisper(sender, $"{RoleCatalog.NameOf(wanted)} ({RoleCatalog.TeamName(RoleCatalog.TeamOf(wanted))}): {RoleCatalog.Describe(wanted)}", RoleCatalog.Colored(wanted));
                return;
            case "last":
                if (Game.PreviousResult.Length == 0)
                {
                    Reply(sender, "No game has finished yet.");
                    return;
                }
                Reply(sender, Game.PreviousResult + "\n" + Game.PreviousSummary);
                return;
            case "mode":
                if (sender.AmOwner && args.Length > 0 && !Game.Active && !Modes.Prepared)
                {
                    var choices = RoleCatalog.Mode.Choices!;
                    var index = Array.FindIndex(choices, c => c.Replace(" ", "").StartsWith(args.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));
                    if (index < 0)
                    {
                        Reply(sender, "Modes: " + string.Join(", ", choices));
                        return;
                    }
                    RoleCatalog.Mode.Value = index;
                    var chosen = Modes.Selected;
                    Net.Broadcast($"Game mode: {Modes.Name(chosen)}. {Modes.Describe(chosen)}", RoleCatalog.Paint(Modes.Color(chosen), Modes.Name(chosen)));
                    return;
                }
                var mode = Game.Active ? Modes.Current : Modes.Selected;
                var hint = sender.AmOwner && !Game.Active ? "\nChange it with /mode Name. Modes: " + string.Join(", ", RoleCatalog.Mode.Choices!) : "";
                Reply(sender, $"Game mode: {Modes.Name(mode)}. {Modes.Describe(mode)}{hint}");
                return;
            case "map":
            case "maps":
                if (sender.AmOwner && args.Length > 0 && !Game.Active && !Modes.Prepared)
                {
                    var maps = RoleCatalog.Map.Choices!;
                    var key = args.Replace(" ", "");
                    var pick = Array.FindIndex(maps, c => c.Replace(" ", "").Equals(key, StringComparison.OrdinalIgnoreCase));
                    if (pick < 0) pick = Array.FindIndex(maps, c => c.Replace(" ", "").StartsWith(key, StringComparison.OrdinalIgnoreCase));
                    if (pick < 0)
                    {
                        Reply(sender, "Maps: " + string.Join(", ", maps));
                        return;
                    }
                    RoleCatalog.Map.Value = pick;
                    if (GameStartManager.Instance != null && GameOptionsManager.Instance?.CurrentGameOptions != null)
                        GameStartManager.Instance.UpdateMapImage((MapNames)GameOptionsManager.Instance.CurrentGameOptions.MapId);
                    Net.Broadcast($"Map: {maps[pick]}. {CustomMaps.Describe(pick)}", maps[pick]);
                    return;
                }
                if (Game.Active)
                {
                    var current = CustomMaps.Current;
                    Reply(sender, current != null ? $"Map: {current.Name}. {current.Description}" : "This game uses a regular map.");
                    return;
                }
                var selected = RoleCatalog.Map.Int;
                var list = string.Join("\n", CustomMaps.All.Select(m => $"{m.Name}: {m.Description}"));
                var change = sender.AmOwner ? "\nChange it with /map Name." : "";
                Reply(sender, $"Map: {RoleCatalog.Map.Choices![selected]}. {CustomMaps.Describe(selected)}{change}\nCustom maps:\n{list}");
                return;
            case "roles":
                foreach (var team in new[] { RoleTeam.Crew, RoleTeam.Impostor, RoleTeam.Neutral })
                {
                    var names = RoleCatalog.All.Where(r => r.Team == team && r.Count > 0 && r.Chance > 0).Select(r => r.Name).ToList();
                    Net.Whisper(sender, names.Count > 0 ? string.Join(", ", names) : "None are turned on.", RoleCatalog.Paint(RoleCatalog.TeamColor(team), RoleCatalog.TeamName(team) + " roles"));
                }
                return;
            case "invite":
                if (!sender.AmOwner) Reply(sender, "Only the host can copy a lobby invite.");
                else if (LobbyBoard.Code() == null) Reply(sender, "Invites only work in online lobbies.");
                else LobbyBoard.CopyInvite();
                return;
            case "alive":
                if (!Game.Active || Game.Ended) Reply(sender, "There is no game running.");
                else Reply(sender, $"{Net.AlivePlayers().Count} of {Game.StartCount} players are alive. Game time: {Qol.Timer()}");
                return;
            case "end":
                if (!sender.AmOwner) Reply(sender, "Only the host can end the game.");
                else if (!Game.Active || Game.Ended) Reply(sender, "There is no game running.");
                else if (!Game.Started) Reply(sender, "Wait for the intro to finish before ending the game.");
                else Game.ForceEnd();
                return;
            case "id":
                Reply(sender, string.Join(", ", Net.Players().Select(p => $"{p.PlayerId} {Net.Name(p)}")));
                return;
        }

        if (!Game.Active || Game.Ended)
        {
            Reply(sender, "Roles are assigned when the game starts.");
            return;
        }

        var state = Game.State(sender.PlayerId);
        if (state == null) return;

        if (command == "myrole")
        {
            Game.TellRole(sender);
            return;
        }

        if (!Modes.IsClassic)
        {
            Reply(sender, "Role abilities only work in Classic and Chaos.");
            return;
        }
        if (!Net.Alive(sender))
        {
            Reply(sender, "You cannot use abilities while dead.");
            return;
        }
        if (MeetingHud.Instance == null || MeetingHud.Instance.state is MeetingHud.MeetingStates.Results or MeetingHud.MeetingStates.Proceeding)
        {
            Reply(sender, "Use this ability during a meeting.");
            return;
        }

        switch (command)
        {
            case "shield": Shield(sender, state, args); break;
            case "check": Check(sender, state, args); break;
            case "oracle": Oracle(sender, state, args); break;
            case "swap": Swap(sender, state, args); break;
            case "guard": Guard(sender, state, args); break;
            case "track": Track(sender, state, args); break;
            case "watch": Watch(sender, state); break;
            case "douse": Douse(sender, state, args); break;
            case "ignite": Ignite(sender, state); break;
            case "remember": Remember(sender, state, args); break;
            case "guess": Guess(sender, state, args); break;
        }
        Game.RefreshNames();
    }

    private static bool Require(PlayerControl sender, PlayerState state, params CustomRole[] roles)
    {
        if (roles.Contains(state.Role)) return true;
        Reply(sender, "Your role cannot use that command.");
        return false;
    }

    private static PlayerControl? Target(PlayerControl sender, string args, bool allowSelf = false, bool dead = false)
    {
        var target = Net.FindByName(args);
        if (target == null)
        {
            Reply(sender, "Player not found. Type /cmd id to see player numbers.");
            return null;
        }
        if (!allowSelf && target.PlayerId == sender.PlayerId)
        {
            Reply(sender, "You cannot target yourself.");
            return null;
        }
        if (dead != target.Data.IsDead)
        {
            Reply(sender, dead ? "That player is still alive." : "That player is dead.");
            return null;
        }
        return target;
    }

    private static bool Spend(PlayerControl sender, ref int uses)
    {
        if (uses <= 0)
        {
            Reply(sender, "You have no uses left.");
            return false;
        }
        uses--;
        return true;
    }

    private static void Shield(PlayerControl sender, PlayerState state, string args)
    {
        if (!Require(sender, state, CustomRole.Medic)) return;
        var target = Target(sender, args, Game.Opt(CustomRole.Medic, "self").On);
        if (target == null) return;
        if (Game.Shielded.Contains(target.PlayerId))
        {
            Reply(sender, $"{Net.Name(target)} already has a shield.");
            return;
        }
        if (!Spend(sender, ref state.Uses)) return;
        Game.Shielded.Add(target.PlayerId);
        Reply(sender, $"You shielded {Net.Name(target)}. {state.Uses} left.");
        if (Game.Opt(CustomRole.Medic, "notify").On && target.PlayerId != sender.PlayerId)
            Reply(target, "A Medic has shielded you.");
    }

    private static void Check(PlayerControl sender, PlayerState state, string args)
    {
        if (!Require(sender, state, CustomRole.Inspector, CustomRole.Consigliere)) return;
        var target = Target(sender, args);
        if (target == null || !Spend(sender, ref state.RoundUses)) return;
        if (state.Role == CustomRole.Consigliere)
        {
            Reply(sender, $"{Net.Name(target)} is the {RoleCatalog.NameOf(Game.Role(target))}.");
            return;
        }
        var whole = Game.Opt(CustomRole.Inspector, "wholeGame").On;
        var killed = (whole ? Game.KilledThisGame : Game.KilledThisRound).Contains(target.PlayerId);
        Reply(sender, $"{Net.Name(target)} {(killed ? "has" : "has not")} killed anyone {(whole ? "this game" : "this round")}.");
    }

    private static void Oracle(PlayerControl sender, PlayerState state, string args)
    {
        if (!Require(sender, state, CustomRole.Oracle)) return;
        var target = Target(sender, args);
        if (target == null || !Spend(sender, ref state.Uses)) return;
        Reply(sender, $"{Net.Name(target)} is on the {RoleCatalog.TeamName(Game.Team(target.PlayerId))} team.");
    }

    private static void Swap(PlayerControl sender, PlayerState state, string args)
    {
        if (!Require(sender, state, CustomRole.Swapper)) return;
        if (Game.Swaps.Any(swap => swap.By == sender.PlayerId))
        {
            Reply(sender, "You already swapped votes this meeting.");
            return;
        }
        if (state.Uses <= 0)
        {
            Reply(sender, "You have no swaps left.");
            return;
        }
        var target = Target(sender, args, true);
        if (target == null) return;
        if (state.Target == byte.MaxValue || state.Target == target.PlayerId)
        {
            state.Target = target.PlayerId;
            Reply(sender, $"Selected {Net.Name(target)}. Type /cmd swap again with the second player.");
            return;
        }
        state.Uses--;
        Game.Swaps.Add((sender.PlayerId, state.Target, target.PlayerId));
        Reply(sender, $"Votes on {Net.Name(state.Target)} and {Net.Name(target)} will be swapped.");
        state.Target = byte.MaxValue;
    }

    private static void Guard(PlayerControl sender, PlayerState state, string args)
    {
        if (!Require(sender, state, CustomRole.Bodyguard)) return;
        var target = Target(sender, args);
        if (target == null) return;
        Game.Guarding[sender.PlayerId] = target.PlayerId;
        Reply(sender, $"You are guarding {Net.Name(target)}.");
        if (Game.Opt(CustomRole.Bodyguard, "notify").On) Reply(target, "A Bodyguard is protecting you.");
    }

    private static void Track(PlayerControl sender, PlayerState state, string args)
    {
        if (!Require(sender, state, CustomRole.Bloodhound)) return;
        var target = Target(sender, args);
        if (target == null || !Spend(sender, ref state.RoundUses)) return;
        var rooms = Game.State(target.PlayerId)?.Rooms ?? new List<string>();
        var count = Game.Opt(CustomRole.Bloodhound, "rooms").Int;
        var shown = rooms.Skip(Math.Max(0, rooms.Count - count)).ToList();
        Reply(sender, shown.Count == 0 ? $"No trail found for {Net.Name(target)}." : $"{Net.Name(target)} visited: {string.Join(", ", shown)}.");
    }

    private static void Watch(PlayerControl sender, PlayerState state)
    {
        if (!Require(sender, state, CustomRole.Lookout)) return;
        Reply(sender, state.Nearby.Count == 0 ? "Nobody came near you." : "Near you: " + string.Join(", ", state.Nearby.Select(Net.Name)));
    }

    private static void Douse(PlayerControl sender, PlayerState state, string args)
    {
        if (!Require(sender, state, CustomRole.Arsonist)) return;
        var target = Target(sender, args);
        if (target == null) return;
        if (state.Marks.Contains(target.PlayerId))
        {
            Reply(sender, $"{Net.Name(target)} is already doused.");
            return;
        }
        if (!Spend(sender, ref state.RoundUses)) return;
        state.Marks.Add(target.PlayerId);
        var left = Net.AlivePlayers().Count(p => p.PlayerId != sender.PlayerId && !state.Marks.Contains(p.PlayerId));
        Reply(sender, $"Doused {Net.Name(target)}. {left} players left to douse.");
    }

    private static void Ignite(PlayerControl sender, PlayerState state)
    {
        if (!Require(sender, state, CustomRole.Arsonist)) return;
        var left = Net.AlivePlayers().Count(p => p.PlayerId != sender.PlayerId && !state.Marks.Contains(p.PlayerId));
        if (left > 0)
        {
            Reply(sender, $"You still need to douse {left} players.");
            return;
        }
        Game.EndSolo(sender);
    }

    private static void Remember(PlayerControl sender, PlayerState state, string args)
    {
        if (!Require(sender, state, CustomRole.Amnesiac)) return;
        var target = Target(sender, args, dead: true);
        if (target == null) return;
        var role = Game.Role(target);
        if (role == CustomRole.Amnesiac)
        {
            Reply(sender, "You cannot remember another Amnesiac.");
            return;
        }
        var team = RoleCatalog.TeamOf(role);
        if (team == RoleTeam.Impostor && !Game.Opt(CustomRole.Amnesiac, "impostor").On)
        {
            Reply(sender, "You cannot remember Impostor roles.");
            return;
        }
        Game.InitState(sender, role);
        Game.UnlockFinished(sender);
        if (team == RoleTeam.Impostor) Net.SetRoleGlobal(sender, AmongUs.GameOptions.RoleTypes.Impostor);
        Game.RefreshNames();
        if (MeetingHud.Instance != null) Visuals.MeetingLabels(MeetingHud.Instance);
        GameData.Instance.RecomputeTaskCounts();
        Reply(sender, "You remembered a role. " + Game.RoleMessage(sender));
    }

    private static void Guess(PlayerControl sender, PlayerState state, string args)
    {
        if (!Require(sender, state, CustomRole.Doomsayer)) return;
        if (Game.PendingDeaths.Contains(sender.PlayerId))
        {
            Reply(sender, "You can't guess again after a wrong guess.");
            return;
        }
        PlayerControl? target = null;
        var guess = CustomRole.Crewmate;
        var words = args.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var split = words.Length - 1; split >= 1; split--)
        {
            if (!RoleCatalog.TryParse(string.Join(" ", words.Skip(split)), out var parsed)) continue;
            target = Net.FindByName(string.Join(" ", words.Take(split)));
            if (target == null) continue;
            guess = parsed;
            break;
        }
        if (target == null)
        {
            Reply(sender, "Use /cmd guess Name Role.");
            return;
        }
        if (target.PlayerId == sender.PlayerId || target.Data.IsDead)
        {
            Reply(sender, "Pick another living player.");
            return;
        }
        if (state.Marks.Contains(target.PlayerId))
        {
            Reply(sender, "You already guessed that player.");
            return;
        }
        if (!Spend(sender, ref state.RoundUses)) return;

        if (Game.Role(target) != guess)
        {
            if (Game.Opt(CustomRole.Doomsayer, "dieOnWrong").On)
            {
                Game.PendingDeaths.Add(sender.PlayerId);
                Reply(sender, "Wrong guess. You will die after this meeting.");
            }
            else Reply(sender, "Wrong guess.");
            return;
        }

        state.Marks.Add(target.PlayerId);
        state.Progress++;
        if (state.Progress >= state.Uses)
        {
            Game.EndSolo(sender);
            return;
        }
        Reply(sender, $"Correct. {state.Progress} of {state.Uses}.");
    }
}
