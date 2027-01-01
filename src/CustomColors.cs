using AmongUs.Data;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace TheCustomRoles;

internal static class CustomColors
{
    private static readonly (string Name, int Main, int Shadow)[] Colors =
    {
        ("Aqua", 0x00E5FF, 0x0097A7),
        ("Navy", 0x1F2F7A, 0x0F1740),
        ("Wine", 0x722F37, 0x3E171C),
        ("Olive", 0x808000, 0x4D4D00),
        ("Hot Pink", 0xFF1493, 0xA80C60),
        ("Mango", 0xFFB000, 0xB36B00),
        ("Periwinkle", 0x8C9EFF, 0x5563C1),
        ("Highlighter", 0xE6FF00, 0xA3B800),
        ("Peach", 0xFFCBA4, 0xD18F66),
        ("Indigo", 0x4B0082, 0x2A004A),
        ("Mint", 0x98FFC8, 0x4FBF8A),
        ("Gold", 0xD4AF37, 0x8F7118),
        ("Lavender", 0xC8A2E8, 0x8A64B0),
    };

    public static int VanillaCount = 18;
    private static ConfigEntry<int>? saved;
    private static ConfigEntry<string>? hex;
    public static int HexValue = 0xFF4FA3;
    public static bool Bypass;

    public static int Chosen
    {
        get => saved == null ? -1 : saved.Value;
        set { if (saved != null) saved.Value = value; }
    }

    private static int Count => Colors.Length + 1;
    public static int HexId => VanillaCount + Colors.Length;

    public static bool IsCustom(int id) => id >= VanillaCount && id < VanillaCount + Count;

    private static Color32 C(int rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    public static void Load(ConfigFile config)
    {
        saved = config.Bind("Internal", "CustomColor", -1, "Selected custom crewmate color.");
        hex = config.Bind("Internal", "HexColor", "FF4FA3", "Color picked with the hex color picker.");
        if (TryParseHex(hex.Value, out var parsed)) HexValue = parsed;
        VanillaCount = Palette.PlayerColors.Length;
        if (VanillaCount != 18) return;

        var main = Colors.Select(c => C(c.Main)).Append(C(HexValue)).ToArray();
        var shadow = Colors.Select(c => C(c.Shadow)).Append(Shade(HexValue)).ToArray();
        Palette.PlayerColors = Palette.PlayerColors.Concat(main).ToArray();
        Palette.ShadowColors = Palette.ShadowColors.Concat(shadow).ToArray();
        Palette.TextColors = Palette.TextColors.Concat(main).ToArray();
        Palette.TextOutlineColors = Palette.TextOutlineColors.Concat(shadow).ToArray();
        Palette.ColorNames = Palette.ColorNames.Concat(main.Select(_ => Palette.ColorNames[0])).ToArray();
        Paint(HexValue);
    }

    private static Color32 Shade(int rgb)
    {
        var c = C(rgb);
        return new Color32((byte)(c.r * 0.62f), (byte)(c.g * 0.62f), (byte)(c.b * 0.62f), 255);
    }

    public static bool TryParseHex(string? text, out int rgb)
    {
        rgb = 0;
        var value = (text ?? "").Trim().TrimStart('#');
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) value = value[2..];
        if (value.Length == 3) value = string.Concat(value.Select(ch => new string(ch, 2)));
        if (value.Length != 6 || !value.All(Uri.IsHexDigit)) return false;
        rgb = Convert.ToInt32(value, 16);
        return true;
    }

    public static string HexText(int rgb) => "#" + rgb.ToString("X6");

    public static void Paint(int rgb)
    {
        if (Palette.PlayerColors.Length <= HexId) return;
        var main = C(rgb);
        // Detective notes key their materials by color, so the hex slot must stay unique.
        for (var tries = 0; tries < 64 && Taken(main); tries++) main = new Color32(main.r, main.g, (byte)(main.b ^ (tries + 1)), 255);
        var shadow = Shade(rgb);
        Palette.PlayerColors[HexId] = main;
        Palette.TextColors[HexId] = main;
        Palette.ShadowColors[HexId] = shadow;
        Palette.TextOutlineColors[HexId] = shadow;
    }

