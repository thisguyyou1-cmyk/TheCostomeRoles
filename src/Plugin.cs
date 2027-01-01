using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using MiraAPI;
using MiraAPI.PluginLoading;
using Reactor;
using Reactor.Networking;
using Reactor.Networking.Attributes;

namespace TheCustomRoles;

[BepInPlugin(Id, Name, Version)]
[BepInDependency(ReactorPlugin.Id)]
[BepInDependency(MiraApiPlugin.Id)]
[ReactorModFlags(ModFlags.RequireOnHost)]
public sealed class Plugin : BasePlugin, IMiraPlugin
{
    public const string Id = "the.custom.roles";
    public const string Name = "The Custom Roles";
    public const string Version = "1.7.15";

    public static Plugin Instance { get; private set; } = null!;
    public static ConfigEntry<bool> Enabled => ModSettings.Current.Enabled;
    public static ConfigEntry<bool> CustomButtons => ModSettings.Current.CustomButtons;

    public string OptionsTitleText => Name;
    public bool DisplayOnOptionsMenu => false;
    public bool ForceRegisterEvents => false;
    public ConfigFile GetConfigFile() => Config;

    private static Harmony? mod;
    private static bool active;
    private static readonly HashSet<Type> Always = new() { typeof(ModSwitchPatch), typeof(ModSwitchMenuPatch), typeof(CreateGamePatch), typeof(ButtonScalePatch) };

    public static bool IsActive => active;

    public override void Load()
    {
        Instance = this;
        Guard.Run("MiraBridge", MiraBridge.Install);
        RoleCatalog.Load(Config);
        Guard.Run("LinkOptions", () => ModSettings.Current.LinkOptions());
        LobbyBoard.Load(Config);
        BigLobbies.Load(Config);
        Platform.Check();

        Guard.Run("CustomColors", () => CustomColors.Load(Config));
        Guard.Run("CustomCosmetics", () => CustomCosmetics.Load(Config));

        var settings = new Harmony(Id + ".settings");
        foreach (var type in typeof(Plugin).Assembly.GetTypes())
        {
            if (!type.IsDefined(typeof(HarmonyPatch), false) || !IsAlwaysOn(type)) continue;
            try { settings.CreateClassProcessor(type).Patch(); }
            catch (Exception ex) { Log.LogError($"Could not apply {type.Name}: {ex}"); }
        }

        if (Enabled.Value) Enable();
        else Log.LogInfo($"{Name} {Version} is turned off. Turn it on in the Among Us settings.");
    }

    public static void Enable()
    {
        if (active) return;
        mod ??= new Harmony(Id);

        var failed = 0;
        foreach (var type in typeof(Plugin).Assembly.GetTypes())
        {
            if (!type.IsDefined(typeof(HarmonyPatch), false)) continue;
            if (IsAlwaysOn(type)) continue;
            try
            {
                mod.CreateClassProcessor(type).Patch();
            }
            catch (Exception ex)
            {
                failed++;
                Instance.Log.LogError($"Could not apply {type.Name}: {ex}");
            }
        }
        active = true;
        Guard.Run("BigLobbies", () =>
        {
            BigLobbies.ExtendTables();
            BigLobbies.AddRegions();
        });
        Guard.Run("LobbyResume", () =>
        {
            if (LobbyBehaviour.Instance == null || !Net.IsHost) return;
            VanillaRoles.LobbyId = AmongUsClient.Instance.GameId;
            VanillaRoles.Pending = true;
            LobbyMessages.At = UnityEngine.Time.time + 1f;
        });
        Instance.Log.LogInfo($"{Name} {Version} loaded with {failed} failed patches. Only the host needs this plugin.");
    }

    public static void Disable()
    {
        if (!active) return;
        Action[] cleanup =
        {
            () => { if (Practice.Local && LobbyBehaviour.Instance != null) Practice.RemoveAll(); },
            () => Modes.Restore(),
            Modes.CleanSavedOptions,
            LobbyBoard.Close,
            LobbyBoardMenu.Clear,
            Visuals.ClearBanner,
            AbilityButtons.Clear,
            StartButtons.Clear,
            RoleMenu.Clear,
            Game.Reset,
            RpcQueue.Clear,
            ChatQueue.Clear,
            EndQueue.Stop,
            RoleStart.Stop,
            () => { VanillaRoles.LobbyId = int.MinValue; VanillaRoles.Pending = true; },
            HomeScreenPatch.Remove,
        };
        foreach (var step in cleanup) Guard.Run("Disable", step);
        mod?.UnpatchSelf();
        active = false;
        Guard.Run("BigLobbiesOff", BigLobbies.Unload);
        Instance.Log.LogInfo($"{Name} turned off.");
    }

    private static bool IsAlwaysOn(Type type) => Always.Contains(type) || type.IsDefined(typeof(AlwaysOnAttribute), false);

    public static void Error(string where, Exception ex) => Instance.Log.LogError($"{where}: {ex}");
}

[AttributeUsage(AttributeTargets.Class)]
internal sealed class AlwaysOnAttribute : Attribute { }
