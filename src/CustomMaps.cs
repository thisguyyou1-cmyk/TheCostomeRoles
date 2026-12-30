using AmongUs.GameOptions;
using HarmonyLib;
using UnityEngine;

namespace TheCustomRoles;

internal enum MapEvent { None, Blackout, Lockdown, Warp, Rush, Static }

internal sealed class CustomMap
{
    public string Name = "";
    public string Description = "";
    public MapNames Base;
    public Color Tint = Color.white;
    public Color Sky = Color.black;
    public float Speed = 1f;
    public float CrewLight = 1f;
    public float ImpLight = 1.5f;
    public bool Vents = true;
    public bool Doors = true;
    public bool Sabotage = true;
    public bool Scatter;
    public MapEvent Event;
    public float Every = 45f;
}

internal static class CustomMaps
{
    public const int First = 4;

    public static readonly CustomMap[] All =
    {
        new()
        {
            Name = "Blackout Station", Base = MapNames.Skeld,
            Description = "A dark Skeld where the lights go out on their own.",
            Tint = new Color(0.55f, 0.6f, 0.9f), Sky = new Color(0.02f, 0.02f, 0.08f),
            CrewLight = 0.5f, ImpLight = 1.25f, Event = MapEvent.Blackout, Every = 50f,
        },
        new()
        {
            Name = "Lockdown HQ", Base = MapNames.MiraHQ,
            Description = "Mira HQ with no vents and a security lockdown that cuts the comms.",
            Tint = new Color(1f, 0.7f, 0.65f), Sky = new Color(0.15f, 0.02f, 0.02f),
            Speed = 1.25f, Vents = false, Event = MapEvent.Static, Every = 55f,
        },
        new()
        {
            Name = "Frozen Outpost", Base = MapNames.Polus,
            Description = "A slow, snowy Polus where everyone starts in a random spot.",
            Tint = new Color(0.7f, 0.88f, 1f), Sky = new Color(0.55f, 0.7f, 0.9f),
            Speed = 0.75f, CrewLight = 0.75f, Scatter = true,
        },
        new()
        {
            Name = "Mirror Ship", Base = MapNames.Dleks,
            Description = "The flipped Skeld, where doors slam shut at random.",
            Tint = new Color(0.85f, 0.7f, 1f), Sky = new Color(0.08f, 0.02f, 0.14f),
            Speed = 1.25f, Event = MapEvent.Lockdown, Every = 25f,
        },
        new()
        {
            Name = "Warp Airship", Base = MapNames.Airship,
            Description = "A fast Airship that sometimes warps everyone to a new spot.",
            Tint = new Color(1f, 0.9f, 0.65f), Sky = new Color(0.9f, 0.6f, 0.3f),
            Speed = 1.75f, CrewLight = 1.25f, Event = MapEvent.Warp, Every = 60f,
        },
        new()
        {
            Name = "Toxic Jungle", Base = MapNames.Fungle,
            Description = "A glowing Fungle with no sabotages and sudden speed rushes.",
            Tint = new Color(0.65f, 1f, 0.6f), Sky = new Color(0.05f, 0.15f, 0.05f),
            CrewLight = 0.75f, Sabotage = false, Doors = false, Event = MapEvent.Rush, Every = 40f,
        },
        new()
        {
            Name = "Phonk Arena", Base = MapNames.Skeld,
            Description = "A red-lit Skeld with fast movement, random spawns, and warps.",
            Tint = new Color(1f, 0.5f, 0.6f), Sky = new Color(0.2f, 0f, 0.08f),
            Speed = 1.5f, CrewLight = 1.25f, ImpLight = 1.75f, Scatter = true, Event = MapEvent.Warp, Every = 70f,
        },
    };

    public static int RandomChoice => First + All.Length;

    public static CustomMap? Current;
    public static bool Triggering;
    private static float nextEvent;
    private static float rushUntil;
    private static float baseSpeed = 1f;

    public static CustomMap? For(int choice) =>
        choice >= First && choice < First + All.Length ? All[choice - First] : null;

    public static CustomMap? Selected => For(RoleCatalog.Map.Int);

    public static bool VentsAllowed => Current is not { Vents: false };

    public static string Describe(int choice) => choice switch
    {
        0 => "The map picked in the lobby.",
        1 => "A random map each game.",
        2 => "A different map each game.",
        3 => "The hidden flipped version of The Skeld.",
        _ => For(choice)?.Description ?? "A random custom map each game.",
    };

    public static void Apply(NormalGameOptionsV12 options)
    {
        var map = Current;
        if (map == null) return;
        options.PlayerSpeedMod = map.Speed;
        options.CrewLightMod = map.CrewLight;
        options.ImpostorLightMod = map.ImpLight;
    }

    public static void Clear()
    {
        Current = null;
        Triggering = false;
        rushUntil = 0f;
    }

    public static void Begin()
    {
        var map = Current;
        if (map == null) return;
        nextEvent = Time.time + map.Every;
        rushUntil = 0f;
        if (RoleCatalog.ShowRoleInfo.On) return;
        Game.Later(2f, () =>
        {
            foreach (var player in Net.AlivePlayers()) Game.NotifySelf(player, $"{map.Name}\n{Game.Wrap(map.Description, 40)}", 8f);
        });
    }

    public static void AfterMeeting()
    {
        if (Current == null) return;
        nextEvent = Time.time + Current.Every;
        if (rushUntil > 0f)
        {
            rushUntil = 0f;
            SetSpeed(baseSpeed);
        }
    }

