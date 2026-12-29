using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal static class ModSettings
{
    private sealed class Toggle
    {
        public ToggleButtonBehaviour Button = null!;
        public string Label = "";
        public Func<bool> Get = null!;
        public Action<bool> Set = null!;
    }

    private static readonly Dictionary<int, Toggle> Toggles = new();
    private static readonly Dictionary<int, string> Labels = new();
    private static SpriteRenderer? panel;
    private static OptionsMenuBehaviour? owner;

    private static readonly Color On = new(0.95f, 0.72f, 0.2f);
    private static readonly Color Off = new(0.3f, 0.3f, 0.3f);

    public static void Setup(OptionsMenuBehaviour menu)
    {
        if (menu.DisableMouseMovement == null || menu.Background == null) return;
        if (owner == menu && panel != null) return;
        owner = menu;
        Toggles.Clear();
        Labels.Clear();

        var source = menu.DisableMouseMovement;
        panel = Object.Instantiate(menu.Background, menu.transform);
        panel.name = "CustomRolesSettings";
        panel.transform.localScale = new Vector3(0.9f, 0.9f, 1f);
        panel.transform.localPosition += Vector3.back * 8f;
        panel.size += new Vector2(2f, 0f);
        panel.gameObject.SetActive(false);

        PassiveButton? leave = null, back = null;
        foreach (var element in menu.ControllerSelectable)
        {
            if (element == null) continue;
            if (element.name == "LeaveGameButton") leave = element.GetComponent<PassiveButton>();
            if (element.name == "ReturnToGameButton") back = element.GetComponent<PassiveButton>();
        }

        var tab = source.transform.parent.parent.parent;
        var open = MakeButton(source, tab, "Custom Roles Settings", On, Open);
        open.transform.localPosition = leave != null ? leave.transform.localPosition : new Vector3(0f, -2.4f, 1f);
        if (leave != null) leave.transform.localPosition = new Vector3(-1.35f, -2.411f, -1f);
        if (back != null) back.transform.localPosition = new Vector3(1.35f, -2.411f, -1f);

        var close = MakeButton(source, panel.transform, "Back", Off, Close);
        close.transform.localPosition = new Vector3(0f, -2.2f, -6f);

        var items = new List<(string, Func<bool>, Action<bool>)>
        {
            ("Enable Mod", () => Plugin.Enabled.Value, SetEnabled),
            ("Custom Buttons", () => Plugin.CustomButtons.Value, v => Plugin.CustomButtons.Value = v),
            ("Host Banner", () => RoleCatalog.HostBanner.On, v => RoleCatalog.HostBanner.Value = v ? 1 : 0),
            ("Home Background", () => RoleCatalog.MenuBackground.On, v =>
            {
                RoleCatalog.MenuBackground.Value = v ? 1 : 0;
                if (!v) HomeScreenPatch.Remove();
            }),
            ("Show Task Progress", () => RoleCatalog.ShowTasks.On, v => RoleCatalog.ShowTasks.Value = v ? 1 : 0),
            ("Show Player Numbers", () => RoleCatalog.ShowIds.On, v => RoleCatalog.ShowIds.Value = v ? 1 : 0),
            ("Role Info at Start", () => RoleCatalog.ShowRoleInfo.On, v => RoleCatalog.ShowRoleInfo.Value = v ? 1 : 0),
            ("Modded Game Notice", () => RoleCatalog.ModNotice.On, v => RoleCatalog.ModNotice.Value = v ? 1 : 0),
            ("Share Public Lobby", () => RoleCatalog.ShareLobby.On, v => RoleCatalog.ShareLobby.Value = v ? 1 : 0),
        };

        for (var i = 0; i < items.Count; i++)
        {
            var (label, get, set) = items[i];
            var button = Object.Instantiate(source, panel.transform);
            button.name = "CustomRolesToggle_" + label;
            button.transform.localPosition = new Vector3(i % 2 == 0 ? -1.5f : 1.5f, 1.8f - (i / 2) * 0.7f, -6f);
            var toggle = new Toggle { Button = button, Label = label, Get = get, Set = set };
            Toggles[button.GetInstanceID()] = toggle;
            var passive = button.GetComponent<PassiveButton>();
            passive.OnClick = new Button.ButtonClickedEvent();
            passive.OnClick.AddListener((Action)(() => Guard.Run("ModToggle", () =>
            {
                toggle.Set(!toggle.Get());
                Refresh(toggle);
            })));
            Refresh(toggle);
        }
    }

    private static ToggleButtonBehaviour MakeButton(ToggleButtonBehaviour source, Transform parent, string label, Color color, Action click)
    {
        var button = Object.Instantiate(source, parent);
        button.name = "CustomRolesButton_" + label;
        Labels[button.GetInstanceID()] = label;
        button.Text.text = label;
        Paint(button, color);
        var passive = button.GetComponent<PassiveButton>();
        passive.OnClick = new Button.ButtonClickedEvent();
        passive.OnClick.AddListener((Action)(() => Guard.Run("ModButton", click)));
        return button;
    }

    private static void Paint(ToggleButtonBehaviour button, Color color)
    {
        button.Background.color = color;
        if (button.Rollover != null) button.Rollover.ChangeOutColor(color);
    }

    private static void Refresh(Toggle toggle)
    {
        var on = toggle.Get();
        toggle.Button.Text.text = $"{toggle.Label}: {(on ? "On" : "Off")}";
        Paint(toggle.Button, on ? On : Off);
    }

    public static bool HandleText(ToggleButtonBehaviour button)
    {
        var id = button.GetInstanceID();
        if (Toggles.TryGetValue(id, out var toggle))
        {
            Refresh(toggle);
            return true;
        }
        if (Labels.TryGetValue(id, out var label))
        {
            button.Text.text = label;
            return true;
        }
        return false;
    }

    private static void Open()
    {
        if (panel == null) return;
        foreach (var toggle in Toggles.Values) if (toggle.Button != null) Refresh(toggle);
        panel.gameObject.SetActive(true);
    }

    public static void Close()
    {
        if (panel != null) panel.gameObject.SetActive(false);
    }

    private static void SetEnabled(bool on)
    {
        Plugin.Enabled.Value = on;
        var inGame = AmongUsClient.Instance != null && AmongUsClient.Instance.IsGameStarted;
        if (inGame)
        {
            if (HudManager.InstanceExists && HudManager.Instance.Notifier != null)
                HudManager.Instance.Notifier.AddDisconnectMessage("The mod will switch after this game.");
            PendingSwitch = true;
            return;
        }
        Apply(on);
    }

    public static bool PendingSwitch;

    public static void Apply(bool on)
    {
        PendingSwitch = false;
        if (on) Plugin.Enable();
        else Plugin.Disable();
    }
}

[HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.Start))]
internal static class ModSettingsPatch
{
    public static void Postfix(OptionsMenuBehaviour __instance) => Guard.Run("ModSettings", () => ModSettings.Setup(__instance));
}

[HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.Close))]
internal static class ModSettingsClosePatch
{
    public static void Postfix() => Guard.Run("ModSettingsClose", ModSettings.Close);
}

[HarmonyPatch(typeof(ToggleButtonBehaviour), nameof(ToggleButtonBehaviour.ResetText))]
internal static class ModToggleTextPatch
{
    public static bool Prefix(ToggleButtonBehaviour __instance) => !ModSettings.HandleText(__instance);
}

[HarmonyPatch(typeof(LobbyBehaviour), nameof(LobbyBehaviour.Start))]
internal static class ModSwitchPatch
{
    public static void Prefix() => Guard.Run("ModSwitch", () =>
    {
        if (ModSettings.PendingSwitch) ModSettings.Apply(Plugin.Enabled.Value);
    });
}

[HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
internal static class ModSwitchMenuPatch
{
    public static void Prefix() => Guard.Run("ModSwitchMenu", () =>
    {
        if (ModSettings.PendingSwitch) ModSettings.Apply(Plugin.Enabled.Value);
    });
}
