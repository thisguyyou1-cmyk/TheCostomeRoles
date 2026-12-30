using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using BepInEx.Configuration;
using HarmonyLib;
using InnerNet;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal sealed class SharedLobby
{
    public string Code = "";
    public string Region = "";
    public int Players;
    public int Max;
    public int Map;
    public int Mode;
    public bool Open;
    public long Time;
    public long Seq;

    public static readonly string[] Regions = { "North America", "Europe", "Asia", "Modded NA (MNA)", "Modded EU (MEU)", "Modded Asia (MAS)" };
    public static readonly string[] Maps = { "The Skeld", "MIRA HQ", "Polus", "Dleks", "The Airship", "The Fungle" };

    public string MapName => Maps[Math.Clamp(Map, 0, Maps.Length - 1)];
    public string ModeName => Modes.Name((Mode)Math.Clamp(Mode, 0, 4));

    public string Encode() => $"TCR1|{Code}|{Array.IndexOf(Regions, Region)}|{Players}|{Max}|{Map}|{Mode}|{(Open ? 1 : 0)}|{Seq}";

    public static SharedLobby? Decode(string text, long time)
    {
        var parts = text.Split('|');
        if (parts.Length != 9 || parts[0] != "TCR1") return null;
        var code = parts[1];
        if (code.Length != 6 || !code.All(c => c is >= 'A' and <= 'Z')) return null;
        var n = new int[6];
        for (var i = 0; i < 6; i++)
            if (!int.TryParse(parts[i + 2], out n[i])) return null;
        if (n[0] < 0 || n[0] >= Regions.Length || n[1] < 0 || n[2] < 4 || n[2] > BigLobbies.Limit || n[1] > n[2]) return null;
        if (!long.TryParse(parts[8], out var seq)) return null;
        if (n[3] < 0 || n[3] >= Maps.Length || n[4] < 0 || n[4] > 4) return null;
        return new SharedLobby { Code = code, Region = Regions[n[0]], Players = n[1], Max = n[2], Map = n[3], Mode = n[4], Open = n[5] == 1, Time = time, Seq = seq };
    }
}

internal static class LobbyBoard
{
    private const string Topic = "https://ntfy.sh/the-custom-roles-public-lobbies-v1";
    private const float Heartbeat = 240f;
    private const float MinGap = 45f;
    private const int Lifetime = 600;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly ConcurrentQueue<Action> Main = new();
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static ConfigEntry<string> Webhook = null!;

    private static long lastSeq;
    private static SharedLobby? posted;
    private static string postedText = "";
    private static float lastPost = -1000f;
    private static float nextCheck;
    private static int announced = int.MinValue;
    private static string webhookMessage = "";
    private static string webhookCode = "";

    public static List<SharedLobby> Lobbies = new();
    private static bool fetching;
    private static float nextFetch;

    public static void Load(ConfigFile config)
    {
        Webhook = config.Bind("Lobby", "DiscordWebhook", "", "Optional Discord webhook URL. Public lobbies are posted there automatically.");
    }

    public static string? Code()
    {
        var client = AmongUsClient.Instance;
        if (client == null || client.NetworkMode != NetworkModes.OnlineGame || !client.IsInGame) return null;
        var code = GameCode.IntToGameName(client.GameId);
        return code != null && code.Length == 6 ? code : null;
    }

    public static string Region()
    {
        if (!ServerManager.InstanceExists || ServerManager.Instance.CurrentRegion == null) return "";
        return ServerManager.Instance.CurrentRegion.Name ?? "";
    }

    private static SharedLobby? Current()
    {
        var code = Code();
        if (code == null) return null;
        var options = GameOptionsManager.Instance != null ? GameOptionsManager.Instance.currentNormalGameOptions : null;
        if (options == null) return null;
        var max = Math.Clamp(options.MaxPlayers, 4, BigLobbies.Limit);
        var players = GameData.Instance != null ? GameData.Instance.PlayerCount : 1;
        var map = CustomMaps.Selected is { } custom ? (int)custom.Base : RoleCatalog.Map.Int == 3 ? (int)MapNames.Dleks : options.MapId;
        return new SharedLobby
        {
            Code = code,
            Region = Region(),
            Players = Math.Clamp(players, 1, max),
            Max = max,
            Map = Math.Clamp(map, 0, 5),
            Mode = (int)Modes.Selected,
            Open = true,
        };
    }

