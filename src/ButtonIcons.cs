using UnityEngine;

namespace TheCustomRoles;

internal static class ButtonIcons
{
    private static readonly Dictionary<string, Sprite> Cache = new();

    public static Sprite? Kill(CustomRole role, bool classic)
    {
        if (!classic)
            return Load(Modes.Current == Mode.Infection ? "kill_infect" : "kill_default");
        return role switch
        {
            CustomRole.Sheriff => Load("kill_sheriff"),
            CustomRole.Vigilante => Load("kill_vigilante"),
            CustomRole.Sprinter => Load("kill_sprinter"),
            CustomRole.Bounty => Load("kill_bounty"),
            CustomRole.SerialKiller => Load("kill_serial"),
            CustomRole.Vampire => Load("kill_vampire"),
            CustomRole.Bomber => Load("kill_bomber"),
            CustomRole.Cleaner => Load("kill_cleaner"),
            CustomRole.Janitor => Load("kill_janitor"),
            CustomRole.Warper => Load("kill_warper"),
            CustomRole.Miner => Load("kill_miner"),
            _ => Load("kill_default"),
        };
    }

    public static Sprite? Ability(CustomRole role, bool ignite) => role switch
    {
        CustomRole.Medic => Load("ability_medic"),
        CustomRole.Bodyguard => Load("ability_bodyguard"),
        CustomRole.Oracle => Load("ability_oracle"),
        CustomRole.Inspector => Load("ability_inspector"),
        CustomRole.Consigliere => Load("ability_consigliere"),
        CustomRole.Bloodhound => Load("ability_bloodhound"),
        CustomRole.Lookout => Load("ability_lookout"),
        CustomRole.Arsonist => Load(ignite ? "ability_ignite" : "ability_arsonist"),
        CustomRole.Analyst => Load("ability_analyst"),
        _ => null,
    };

    private static Sprite? Load(string name)
    {
        if (Cache.TryGetValue(name, out var cached) && cached != null) return cached;
        try
        {
            using var stream = typeof(ButtonIcons).Assembly.GetManifestResourceStream("TheCustomRoles.buttons." + name + ".png");
            if (stream == null) return null;
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            var texture = new Texture2D(2, 2, TextureFormat.ARGB32, false);
            if (!texture.LoadImage(memory.ToArray(), false))
            {
                UnityEngine.Object.Destroy(texture);
                return null;
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width / 1.15f);
            sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            Cache[name] = sprite;
            return sprite;
        }
        catch (Exception ex)
        {
            Plugin.Error("ButtonIcon " + name, ex);
            return null;
        }
    }
}