    public static void Tick()
    {
        var map = Current;
        var ship = ShipStatus.Instance;
        if (map == null || ship == null || map.Event == MapEvent.None) return;
        if (!Modes.IsClassic && map.Event is MapEvent.Blackout or MapEvent.Static) return;
        var now = Time.time;

        if (rushUntil > 0f && now >= rushUntil)
        {
            rushUntil = 0f;
            SetSpeed(baseSpeed);
        }
        if (now < nextEvent) return;
        nextEvent = now + map.Every;
        Guard.Run("MapEvent", () => Run(map, ship));
    }

    private static void Run(CustomMap map, ShipStatus ship)
    {
        var host = PlayerControl.LocalPlayer;
        if (host == null) return;
        switch (map.Event)
        {
            case MapEvent.Blackout:
                if (!ship.Systems.ContainsKey(SystemTypes.Electrical)) return;
                var lights = ship.Systems[SystemTypes.Electrical].TryCast<SwitchSystem>();
                if (lights == null || lights.IsActive) return;
                Trigger(ship, SystemTypes.Electrical, host, 0x80 | 0x0B);
                Announce("The lights went out!");
                break;
            case MapEvent.Static:
                if (!ship.Systems.ContainsKey(SystemTypes.Comms)) return;
                var system = ship.Systems[SystemTypes.Comms];
                var comms = system.TryCast<HudOverrideSystemType>();
                var hq = system.TryCast<HqHudSystemType>();
                if ((comms == null && hq == null) || (comms != null && comms.IsActive) || (hq != null && hq.IsActive)) return;
                Trigger(ship, SystemTypes.Comms, host, 128);
                Announce("Lockdown! Comms are down!");
                break;
            case MapEvent.Lockdown:
                if (ship.AllDoors == null || ship.AllDoors.Length == 0 || !ship.Systems.ContainsKey(SystemTypes.Doors)) return;
                var rooms = ship.AllDoors.Where(d => d != null).Select(d => d.Room).Distinct().ToList();
                if (rooms.Count == 0) return;
                Triggering = true;
                try { ship.CloseDoorsOfType(rooms[UnityEngine.Random.Range(0, rooms.Count)]); }
                finally { Triggering = false; }
                break;
            case MapEvent.Warp:
                Warp(ship);
                Announce("Warp!");
                break;
            case MapEvent.Rush:
                var options = GameOptionsManager.Instance != null ? GameOptionsManager.Instance.currentNormalGameOptions : null;
                if (options == null || rushUntil > 0f) return;
                baseSpeed = options.PlayerSpeedMod;
                SetSpeed(Mathf.Min(3f, baseSpeed + 1f));
                rushUntil = Time.time + 10f;
                Announce("Speed rush!");
                break;
        }
    }

    private static void Trigger(ShipStatus ship, SystemTypes type, PlayerControl host, byte amount)
    {
        Triggering = true;
        try { ship.UpdateSystem(type, host, amount); }
        finally { Triggering = false; }
    }

    public static void Warp(ShipStatus ship)
    {
        if (ship.AllVents == null || ship.AllVents.Length == 0) return;
        var spots = ship.AllVents.Where(v => v != null).Select(v => (Vector2)v.transform.position).OrderBy(_ => UnityEngine.Random.value).ToList();
        if (spots.Count == 0) return;
        var i = 0;
        foreach (var player in Net.AlivePlayers())
        {
            if (player.inVent || player.onLadder || player.inMovingPlat || player.walkingToVent || player.NetTransform == null) continue;
            if (player.MyPhysics != null && player.MyPhysics.DoingCustomAnimation) continue;
            player.NetTransform.RpcSnapTo(spots[i++ % spots.Count]);
        }
    }

    private static void SetSpeed(float speed)
    {
        var options = GameOptionsManager.Instance != null ? GameOptionsManager.Instance.currentNormalGameOptions : null;
        if (options == null || GameManager.Instance == null || GameManager.Instance.LogicOptions == null) return;
        options.PlayerSpeedMod = speed;
        GameManager.Instance.LogicOptions.SyncOptions();
    }

    private static void Announce(string text)
    {
        foreach (var player in Net.AlivePlayers()) Game.NotifySelf(player, text, 3f);
    }

    public static void Theme(ShipStatus ship)
    {
        var map = Current;
        if (map == null || ship == null) return;
        ship.CameraColor = map.Sky;
        if (Camera.main != null) Camera.main.backgroundColor = map.Sky;
        var renderers = ship.GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers == null) return;
        foreach (var renderer in renderers)
        {
            if (renderer == null) continue;
            try
            {
                if (renderer.GetComponentInParent<Vent>() != null || renderer.GetComponentInParent<Console>() != null) continue;
                var c = renderer.color;
                renderer.color = new Color(c.r * map.Tint.r, c.g * map.Tint.g, c.b * map.Tint.b, c.a);
            }
            catch (Exception ex) { Plugin.Error("MapTint", ex); }
        }
    }
}

[HarmonyPatch(typeof(ShipStatus), nameof(ShipStatus.Start))]
internal static class CustomMapThemePatch
{
    public static void Postfix(ShipStatus __instance) => Guard.Run("MapTheme", () =>
    {
        if (Net.IsHost) CustomMaps.Theme(__instance);
    });
}
