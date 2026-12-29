using AmongUs.GameOptions;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal static class PracticeComputer
{
    internal sealed class Item
    {
        public string Label = "";
        public Color Color = Color.white;
        public Action Run = null!;
        public Func<bool> Checked = () => false;
    }

    private static readonly Dictionary<string, List<Item>> Folders = new();
    private static readonly Dictionary<int, Item> Buttons = new();

    public static bool TryGet(TaskAddButton button, out Item item) => Buttons.TryGetValue(button.GetInstanceID(), out item!);

    public static void Setup(TaskAdderGame game)
    {
        Folders.Clear();
        Buttons.Clear();
        var root = game.Root;
        if (root == null) return;

        foreach (var folder in root.SubFolders) if (folder != null) Object.Destroy(folder.gameObject);
        root.SubFolders.Clear();

        AddFolder(game, root, "Crew Roles", RoleCatalog.TeamColor(RoleTeam.Crew), RoleItems(RoleTeam.Crew, null));
        AddFolder(game, root, "Impostor Roles", RoleCatalog.TeamColor(RoleTeam.Impostor), RoleItems(RoleTeam.Impostor, null));
        AddFolder(game, root, "Neutral Roles", RoleCatalog.TeamColor(RoleTeam.Neutral), RoleItems(RoleTeam.Neutral, null));

        var botList = Net.Players().Where(Practice.IsBot).ToList();
        var bots = botList.Count > 0 ? NewFolder(game, root, "Bot Roles", new Color(0.7f, 0.7f, 0.75f)) : null;
        foreach (var bot in botList)
        {
            var id = bot.PlayerId;
            var folder = NewFolder(game, bots!, Net.Name(bot), Palette.PlayerColors[Mathf.Clamp(bot.Data.DefaultOutfit.ColorId, 0, Palette.PlayerColors.Length - 1)]);
            foreach (var team in new[] { RoleTeam.Crew, RoleTeam.Impostor, RoleTeam.Neutral })
                AddFolder(game, folder, RoleCatalog.TeamName(team), RoleCatalog.TeamColor(team), RoleItems(team, id), $"{id}:{team}");
        }

        AddFolder(game, root, "Tools", new Color(1f, 0.83f, 0.29f), new List<Item>
        {
            new() { Label = "Revive everyone", Color = new Color(0.4f, 1f, 0.5f), Run = Practice.ReviveAll },
            new() { Label = "Reset abilities", Color = new Color(0.4f, 0.8f, 1f), Run = Practice.ResetAbilities },
            new() { Label = "Bring bots here", Color = new Color(1f, 0.8f, 0.3f), Run = Practice.GatherBots },
            new() { Label = "Spread bots out", Color = new Color(0.9f, 0.6f, 1f), Run = Practice.PlaceBots },
            new() { Label = "Allow game to end", Color = new Color(1f, 0.4f, 0.4f), Run = () => Practice.EndGameAllowed = !Practice.EndGameAllowed, Checked = () => Practice.EndGameAllowed },
        });

        game.GoToRoot();
    }

    private static List<Item> RoleItems(RoleTeam team, byte? target)
    {
        var roles = new List<CustomRole>();
        if (team == RoleTeam.Crew) roles.Add(CustomRole.Crewmate);
        if (team == RoleTeam.Impostor) roles.Add(CustomRole.Impostor);
        roles.AddRange(RoleCatalog.All.Where(r => r.Team == team).Select(r => r.Id));

        return roles.Select(role => new Item
        {
            Label = RoleCatalog.NameOf(role),
            Color = RoleCatalog.ColorOf(role),
            Run = () =>
            {
                var player = target.HasValue ? Net.Find(target.Value) : PlayerControl.LocalPlayer;
                if (player != null) Practice.SetRole(player, role);
            },
            Checked = () =>
            {
                var player = target.HasValue ? Net.Find(target.Value) : PlayerControl.LocalPlayer;
                return player != null && Game.Role(player) == role;
            },
        }).ToList();
    }

    private static TaskFolder NewFolder(TaskAdderGame game, TaskFolder parent, string name, Color color)
    {
        var folder = Object.Instantiate(game.RootFolderPrefab, game.transform);
        folder.gameObject.SetActive(false);
        folder.FolderName = name;
        folder.currentFolderColor = color;
        if (folder.folderSpriteRenderer != null) folder.folderSpriteRenderer.color = color;
        if (folder.buttonRolloverHandler != null)
        {
            folder.buttonRolloverHandler.OutColor = color;
            folder.buttonRolloverHandler.UnselectedColor = color;
        }
        parent.SubFolders.Add(folder);
        return folder;
    }

    private static void AddFolder(TaskAdderGame game, TaskFolder parent, string name, Color color, List<Item> items, string? key = null)
    {
        var folder = NewFolder(game, parent, name, color);
        folder.name = "Practice:" + (key ?? name);
        Folders[folder.name] = items;
    }

    public static void Fill(TaskAdderGame game, TaskFolder folder)
    {
        Buttons.Clear();
        var key = folder.name.Replace("(Clone)", "");
        if (!Folders.TryGetValue(key, out var items)) return;

        var x = 0f;
        var y = 0f;
        var width = game.fileWidth > 0f ? game.fileWidth : 1.2f;
        var line = game.lineWidth > 0f ? game.lineWidth : 6f;
        var basis = RoleManager.Instance.GetRole(RoleTypes.Crewmate);
        var rows = Mathf.CeilToInt(items.Count / Mathf.Max(1f, Mathf.Floor(line / width) + 1f));
        var scale = rows > 4 ? 0.8f : 1f;

        foreach (var item in items)
        {
            var button = Object.Instantiate(game.RoleButton);
            button.gameObject.SetActive(true);
            button.Role = basis;
            Buttons[button.GetInstanceID()] = item;
            Visuals.Untranslate(button.Text);
            button.Text.text = item.Label;
            button.FileImage.color = item.Color;
            if (button.RolloverHandler != null)
            {
                button.RolloverHandler.OutColor = item.Color;
                button.RolloverHandler.UnselectedColor = item.Color;
            }
            button.transform.SetParent(game.TaskParent, false);
            button.transform.localPosition = new Vector3(x, y, 0f);
            button.transform.localScale = Vector3.one * scale;
            game.ActiveItems.Add(button.transform);
            if (button.Button != null && ControllerManager.Instance != null)
                ControllerManager.Instance.AddSelectableUiElement(button.Button);

            x += width * scale;
            if (x > line)
            {
                x = 0f;
                y -= 1.15f * scale;
            }
        }
    }

    public static void Refresh(TaskAddButton button, Item item)
    {
        if (button.Overlay == null) return;
        button.Overlay.sprite = button.CheckImage;
        button.Overlay.enabled = item.Checked();
    }

    public static void Click(Item item) => item.Run();

    public static Minigame? Prefab;

    public static bool Open()
    {
        if (!Practice.Computer || !Guard.Live || Prefab == null || Minigame.Instance != null || Camera.main == null) return false;
        var game = Object.Instantiate(Prefab);
        game.transform.SetParent(Camera.main.transform, false);
        game.transform.localPosition = new Vector3(0f, 0f, -50f);
        game.Begin(null);
        return true;
    }
}