    private static bool Taken(Color32 color)
    {
        for (var i = 0; i < HexId; i++)
        {
            var other = Palette.PlayerColors[i];
            if (other.r == color.r && other.g == color.g && other.b == color.b) return true;
        }
        return false;
    }

    public static void SaveHex(int rgb)
    {
        HexValue = rgb;
        if (hex != null) hex.Value = rgb.ToString("X6");
        Paint(rgb);
    }

    public static void Equip(int id)
    {
        var fallback = Fallback(id);
        Chosen = id - VanillaCount;
        DataManager.Player.Customization.Color = fallback;
        DataManager.Player.Save();
        var local = PlayerControl.LocalPlayer;
        if (local != null && local.Data != null)
        {
            if (local.Data.DefaultOutfit.ColorId == fallback) RefreshLocal();
            else local.CmdCheckColor(fallback);
        }
    }

    public static string Name(int id) => id == HexId ? HexText(HexValue) : Colors[id - VanillaCount].Name;

    public static int ChosenId => Chosen >= 0 && Chosen < Count && Palette.PlayerColors.Length > VanillaCount ? VanillaCount + Chosen : -1;

    public static int LocalSlot()
    {
        var local = PlayerControl.LocalPlayer;
        if (local != null && local.Data != null) return local.Data.DefaultOutfit.ColorId;
        return DataManager.IsPlayerLoaded ? DataManager.Player.Customization.Color : -1;
    }

    public static int Remap(int id)
    {
        if (Bypass || id < 0 || id >= VanillaCount) return id;
        var custom = ChosenId;
        if (custom < 0 || id != LocalSlot() || SharedFallback(id)) return id;
        return custom;
    }

    private static bool SharedFallback(int id)
    {
        var local = PlayerControl.LocalPlayer;
        if (GameData.Instance == null) return false;
        foreach (var info in GameData.Instance.AllPlayers)
            if (info != null && !info.Disconnected && (local == null || info.PlayerId != local.PlayerId) && info.DefaultOutfit.ColorId == id)
                return true;
        return false;
    }

    public static byte Fallback(int id)
    {
        var target = (Color)Palette.PlayerColors[id];
        var taken = new HashSet<int>();
        var local = PlayerControl.LocalPlayer;
        if (GameData.Instance != null)
            foreach (var info in GameData.Instance.AllPlayers)
                if (info != null && !info.Disconnected && (local == null || info.PlayerId != local.PlayerId))
                    taken.Add(info.DefaultOutfit.ColorId);

        var best = 0;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < VanillaCount; i++)
        {
            if (taken.Contains(i)) continue;
            var c = (Color)Palette.PlayerColors[i];
            var d = (c.r - target.r) * (c.r - target.r) + (c.g - target.g) * (c.g - target.g) + (c.b - target.b) * (c.b - target.b);
            if (d < bestDistance) { bestDistance = d; best = i; }
        }
        return (byte)best;
    }

    public static void RefreshLocal()
    {
        var local = PlayerControl.LocalPlayer;
        if (local != null && local.Data != null) local.SetColor(local.Data.DefaultOutfit.ColorId);
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerMaterial), nameof(PlayerMaterial.SetColors), typeof(int), typeof(Material))]
internal static class ColorMaterialPatch
{
    public static void Prefix([HarmonyArgument(0)] ref int colorId) => colorId = CustomColors.Remap(colorId);
}

[AlwaysOn]
[HarmonyPatch(typeof(Palette), nameof(Palette.GetColorName))]
internal static class ColorNamePatch
{
    public static bool Prefix([HarmonyArgument(0)] int colorId, ref string __result)
    {
        var id = CustomColors.Remap(colorId);
        if (!CustomColors.IsCustom(id)) return true;
        __result = CustomColors.Name(id);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckColor))]
