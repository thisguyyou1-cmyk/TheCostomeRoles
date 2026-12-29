using BepInEx.Configuration;
using HarmonyLib;
using MiraAPI.LocalSettings;
using MiraAPI.LocalSettings.Attributes;
using MiraAPI.LocalSettings.SettingTypes;
using MiraAPI.PluginLoading;
using MiraAPI.Utilities;
using MiraAPI.Utilities.Assets;
using UnityEngine;

namespace TheCustomRoles;

public sealed class ModSettings : LocalSettingsTab
{
    public static ModSettings Current => LocalSettingsTabSingleton<ModSettings>.Instance;

    public override string TabName => Plugin.Name;

    public override LocalSettingTabAppearance TabAppearance => new()
    {
        TabButtonColor = new Color(1f, 0.83f, 0.29f),
        TabButtonHoverColor = new Color(1f, 0.65f, 0.15f),
        TabIcon = MiraAssets.CrewmateFile,
        HideIconOnHover = false,
        ToggleActiveColor = new Color(0.95f, 0.72f, 0.2f),
        ToggleInactiveColor = new Color(0.35f, 0.35f, 0.35f),
        ToggleHoverColor = new Color(1f, 0.85f, 0.4f),
        ButtonColor = new Color(0.3f, 0.55f, 0.85f),
        ButtonHoverColor = new Color(0.45f, 0.7f, 1f),
        NumberColor = new Color(0.3f, 0.55f, 0.85f),
        NumberHoverColor = new Color(0.45f, 0.7f, 1f),
    };

    [LocalToggleSetting("Enable Mod")]
    public ConfigEntry<bool> Enabled { get; }

    [LocalToggleSetting("Custom Buttons")]
    public ConfigEntry<bool> CustomButtons { get; }

    [LocalToggleSetting("Pop-up Alerts")]
    public ConfigEntry<bool> Alerts { get; }

    [LocalToggleSetting("Game Timer")]
    public ConfigEntry<bool> Timer { get; }

    [LocalToggleSetting("Show FPS")]
    public ConfigEntry<bool> Fps { get; }

    [LocalToggleSetting("Auto Start")]
    public ConfigEntry<bool> AutoStart { get; }

    [LocalNumberSetting("Auto Start At", "Players needed before the game starts by itself.", 4, 100, 1)]
    public ConfigEntry<float> AutoStartPlayers { get; }

    [LocalNumberSetting("Auto Start Delay", "Seconds to wait before auto start.", 5, 60, 5, MiraNumberSuffixes.Seconds)]
    public ConfigEntry<float> AutoStartDelay { get; }

    [LocalToggleSetting("Skip Start Warning")]
    public ConfigEntry<bool> SkipWarning { get; }

    [LocalSettingsButton]
    public LocalSettingsButton ResetRoles { get; } = new("Reset Roles", () => Guard.Run("ResetRoles", () =>
    {
        RoleCatalog.ResetRoles();
        MiraBridge.Toast("All roles were reset to their defaults.");
    }));

    [LocalSettingsButton]
    public LocalSettingsButton OpenConfig { get; } = new("Open Config Folder", () => Guard.Run("OpenConfig", () =>
        Application.OpenURL("file:///" + BepInEx.Paths.ConfigPath.Replace('\\', '/'))));

    internal readonly ConfigEntry<bool> ScaleMigrated;

    public ModSettings(ConfigFile config) : base(config)
    {
        Enabled = config.Bind("Client", "ModEnabled", true, "Turns The Custom Roles on or off.");
        CustomButtons = config.Bind("Client", "CustomButtons", true, "Shows custom ability buttons.");
        Alerts = config.Bind("Client", "Alerts", true, "Shows pop-up alerts for your role.");
        Timer = config.Bind("Client", "GameTimer", true, "Shows how long the game has lasted.");
        Fps = config.Bind("Client", "ShowFps", false, "Shows your frames per second.");
        AutoStart = config.Bind("Hosting", "AutoStart", false, "Starts the game once enough players join.");
        AutoStartPlayers = config.Bind("Hosting", "AutoStartPlayers", 10f, "");
        AutoStartDelay = config.Bind("Hosting", "AutoStartDelay", 15f, "");
        SkipWarning = config.Bind("Hosting", "SkipStartWarning", true, "Skips the warning about a small lobby.");
        ScaleMigrated = config.Bind("Internal", "ScaleMigrated", false, "Internal migration flag.");
    }

    internal void LinkOptions()
    {
        Link(RoleCatalog.HostBanner, "Host Banner");
        Link(RoleCatalog.MenuBackground, "Home Background");
        Link(RoleCatalog.ShowTasks, "Task Progress");
        Link(RoleCatalog.ShowIds, "Player Numbers");
        Link(RoleCatalog.ShowRoleInfo, "Role Info at Start");
        Link(RoleCatalog.ModNotice, "Modded Game Notice");
        Link(RoleCatalog.ShareLobby, "Share Public Lobby");
        Link(RoleCatalog.RandomSpawn, "Random Spawns");
    }

    private static void Link(RoleOption option, string label)
    {
        if (option.Entry != null) _ = new OptionToggle(option, label);
    }

    public override void OnOptionChanged(ConfigEntryBase configEntry)
    {
        Guard.Run("ModSetting", () =>
        {
            if (configEntry == Enabled) SetEnabled(Enabled.Value);
            if (configEntry == RoleCatalog.MenuBackground.Entry && !RoleCatalog.MenuBackground.On) HomeScreenPatch.Remove();
        });
    }

    private static void SetEnabled(bool on)
    {
        var inGame = AmongUsClient.Instance != null && AmongUsClient.Instance.IsGameStarted;
        if (inGame)
        {
            MiraBridge.Toast("The mod will switch after this game.");
            PendingSwitch = true;
            return;
        }
        Apply(on);
    }

    internal static bool PendingSwitch;

    internal static void Apply(bool on)
    {
        PendingSwitch = false;
        if (on) Plugin.Enable();
        else Plugin.Disable();
    }
}

[MiraIgnore]
internal sealed class OptionToggle : LocalToggleSetting
{
    private readonly RoleOption option;

    public OptionToggle(RoleOption option, string label) : base(typeof(ModSettings), option.Entry!, label, option.Title) => this.option = option;

    public override bool GetValue() => option.On;

    public override void SetValue(bool value)
    {
        option.Value = value ? 1f : 0f;
        Tab?.OnOptionChanged(ConfigEntry);
    }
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