    public static string Invite()
    {
        var lobby = Current();
        if (lobby == null) return "";
        return $"Join my Among Us lobby with The Custom Roles! No mod needed.\nCode: {lobby.Code}\nServer: {lobby.Region}\nMode: {lobby.ModeName} ({lobby.Players}/{lobby.Max} players)";
    }

    public static void CopyInvite()
    {
        var invite = Invite();
        if (invite.Length == 0 || PlayerControl.LocalPlayer == null) return;
        GUIUtility.systemCopyBuffer = invite;
        Net.Whisper(PlayerControl.LocalPlayer, "Invite copied. Paste it anywhere to invite people.\n" + invite, "<#FFD54A>Lobby invite</color>");
    }

    public static void Tick()
    {
        while (Main.TryDequeue(out var action)) action();
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 1f;

        var client = AmongUsClient.Instance;
        var share = RoleCatalog.ShareLobby.On && Round.Allowed && client.IsGamePublic && LobbyBehaviour.Instance != null && !client.IsGameStarted;
        var lobby = share ? Current() : null;
        if (lobby != null && !SharedLobby.Regions.Contains(lobby.Region)) lobby = null;
        if (lobby == null)
        {
            Close();
            return;
        }

        if (announced != client.GameId && PlayerControl.LocalPlayer != null)
        {
            announced = client.GameId;
            Net.Whisper(PlayerControl.LocalPlayer,
                "Your public lobby is now listed on The Custom Roles lobby board so other players can find it. Only the code, server, player count, map, and mode are shared. Turn this off in The Custom Roles settings tab. Type /invite to copy an invite.",
                "<#FFD54A>Public lobby shared</color>");
        }

        var text = lobby.Encode();
        var since = Time.unscaledTime - lastPost;
        var fresh = posted == null || posted.Code != lobby.Code;
        if (!fresh && since < MinGap) return;
        if (!fresh && text == postedText && since < Heartbeat) return;
        if (posted != null && posted.Code != lobby.Code) Close();
        posted = lobby;
        postedText = text;
        lastPost = Time.unscaledTime;
        Send(lobby);
    }

    public static void Close()
    {
        if (posted == null) return;
        posted.Open = false;
        Send(posted);
        posted = null;
        postedText = "";
    }

