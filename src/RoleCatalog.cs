using BepInEx.Configuration;
using UnityEngine;

namespace TheCustomRoles;

internal enum RoleTeam
{
    Crew,
    Impostor,
    Neutral,
}

internal enum CustomRole
{
    Crewmate,
    Impostor,
    Sheriff,
    Mayor,
    Medic,
    Tinkerer,
    Analyst,
    Vigilante,
    Inspector,
    Snitch,
    Swapper,
    Oracle,
    Veteran,
    Bodyguard,
    Politician,
    Bloodhound,
    Lookout,
    Cleaner,
    Janitor,
    Bomber,
    Consigliere,
    Escapist,
    Miner,
    Jester,
    Arsonist,
    Executioner,
    Survivor,
    Amnesiac,
    Vulture,
    SerialKiller,
    Doomsayer,
    Guardian,
    Detective,
    Sprinter,
    Vampire,
    Warper,
    Jinx,
    Opportunist,
    Bounty,
}

internal sealed class RoleOption
{
    public string Key { get; }
    public string Title { get; }
    public bool IsToggle { get; }
    public float Default { get; }
    public float Min { get; }
    public float Max { get; }
    public float Step { get; }
    public string Suffix { get; }
    public ConfigEntry<float>? Entry;
    public string[]? Choices;

    private RoleOption(string key, string title, bool toggle, float def, float min, float max, float step, string suffix)
    {
        Key = key;
        Title = title;
        IsToggle = toggle;
        Default = def;
        Min = min;
        Max = max;
        Step = step;
        Suffix = suffix;
    }

    public static RoleOption Number(string key, string title, float def, float min, float max, float step, string suffix = "") =>
        new(key, title, false, def, min, max, step, suffix);

    public static RoleOption Toggle(string key, string title, bool def) =>
        new(key, title, true, def ? 1f : 0f, 0f, 1f, 1f, "");

    public static RoleOption Choice(string key, string title, int def, params string[] choices) =>
        new(key, title, false, def, 0f, choices.Length - 1, 1f, "") { Choices = choices };

    public float Value
    {
        get => Entry == null ? Default : Math.Clamp(Entry.Value, Min, Max);
        set { if (Entry != null) Entry.Value = Math.Clamp(value, Min, Max); }
    }

    public int Int => Mathf.RoundToInt(Value);
    public bool On => Value >= 0.5f;

    public string Display()
    {
        if (IsToggle) return On ? "On" : "Off";
        if (Choices != null) return Choices[Int];
        var text = Math.Abs(Step - Mathf.Round(Step)) < 0.001f ? Int.ToString() : Value.ToString("0.0#");
        return text + Suffix;
    }
}

internal sealed class RoleInfo
{
    public CustomRole Id { get; init; }
    public string Name { get; init; } = "";
    public RoleTeam Team { get; init; }
    public Color Color { get; init; }
    public string Blurb { get; init; } = "";
    public int DefaultChance { get; init; } = 50;
    public RoleOption[] Options { get; init; } = Array.Empty<RoleOption>();

    public ConfigEntry<int>? CountEntry;
    public ConfigEntry<int>? ChanceEntry;

    public int Count
    {
        get => CountEntry == null ? 1 : Math.Clamp(CountEntry.Value, 0, RoleCatalog.MaxCount);
        set { if (CountEntry != null) CountEntry.Value = Math.Clamp(value, 0, RoleCatalog.MaxCount); }
    }

    public int Chance
    {
        get => ChanceEntry == null ? DefaultChance : Math.Clamp(ChanceEntry.Value, 0, 100);
        set { if (ChanceEntry != null) ChanceEntry.Value = Math.Clamp(value, 0, 100); }
    }

    public string Hex => ColorUtility.ToHtmlStringRGB(Color);
}

internal static class RoleCatalog
{
    public const int MaxCount = 3;

