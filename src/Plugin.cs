using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace TheCustomRoles;

[BepInPlugin(Id, Name, Version)]
public sealed class Plugin : BasePlugin
{
    public const string Id = "the.custom.roles";
    public const string Name = "The Custom Roles";
    public const string Version = "1.6.2";

    public static Plugin Instance { get; private set; } = null!;

    public override void Load()
    {
        Instance = this;
        RoleCatalog.Load(Config);
        try { CustomColors.Load(Config); }
        catch (Exception ex) { Log.LogError($"Could not add custom colors: {ex}"); }

        var harmony = new Harmony(Id);
        var failed = 0;
        foreach (var type in typeof(Plugin).Assembly.GetTypes())
        {
            if (!type.IsDefined(typeof(HarmonyPatch), false)) continue;
            try
            {
                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception ex)
            {
                failed++;
                Log.LogError($"Could not apply {type.Name}: {ex}");
            }
        }

        Log.LogInfo($"{Name} {Version} loaded with {failed} failed patches. Only the host needs this plugin.");
    }

    public static void Error(string where, Exception ex) => Instance.Log.LogError($"{where}: {ex}");
}