    private static void Send(SharedLobby lobby)
    {
        lobby.Seq = Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), lastSeq + 1);
        lastSeq = lobby.Seq;
        var body = lobby.Encode();
        var hook = Webhook.Value.Trim();
        var code = lobby.Code;
        var open = lobby.Open;
        var discord = open
            ? $"**The Custom Roles lobby is open!**\nCode: `{lobby.Code}`\nServer: {lobby.Region}\nMode: {lobby.ModeName}\nMap: {lobby.MapName}\nPlayers: {lobby.Players}/{lobby.Max}\nNo mod needed. Join from Play > Online > Enter Code."
            : $"The Custom Roles lobby `{lobby.Code}` is closed or in a game.";
        _ = Task.Run(async () =>
        {
            await Gate.WaitAsync();
            try
            {
                try
                {
                    using var response = await Http.PostAsync(Topic, new StringContent(body, Encoding.UTF8, "text/plain"));
                    if (!response.IsSuccessStatusCode) Plugin.Instance.Log.LogWarning($"Lobby board answered {(int)response.StatusCode}");
                }
                catch (Exception ex) { Plugin.Instance.Log.LogWarning($"Lobby board unavailable: {ex.Message}"); }

                if (hook.StartsWith("https://discord.com/api/webhooks/", StringComparison.Ordinal) || hook.StartsWith("https://discordapp.com/api/webhooks/", StringComparison.Ordinal))
                {
                    try { await PostDiscord(hook, code, open, discord); }
                    catch (Exception ex) { Plugin.Instance.Log.LogWarning($"Discord webhook failed: {ex.Message}"); }
                }
            }
            finally { Gate.Release(); }
        });
    }

    private static async Task PostDiscord(string hook, string code, bool open, string content)
    {
        var json = JsonSerializer.Serialize(new { content, allowed_mentions = new { parse = Array.Empty<string>() } });
        using var payload = new StringContent(json, Encoding.UTF8, "application/json");
        if (webhookCode == code && webhookMessage.Length > 0)
        {
            using var patch = new HttpRequestMessage(HttpMethod.Patch, $"{hook}/messages/{webhookMessage}") { Content = payload };
            using var updated = await Http.SendAsync(patch);
            if (updated.IsSuccessStatusCode) return;
            webhookMessage = "";
            if (!open) return;
            using var retry = new StringContent(json, Encoding.UTF8, "application/json");
            await Create(hook, code, retry);
            return;
        }
        if (open) await Create(hook, code, payload);
    }

    private static async Task Create(string hook, string code, HttpContent payload)
    {
        using var response = await Http.PostAsync(hook + "?wait=true", payload);
        if (!response.IsSuccessStatusCode)
        {
            Plugin.Instance.Log.LogWarning($"Discord webhook answered {(int)response.StatusCode}");
            return;
        }
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        webhookMessage = doc.RootElement.GetProperty("id").GetString() ?? "";
        webhookCode = code;
    }

    public static void Fetch()
    {
        while (Main.TryDequeue(out var action)) action();
        if (fetching || Time.unscaledTime < nextFetch) return;
        fetching = true;
        nextFetch = Time.unscaledTime + 30f;
        _ = Task.Run(async () =>
        {
            List<SharedLobby>? result = null;
            try
            {
                var text = await Http.GetStringAsync($"{Topic}/json?poll=1&since={Lifetime}s");
                result = Parse(text, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            }
            catch (Exception ex) { Plugin.Instance.Log.LogWarning($"Could not load the lobby board: {ex.Message}"); }
            Main.Enqueue(() =>
            {
                fetching = false;
                if (result != null) Lobbies = result;
            });
        });
    }

    public static List<SharedLobby> Parse(string text, long now)
    {
        var latest = new Dictionary<string, SharedLobby>();
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (!root.TryGetProperty("message", out var message) || !root.TryGetProperty("time", out var time)) continue;
                var lobby = SharedLobby.Decode(message.GetString() ?? "", time.GetInt64());
                if (lobby == null) continue;
                if (!latest.TryGetValue(lobby.Code, out var old) || lobby.Seq >= old.Seq) latest[lobby.Code] = lobby;
            }
            catch (Exception) { }
        }
        return latest.Values
            .Where(l => l.Open && l.Players < l.Max && now - l.Time < Lifetime)
            .OrderByDescending(l => l.Players)
            .ThenByDescending(l => l.Time)
            .Take(20)
            .ToList();
    }

    public static SharedLobby? Recommended()
    {
        var region = Region();
        return Lobbies.FirstOrDefault(l => l.Region == region) ?? Lobbies.FirstOrDefault();
    }
}

internal static class LobbyBoardMenu
{
    private static MainMenuManager? owner;
    private static TextMeshPro? home;
    private static PassiveButton? join;
    private static readonly List<TextMeshPro> joinLabels = new();
    private static float nextRefresh;
    private static SharedLobby? shown;

    public static void Update(MainMenuManager menu)
    {
        if (owner != menu)
        {
            Clear();
            owner = menu;
        }
        LobbyBoard.Fetch();
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 1f;

        shown = LobbyBoard.Recommended();
        if (home == null)
        {
            var go = new GameObject("CustomRolesLobbyBoard");
            go.transform.SetParent(menu.transform);
            go.transform.position = new Vector3(0f, -2.15f, 0f);
            home = go.AddComponent<TextMeshPro>();
            home.alignment = TextAlignmentOptions.Center;
            home.fontSize = 2f;
            home.color = Color.white;
            home.outlineColor = new Color32(0, 0, 0, 255);
            home.outlineWidth = 0.2f;
            home.enableWordWrapping = false;
        }
        home.text = shown == null ? "" : $"<#7CFF8A>Recommended lobby:</color> {Describe(shown)}  <#FFD54A>(Play > Online)</color>";
        home.gameObject.SetActive(shown != null && menu.finishStartup && (menu.mainMenuUI == null || menu.mainMenuUI.activeInHierarchy));

        if (join == null && shown != null) CreateJoin(menu);
        if (join != null)
        {
            join.gameObject.SetActive(shown != null);
            if (shown != null)
                foreach (var label in joinLabels) if (label != null) label.text = $"JOIN {shown.Code}";
        }
    }