[HarmonyPatch(typeof(SystemConsole), nameof(SystemConsole.Start))]
internal static class PracticeConsolePatch
{
    public static void Prefix(SystemConsole __instance) => Guard.Run("PracticeConsole", () =>
    {
        if (!__instance.FreeplayOnly || !Practice.Computer || __instance.MinigamePrefab == null) return;
        if (__instance.MinigamePrefab.TryCast<TaskAdderGame>() == null) return;
        PracticeComputer.Prefab = __instance.MinigamePrefab;
        __instance.FreeplayOnly = false;
    });
}

[HarmonyPatch(typeof(TaskAdderGame), nameof(TaskAdderGame.Begin))]
internal static class PracticeComputerBeginPatch
{
    public static void Postfix(TaskAdderGame __instance) => Guard.Run("PracticeComputer", () =>
    {
        if (Practice.Computer && Guard.Live) PracticeComputer.Setup(__instance);
    });
}

[HarmonyPatch(typeof(TaskAdderGame), nameof(TaskAdderGame.ShowFolder))]
internal static class PracticeFolderPatch
{
    public static void Postfix(TaskAdderGame __instance, [HarmonyArgument(0)] TaskFolder folder) => Guard.Run("PracticeFolder", () =>
    {
        if (Practice.Computer && Guard.Live && folder != null) PracticeComputer.Fill(__instance, folder);
    });
}

[HarmonyPatch(typeof(TaskAddButton), nameof(TaskAddButton.Start))]
internal static class PracticeButtonStartPatch
{
    public static bool Prefix(TaskAddButton __instance)
    {
        if (!PracticeComputer.TryGet(__instance, out var item)) return true;
        PracticeComputer.Refresh(__instance, item);
        return false;
    }
}

[HarmonyPatch(typeof(TaskAddButton), nameof(TaskAddButton.Update))]
internal static class PracticeButtonUpdatePatch
{
    public static bool Prefix(TaskAddButton __instance)
    {
        if (!PracticeComputer.TryGet(__instance, out var item)) return true;
        PracticeComputer.Refresh(__instance, item);
        return false;
    }
}

[HarmonyPatch(typeof(TaskAddButton), nameof(TaskAddButton.AddTask))]
internal static class PracticeButtonClickPatch
{
    public static bool Prefix(TaskAddButton __instance)
    {
        if (!PracticeComputer.TryGet(__instance, out var item)) return true;
        Guard.Run("PracticeButton", () => PracticeComputer.Click(item));
        return false;
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
internal static class PracticeKeyPatch
{
    public static void Postfix()
    {
        if (Input.GetKeyDown(KeyCode.F8) && Practice.Computer && Guard.Live && MeetingHud.Instance == null)
            Guard.Run("PracticeKey", () => PracticeComputer.Open());
    }
}