internal static class CheckColorPatch
{
    public static bool Prefix(PlayerControl __instance, [HarmonyArgument(0)] byte bodyColor)
    {
        if (Palette.PlayerColors.Length <= CustomColors.VanillaCount) return true;
        var count = CustomColors.VanillaCount;
        var taken = new HashSet<int>();
        foreach (var info in GameData.Instance.AllPlayers)
            if (info != null && !info.Disconnected && info.PlayerId != __instance.PlayerId) taken.Add(info.DefaultOutfit.ColorId);
        var color = bodyColor % count;
        if (Plugin.IsActive && BigLobbies.Crowded)
        {
            __instance.RpcSetColor((byte)color);
            return false;
        }
        for (var i = 0; i < count && taken.Contains(color); i++) color = (color + 1) % count;
        __instance.RpcSetColor((byte)color);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.OnEnable))]
internal static class ColorTabLayoutPatch
{
    public static void Postfix(PlayerTab __instance) => Guard.Run("ColorTab", () =>
    {
        var chips = __instance.ColorChips;
        if (chips == null || chips.Count <= CustomColors.VanillaCount) return;
        const int columns = 6;
        var rows = Mathf.CeilToInt(chips.Count / (float)columns);
        var height = __instance.YOffset * 3.6f;
        var step = height / Math.Max(1, rows - 1);
        var scale = Mathf.Min(1f, step / __instance.YOffset);
        for (var i = 0; i < chips.Count; i++)
        {
            var chip = chips[i];
            var x = __instance.XRange.Lerp((i % columns) / (float)(columns - 1));
            var y = __instance.YStart - (i / columns) * step;
            chip.transform.localPosition = new Vector3(x, y, -1f);
            chip.transform.localScale = __instance.ColorTabPrefab.transform.localScale * scale;
        }
        var custom = CustomColors.ChosenId;
        if (custom >= 0) __instance.currentColor = custom;
        HexPicker.Attach(__instance, __instance.YStart - height - step * 0.95f);
        if (ActiveInputManager.currentControlType != ActiveInputManager.InputType.Keyboard) return;
        foreach (var chip in chips)
        {
            chip.Button.OnMouseOut.RemoveAllListeners();
            chip.Button.OnMouseOut.AddListener((Action)(() =>
            {
                var chosen = CustomColors.ChosenId;
                __instance.SelectColor(chosen >= 0 ? chosen : __instance.GetDisplayColor());
            }));
        }
    });
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.SelectColor))]
internal static class ColorSelectPatch
{
    public static void Prefix() => CustomColors.Bypass = true;
    public static void Finalizer() => CustomColors.Bypass = false;
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.Update))]
internal static class ColorTabUpdatePatch
{
    public static void Postfix(PlayerTab __instance)
    {
        var custom = CustomColors.ChosenId;
        if (custom < 0 || __instance.ColorChips == null || custom >= __instance.ColorChips.Count) return;
        var slot = CustomColors.LocalSlot();
        if (slot >= 0 && slot < __instance.ColorChips.Count)
        {
            var chip = __instance.ColorChips[slot];
            chip.PlayerEquippedForeground.SetActive(false);
            chip.InUseForeground.SetActive(false);
            __instance.AvailableColors.Add(slot);
        }
        __instance.ColorChips[custom].PlayerEquippedForeground.SetActive(true);
        __instance.ColorChips[custom].InUseForeground.SetActive(false);
        __instance.AvailableColors.Remove(custom);
        __instance.currentColorIsEquipped = __instance.currentColor == custom;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.ClickEquip))]
internal static class ColorEquipPatch
{
    public static bool Prefix(PlayerTab __instance)
    {
        var id = __instance.currentColor;
        if (CustomColors.IsCustom(id))
        {
            if (CustomColors.ChosenId != id) CustomColors.Equip(id);
            return false;
        }

        if (CustomColors.ChosenId >= 0 && id >= 0 && id < CustomColors.VanillaCount)
        {
            var slot = CustomColors.LocalSlot();
            if (id == slot)
            {
                CustomColors.Chosen = -1;
                CustomColors.RefreshLocal();
                return false;
            }
            if (__instance.AvailableColors.Contains(id)) CustomColors.Chosen = -1;
        }
        return true;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.GetDefaultSelectable))]
internal static class ColorDefaultPatch
{
    public static void Postfix(PlayerTab __instance, ref ColorChip __result)
    {
        var custom = CustomColors.ChosenId;
        if (custom >= 0 && __instance.ColorChips != null && custom < __instance.ColorChips.Count)
            __result = __instance.ColorChips[custom];
    }
}