    private static Color C(int rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

    private static RoleInfo R(CustomRole id, string name, RoleTeam team, int color, string blurb, params RoleOption[] options) =>
        new() { Id = id, Name = name, Team = team, Color = C(color), Blurb = blurb, Options = options };

    private static RoleOption N(string key, string title, float def, float min, float max, float step, string suffix = "") =>
        RoleOption.Number(key, title, def, min, max, step, suffix);

    private static RoleOption T(string key, string title, bool def) => RoleOption.Toggle(key, title, def);

    public static readonly RoleInfo[] All =
    {
        R(CustomRole.Sheriff, "Sheriff", RoleTeam.Crew, 0xF8CD46,
            "You have a kill button. Shoot an enemy to kill them. Shooting a crewmate kills you.",
            T("killNeutrals", "Can kill neutrals", true),
            N("shots", "Shots per game", 3, 1, 10, 1),
            T("misfireKillsTarget", "Wrong shot also kills target", false)),
        R(CustomRole.Mayor, "Mayor", RoleTeam.Crew, 0x3FBF9F,
            "Your vote counts for more than one.",
            N("votes", "Vote weight", 2, 2, 5, 1)),
        R(CustomRole.Medic, "Medic", RoleTeam.Crew, 0x2EC4A6,
            "In a meeting, type /cmd shield Name to block the next kill on that player.",
            N("uses", "Shields per game", 2, 1, 5, 1),
            T("self", "Can shield yourself", false),
            T("notify", "Tell the shielded player", true)),
        R(CustomRole.Tinkerer, "Tinkerer", RoleTeam.Crew, 0xFFA60A,
            "You can use vents like an Engineer.",
            N("vents", "Vent uses per round", 3, 1, 10, 1)),
        R(CustomRole.Analyst, "Analyst", RoleTeam.Crew, 0x8EE98E,
            "You can check vitals. When a meeting starts you learn how many players died this round.",
            T("rooms", "Also reveal where they died", true)),
        R(CustomRole.Vigilante, "Vigilante", RoleTeam.Crew, 0xFFFF99,
            "You have a kill button with limited shots. A wrong shot kills you.",
            N("shots", "Shots per game", 1, 1, 3, 1),
            T("killNeutrals", "Can kill neutrals", true)),
        R(CustomRole.Inspector, "Inspector", RoleTeam.Crew, 0x6E7BFF,
            "In a meeting, type /cmd check Name to learn if that player has killed anyone.",
            N("uses", "Checks per meeting", 1, 1, 3, 1),
            T("wholeGame", "Check the whole game", true)),
        R(CustomRole.Snitch, "Snitch", RoleTeam.Crew, 0xD2B48C,
            "Finish your tasks to reveal the enemies to yourself.",
            N("tasksLeft", "Tasks left when revealed", 0, 0, 3, 1),
            T("warn", "Warn enemies when revealed", true),
            T("neutrals", "Also reveal neutral killers", true)),
        R(CustomRole.Swapper, "Swapper", RoleTeam.Crew, 0x66E666,
            "In a meeting, type /cmd swap Name and then /cmd swap OtherName to swap the votes on those two players.",
            N("uses", "Swaps per game", 2, 1, 5, 1)),
        R(CustomRole.Oracle, "Oracle", RoleTeam.Crew, 0xBF00BF,
            "In a meeting, type /cmd oracle Name to learn that player's team.",
            N("uses", "Uses per game", 2, 1, 5, 1)),
        R(CustomRole.Veteran, "Veteran", RoleTeam.Crew, 0x998040,
            "Anyone who tries to kill you while you have alerts left dies instead.",
            N("alerts", "Alerts per game", 1, 1, 3, 1)),
        R(CustomRole.Bodyguard, "Bodyguard", RoleTeam.Crew, 0x185ADB,
            "In a meeting, type /cmd guard Name. If that player is attacked, you die in their place.",
            T("killAttacker", "Attacker dies too", false),
            T("notify", "Tell the guarded player", false)),
        R(CustomRole.Politician, "Politician", RoleTeam.Crew, 0xB04DFF,
            "Votes against you are reduced.",
            N("reduce", "Votes ignored", 2, 1, 5, 1)),
        R(CustomRole.Bloodhound, "Bloodhound", RoleTeam.Crew, 0x00B3B3,
            "In a meeting, type /cmd track Name to learn the last rooms that player visited.",
            N("rooms", "Rooms shown", 3, 1, 5, 1),
            N("uses", "Tracks per meeting", 1, 1, 3, 1)),
        R(CustomRole.Lookout, "Lookout", RoleTeam.Crew, 0x2E8B57,
            "In a meeting, type /cmd watch to list the players who came near you this round.",
            N("range", "Watch range", 2.5f, 1f, 5f, 0.5f)),

        R(CustomRole.Guardian, "Guardian", RoleTeam.Crew, 0x7FB3FF,
            "You have a shield that blocks the first attack on you.",
            N("shields", "Shields per game", 1, 1, 3, 1)),
        R(CustomRole.Detective, "Detective", RoleTeam.Crew, 0xC0A080,
            "Report a body to learn one clue about the killer.",
            T("room", "Also learn where the killer is", false)),
        R(CustomRole.Sprinter, "Sprinter", RoleTeam.Crew, 0x40E0D0,
            "Finish your tasks to get a kill button with one shot. A wrong shot kills you.",
            T("killNeutrals", "Can kill neutrals", true)),

        R(CustomRole.Cleaner, "Cleaner", RoleTeam.Impostor, 0xD42020,
            "Your kills leave no body behind.",
            N("uses", "Cleans per game", 2, 1, 10, 1)),
        R(CustomRole.Janitor, "Janitor", RoleTeam.Impostor, 0xB22222,
            "Bodies from your kills cannot be reported.",
            N("uses", "Hidden bodies per game", 2, 1, 10, 1)),
        R(CustomRole.Bomber, "Bomber", RoleTeam.Impostor, 0xFF4500,
            "Players standing near your victim are caught in a blast a few seconds later.",
            N("delay", "Blast delay", 5, 1, 15, 1, "s"),
            N("radius", "Blast radius", 2f, 0.5f, 5f, 0.5f),
            N("uses", "Blasts per game", 1, 1, 5, 1)),
        R(CustomRole.Consigliere, "Consigliere", RoleTeam.Impostor, 0xA52A2A,
            "In a meeting, type /cmd check Name to learn that player's exact role.",
            N("uses", "Checks per meeting", 1, 1, 3, 1)),
        R(CustomRole.Escapist, "Escapist", RoleTeam.Impostor, 0xDC143C,
            "You escape being voted out.",
            N("uses", "Escapes per game", 1, 1, 3, 1)),
        R(CustomRole.Miner, "Miner", RoleTeam.Impostor, 0xCD5C5C,
            "Your kills go through Medic shields.",
            T("veteran", "Also ignore Veteran alerts", false)),

        R(CustomRole.Vampire, "Vampire", RoleTeam.Impostor, 0xB00040,
            "Your bite kills the victim a few seconds later, so you can walk away.",
            N("delay", "Bite delay", 6, 2, 15, 1, "s")),
        R(CustomRole.Warper, "Warper", RoleTeam.Impostor, 0x9B59B6,
            "After you kill someone, you teleport to a random vent.",
            N("uses", "Warps per game", 3, 1, 10, 1)),

        R(CustomRole.Jester, "Jester", RoleTeam.Neutral, 0xEC62A5,
            "Win by getting voted out.",
            T("vent", "Can use vents", false)),
        R(CustomRole.Arsonist, "Arsonist", RoleTeam.Neutral, 0xFF6633,
            "In meetings, type /cmd douse Name. Type /cmd ignite once every other living player is doused.",
            N("uses", "Douses per meeting", 2, 1, 5, 1)),
        R(CustomRole.Executioner, "Executioner", RoleTeam.Neutral, 0xC46A2B,
            "Win if your target is voted out. If your target dies another way, you become a Jester.",
            T("jester", "Become Jester if target dies", true)),
        R(CustomRole.Survivor, "Survivor", RoleTeam.Neutral, 0xFFE64D,
            "Win by staying alive until the game ends.",
            N("vests", "Vests per game", 1, 0, 3, 1)),
        R(CustomRole.Amnesiac, "Amnesiac", RoleTeam.Neutral, 0x80CCFF,
            "In a meeting, type /cmd remember Name to take a dead player's role.",
            T("impostor", "Can remember Impostor roles", true)),
        R(CustomRole.Vulture, "Vulture", RoleTeam.Neutral, 0xAB664D,
            "Report bodies to eat them. Eat enough bodies to win.",
            N("bodies", "Bodies needed", 2, 1, 5, 1)),
        R(CustomRole.SerialKiller, "Serial Killer", RoleTeam.Neutral, 0x4169E1,
            "You have a kill button. Win by being the last player standing.",
            T("vent", "Can use vents", true)),
        R(CustomRole.Doomsayer, "Doomsayer", RoleTeam.Neutral, 0x00CC80,
            "In meetings, type /cmd guess Name Role. Guess enough roles to win.",
            N("guesses", "Correct guesses needed", 3, 1, 6, 1),
            N("perMeeting", "Guesses per meeting", 1, 1, 3, 1),
            T("dieOnWrong", "Die on a wrong guess", false)),
        R(CustomRole.Jinx, "Jinx", RoleTeam.Neutral, 0xDDA0DD,
            "Win if someone kills you.",
            T("vent", "Can use vents", false)),
        R(CustomRole.Opportunist, "Opportunist", RoleTeam.Neutral, 0x00FF00,
            "Win with whoever wins, as long as you are alive at the end.",
            N("vests", "Vests per game", 0, 0, 2, 1)),
        R(CustomRole.Bounty, "Bounty Hunter", RoleTeam.Neutral, 0xCD853F,
            "You have a kill button. Kill your marked target to win. Killing anyone else kills you.",
            T("arrow", "Show an arrow to your target", true)),
    };

    private static readonly Dictionary<CustomRole, RoleInfo> ById = All.ToDictionary(role => role.Id);

    public static RoleOption DisableVanilla = RoleOption.Toggle("disableVanilla", "Turn off regular roles in new lobbies", true);
    public static RoleOption MaxNeutrals = RoleOption.Number("maxNeutrals", "Maximum neutrals", 2, 0, 20, 1);
    public static RoleOption ShowRoleOnName = RoleOption.Toggle("showRoleOnName", "Show your role above your name", true);
    public static RoleOption AnnounceResults = RoleOption.Toggle("announceResults", "Announce results in the next lobby", true);

    public static RoleOption FillRoles = RoleOption.Toggle("fillRoles", "Give everyone a modded role when possible", true);
    public static RoleOption ShowRoleInfo = RoleOption.Toggle("showRoleInfo", "Show role info above heads at game start", true);
    public static RoleOption ModNotice = RoleOption.Toggle("modNotice", "Tell players this is a modded game", true);
    public static RoleOption EjectText = RoleOption.Toggle("ejectText", "Show the modded role when someone is ejected", true);
    public static RoleOption MenuBackground = RoleOption.Toggle("menuBackground", "New Year's background on the home screen", true);

    public static RoleOption ShowTasks = RoleOption.Toggle("showTasks", "Show task progress next to your role", true);
    public static RoleOption ShowIds = RoleOption.Toggle("showIds", "Show player numbers in meetings", true);
    public static RoleOption DeathReasons = RoleOption.Toggle("deathReasons", "Dead players see who killed whom", true);
    public static RoleOption RandomSpawn = RoleOption.Toggle("randomSpawn", "Random spawn points", false);
    public static RoleOption ShareLobby = RoleOption.Toggle("shareLobby", "List public lobbies on the lobby board", true);
    public static RoleOption HostBanner = RoleOption.Toggle("hostBanner", "Show the host info banner", true);

    public static RoleOption Mode = RoleOption.Choice("gameMode", "Game mode", 0, "Classic", "Free For All", "Task Race", "Infection", "Chaos");
    public static RoleOption Map = RoleOption.Choice("mapChoice", "Map", 0, "Lobby map", "Random", "Rotation", "Dleks",
        "Blackout Station", "Lockdown HQ", "Frozen Outpost", "Mirror Ship", "Warp Airship", "Toxic Jungle", "Phonk Arena", "Random custom");
    public static RoleOption ModeCooldown = RoleOption.Number("modeCooldown", "Kill cooldown in other modes", 10, 2, 40, 1, "s");
    public static RoleOption ModeSpeed = RoleOption.Number("modeSpeed", "Player speed in other modes", 1.5f, 0.75f, 3f, 0.25f, "x");
    public static RoleOption ChaosSpeed = RoleOption.Toggle("chaosSpeed", "Chaos also changes speed", true);

    public static RoleOption LobbySize = RoleOption.Number("lobbySize", "Lobby size (over 15 needs a Modded server or local game)", 15, 15, 100, 5);
    public static RoleOption PracticeBots = RoleOption.Toggle("practiceBots", "Spawn practice bots (local lobby)", false);
    public static RoleOption PracticeComputer = RoleOption.Toggle("practiceComputer", "Practice computer (local lobby)", false);
    public static RoleOption BotCount = RoleOption.Number("botCount", "Number of practice bots", 7, 1, 99, 1);
    public static RoleOption BotVotes = RoleOption.Choice("botVotes", "Practice bot votes", 0, "Same as me", "Skip", "Random");

    public static RoleOption[] Global => new[] { LobbySize, PracticeBots, BotCount, BotVotes, PracticeComputer, FillRoles, DisableVanilla, MaxNeutrals, ShowRoleOnName, ShowTasks, ShowRoleInfo, ShowIds, DeathReasons, ModNotice, ShareLobby, EjectText, AnnounceResults, RandomSpawn, HostBanner, MenuBackground };
    public static RoleOption[] Modes => new[] { Mode, Map, ModeCooldown, ModeSpeed, ChaosSpeed };

    public static void Load(ConfigFile config)
    {
        foreach (var option in Global)
            option.Entry = config.Bind("General", option.Key, option.Default, option.Title);
        foreach (var option in Modes)
            option.Entry = config.Bind("Modes", option.Key, option.Default, option.Title);

        foreach (var role in All)
        {
            var section = "Role." + role.Id;
            role.CountEntry = config.Bind(section, "Count", 1, "Maximum number of this role.");
            role.ChanceEntry = config.Bind(section, "Chance", role.DefaultChance, "Spawn chance in percent.");
            foreach (var option in role.Options)
                option.Entry = config.Bind(section, option.Key, option.Default, option.Title);
        }

        var migrated = config.Bind("Internal", "ChanceDefaults130", false, "Internal migration flag.");
        if (!migrated.Value)
        {
            foreach (var role in All)
                if (role.ChanceEntry!.Value == 20) role.ChanceEntry.Value = role.DefaultChance;
            migrated.Value = true;
        }
    }

    public static void ResetRoles()
    {
        var config = Plugin.Instance.Config;
        var save = config.SaveOnConfigSet;
        config.SaveOnConfigSet = false;
        foreach (var role in All)
        {
            role.Count = 1;
            role.Chance = role.DefaultChance;
            foreach (var option in role.Options) option.Value = option.Default;
        }
        config.SaveOnConfigSet = save;
        config.Save();
    }

    public static RoleInfo? Find(CustomRole role) => ById.TryGetValue(role, out var info) ? info : null;

    public static RoleInfo Info(CustomRole role) => ById[role];

    public static RoleOption Opt(CustomRole role, string key) => ById[role].Options.First(option => option.Key == key);

    public static RoleTeam TeamOf(CustomRole role) => role switch
    {
        CustomRole.Crewmate => RoleTeam.Crew,
        CustomRole.Impostor => RoleTeam.Impostor,
        _ => ById[role].Team,
    };

    public static string NameOf(CustomRole role) => Find(role)?.Name ?? role.ToString();

    public static string Describe(CustomRole role) => role switch
    {
        CustomRole.Impostor => "Kill the crew and avoid being voted out.",
        CustomRole.Crewmate => "Finish tasks and vote out threats.",
        _ => ById[role].Blurb,
    };

    public static Color ColorOf(CustomRole role) => role switch
    {
        CustomRole.Crewmate => C(0x8CFFFF),
        CustomRole.Impostor => C(0xFF1919),
        _ => ById[role].Color,
    };

    public static string HexOf(CustomRole role) => ColorUtility.ToHtmlStringRGB(ColorOf(role));

    public static string Paint(Color color, string text) => $"<#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

    public static string Colored(CustomRole role, string? text = null) => Paint(ColorOf(role), text ?? NameOf(role));

    public static Color TeamColor(RoleTeam team) => team switch
    {
        RoleTeam.Impostor => C(0xFF1919),
        RoleTeam.Neutral => C(0xFFAB1B),
        _ => C(0x8CFFFF),
    };

    public static string TeamName(RoleTeam team) => team switch
    {
        RoleTeam.Impostor => "Impostor",
        RoleTeam.Neutral => "Neutral",
        _ => "Crewmate",
    };

    public static bool TryParse(string name, out CustomRole role)
    {
        var wanted = Normalize(name);
        if (wanted == "crewmate") { role = CustomRole.Crewmate; return true; }
        if (wanted == "impostor") { role = CustomRole.Impostor; return true; }
        foreach (var info in All)
        {
            if (Normalize(info.Name) == wanted)
            {
                role = info.Id;
                return true;
            }
        }
        role = CustomRole.Crewmate;
        return false;
    }

    private static string Normalize(string value) => value.Replace(" ", "").ToLowerInvariant();
}