    private static string Describe(SharedLobby l) => $"{l.Code} - {l.Region} - {l.ModeName} - {l.Players}/{l.Max}";

    private static void CreateJoin(MainMenuManager menu)
    {
        var source = menu.createGameButton;
        var container = menu.onlineButtonsContainer;
        if (source == null || container == null) return;

        var bottom = float.MaxValue;
        var height = 0.8f;
        foreach (var button in container.GetComponentsInChildren<PassiveButton>(true))
        {
            if (button == menu.backButtonOnline) continue;
            var y = button.transform.position.y;
            if (y < bottom) bottom = y;
        }
        var box = source.GetComponentInChildren<Collider2D>(true);
        if (box != null && box.bounds.size.y > 0.1f) height = box.bounds.size.y;
        else if (box != null && box.TryCast<BoxCollider2D>() is { } b) height = b.size.y * source.transform.lossyScale.y;
        if (bottom == float.MaxValue) bottom = source.transform.position.y;

        join = Object.Instantiate(source, container);
        join.name = "CustomRolesJoinLobby";
        join.transform.position = new Vector3(source.transform.position.x, bottom - height * 1.15f, source.transform.position.z);
        join.Colliders = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Collider2D>(join.GetComponentsInChildren<Collider2D>(true).ToArray());
        foreach (var glyph in join.GetComponentsInChildren<ActionMapGlyphDisplay>(true)) glyph.gameObject.SetActive(false);
        foreach (var part in new[] { join.inactiveSprites, join.activeSprites, join.selectedSprites })
        {
            var renderer = part != null ? part.GetComponent<SpriteRenderer>() : null;
            if (renderer != null) renderer.color = new Color(0.3f, 0.75f, 0.35f);
        }
        joinLabels.Clear();
        foreach (var label in join.GetComponentsInChildren<TextMeshPro>(true))
        {
            Visuals.Untranslate(label);
            label.enableWordWrapping = false;
            joinLabels.Add(label);
        }
        join.OnClick = new Button.ButtonClickedEvent();
        join.OnClick.AddListener((Action)(() => Guard.Run("JoinSharedLobby", Join)));
        join.SetButtonEnableState(true);
    }

    private static void Join()
    {
        var menu = owner;
        var lobby = shown;
        if (menu == null || lobby == null || menu.animating) return;

        if (ServerManager.InstanceExists && LobbyBoard.Region() != lobby.Region)
            foreach (var region in ServerManager.Instance.AvailableRegions)
                if (region != null && region.Name == lobby.Region)
                {
                    ServerManager.Instance.SetRegion(region);
                    break;
                }

        menu.OpenEnterCodeMenu(false);
        var enter = menu.enterCodeButtons != null ? menu.enterCodeButtons.GetComponentInChildren<EnterCodeManager>(true) : null;
        if (enter == null || enter.enterCodeField == null) return;
        enter.enterCodeField.SetText(lobby.Code);
        if (!enter.enterCodeField.SendOnFullChars) enter.LookForGame();
    }

    public static void Clear()
    {
        if (home != null) Object.Destroy(home.gameObject);
        if (join != null) Object.Destroy(join.gameObject);
        home = null;
        join = null;
        joinLabels.Clear();
        owner = null;
    }
}

[HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.LateUpdate))]
internal static class LobbyBoardMenuPatch
{
    private static float nextError;

    public static void Postfix(MainMenuManager __instance)
    {
        try { LobbyBoardMenu.Update(__instance); }
        catch (Exception ex)
        {
            if (Time.time < nextError) return;
            nextError = Time.time + 10f;
            Plugin.Error("LobbyBoard", ex);
        }
    }
}
