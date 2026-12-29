using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace TheCustomRoles;

[BepInPlugin(Id, Name, Version)]
public sealed class Plugin : BasePlugin
{
    public const string Id = "the.custom.roles";
    public const string Name = "The Custom Roles";
    public const string Version = "1.6.8";

    public static Plugin Instance { get; private set; } = null!;
    public static ConfigEntry<bool> Enabled { get; private set; } = null!;
    public static ConfigEntry<bool> CustomButtons { get; private set; } = null!;

    private static Harmony? mod;
    private static bool active;
    private static readonly HashSet<Type> Always = new() { typeof(ModSettingsPatch), typeof(ModSettingsClosePatch), typeof(ModToggleTextPatch), typeof(ModSwitchPatch), typeof(ModSwitchMenuPatch), typeof(CreateGamePatch) };

    public static bool IsActive => active;

    public override void Load()
    {
        Instance = this;
        Enabled = Config.Bind("Client", "ModEnabled", true, "Turns The Custom Roles on or off.");
        CustomButtons = Config.Bind("Client", "CustomButtons", true, "Shows custom ability buttons.");
        RoleCatalog.Load(Config);
        LobbyBoard.Load(Config);
        BigLobbies.Load(Config);
        Platform.Check();

        var settings = new Harmony(Id + ".settings");
        foreach (var type in Always)
        {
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
        try { CustomColors.Load(Instance.Config); }
        catch (Exception ex) { Instance.Log.LogError($"Could not add custom colors: {ex}"); }

        var failed = 0;
        foreach (var type in typeof(Plugin).Assembly.GetTypes())
        {
            if (!type.IsDefined(typeof(HarmonyPatch), false)) continue;
            if (Always.Contains(type)) continue;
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
        Instance.Log.LogInfo($"{Name} {Version} loaded with {failed} failed patches. Only the host needs this plugin.");
    }

    public static void Disable()
    {
        if (!active) return;
        Guard.Run("Disable", () =>
        {
            if (Practice.Local && LobbyBehaviour.Instance != null) Practice.RemoveAll();
            Modes.Restore();
            Modes.CleanSavedOptions();
            LobbyBoard.Close();
            LobbyBoardMenu.Clear();
            Visuals.ClearBanner();
            AbilityButtons.Clear();
            StartButtons.Clear();
            Game.Reset();
            RpcQueue.Clear();
            ChatQueue.Clear();
            EndQueue.Stop();
            CustomColors.Unload();
            CustomColors.RefreshLocal();
            HomeScreenPatch.Remove();
        });
        mod?.UnpatchSelf();
        active = false;
        Guard.Run("BigLobbiesOff", BigLobbies.Unload);
        Instance.Log.LogInfo($"{Name} turned off.");
    }

    public static void Error(string where, Exception ex) => Instance.Log.LogError($"{where}: {ex}");
}
