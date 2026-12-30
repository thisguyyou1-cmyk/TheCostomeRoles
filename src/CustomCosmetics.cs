using System.Collections;
using AmongUs.Data;
using AmongUs.Data.Player;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using HarmonyLib;
using Il2CppInterop.Runtime.Attributes;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Innersloth.Assets;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Il2CppAction = Il2CppSystem.Action;
using Il2CppEnumerator = Il2CppSystem.Collections.IEnumerator;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal enum CosmeticSlot { Hat, Visor, Plate }

internal sealed class CustomCosmetic
{
    public string Id = "";
    public string Name = "";
    public CosmeticSlot Slot;
    public CosmeticData Data = null!;
    public ScriptableObject View = null!;
    public Sprite Sprite = null!;
}

internal static class CustomCosmetics
{
    private const string Prefix = "tcr_";
    private static readonly Dictionary<string, CustomCosmetic> Items = new();
    private static readonly List<CustomCosmetic> Order = new();
    private static readonly ConfigEntry<string>?[] Saved = new ConfigEntry<string>?[3];
    private static bool registered;
    private static bool built;

    public static bool Ready => built && Items.Count > 0;
    private static IntPtr installedOn;
    private static IntPtr cachedLocal;

    public static string Empty(CosmeticSlot slot) => slot switch
    {
        CosmeticSlot.Hat => HatData.EmptyId,
        CosmeticSlot.Visor => VisorData.EmptyId,
        _ => NamePlateData.EmptyId,
    };

    public static bool IsEmpty(CosmeticSlot slot, string? id) =>
        string.IsNullOrEmpty(id) || id == Empty(slot);

    public static CustomCosmetic? Find(string? id) =>
        id != null && id.StartsWith(Prefix, StringComparison.Ordinal) && Items.TryGetValue(id, out var item) ? item : null;

    public static CustomCosmetic? Find(CosmeticData? data) => data == null ? null : Find(data.ProductId);

    public static void Load(ConfigFile config)
    {
        Saved[0] = config.Bind("Internal", "CustomHat", "", "Selected custom hat.");
        Saved[1] = config.Bind("Internal", "CustomVisor", "", "Selected custom visor.");
        Saved[2] = config.Bind("Internal", "CustomNamePlate", "", "Selected custom nameplate.");
        if (!registered)
        {
            ClassInjector.RegisterTypeInIl2Cpp<CustomHatAsset>();
            ClassInjector.RegisterTypeInIl2Cpp<CustomVisorAsset>();
            ClassInjector.RegisterTypeInIl2Cpp<CustomPlateAsset>();
            ClassInjector.RegisterTypeInIl2Cpp<CustomPreviewAsset>();
            registered = true;
        }
        if (HatManager.InstanceExists) Install(HatManager.Instance);
    }

    /// <summary>Adds the custom cosmetics to the game's own cosmetic lists.</summary>
    public static void Install(HatManager manager)
    {
        if (manager == null || manager.allHats == null || manager.allVisors == null || manager.allNamePlates == null) return;
        if (installedOn == manager.Pointer && manager.allHats.Length > 0 && HasCustom(manager)) return;
        Build();
        if (!Ready) return;
        installedOn = manager.Pointer;
        manager.allHats = WithCustom(manager.allHats, CosmeticSlot.Hat);
        manager.allVisors = WithCustom(manager.allVisors, CosmeticSlot.Visor);
        manager.allNamePlates = WithCustom(manager.allNamePlates, CosmeticSlot.Plate);
        Restore();
    }

    private static bool HasCustom(HatManager manager)
    {
        var hats = manager.allHats;
        for (var i = 0; i < Math.Min(hats.Length, 3); i++)
            if (Find(hats[i]) != null) return true;
        return false;
    }

    public static void Ensure()
    {
        if (registered && HatManager.InstanceExists) Install(HatManager.Instance);
    }

    private static void Build()
    {
        if (built) return;
        built = true;
        using var index = Resource("index.txt");
        if (index == null) return;
        using var reader = new StreamReader(index);
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('|');
            if (parts.Length < 4) continue;
            try { Add(parts[0], parts[1], parts[2], parts[3]); }
            catch (Exception ex) { Plugin.Error("Cosmetic " + parts[1], ex); }
        }
        Plugin.Instance.Log.LogInfo($"Loaded {Items.Count} custom cosmetics.");
    }

    private static Stream? Resource(string name) =>
        typeof(CustomCosmetics).Assembly.GetManifestResourceStream("TheCustomRoles.cosmetics." + name);

    private static Sprite? LoadSprite(string name, bool plate)
    {
        using var stream = Resource(name + ".png");
        if (stream == null) return null;
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var texture = new Texture2D(2, 2, TextureFormat.ARGB32, false);
        if (!texture.LoadImage(memory.ToArray(), false)) return null;
        texture.wrapMode = TextureWrapMode.Clamp;
        Keep(texture);
        var rect = new Rect(0, 0, texture.width, texture.height);
        var sprite = plate
            ? Sprite.Create(texture, rect, new Vector2(0.5f, 0.5f), 100f)
            : Sprite.Create(texture, rect, new Vector2(0.53f, 0.575f), texture.width * 0.375f);
        Keep(sprite);
        return sprite;
    }

    private static T Keep<T>(T obj) where T : Object
    {
        obj.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        return obj;
    }

    private static T Create<T>() where T : ScriptableObject => Keep(ScriptableObject.CreateInstance<T>());

    private static void Setup(CosmeticData data, CustomCosmetic item)
    {
        data.name = item.Name;
        data.ProductId = item.Id;
        data.BundleId = "";
        data.epicId = "";
        data.displayOrder = 99;
        data.ChipOffset = new Vector2(0f, 0.2f);
        data.Free = true;
        data.NotInStore = true;
        data.PreviewCrewmateColor = false;
        data.PreviewData = new AssetReference(item.View.Pointer);
        item.Data = data;
    }

    private static void Add(string kind, string key, string name, string flags)
    {
        var slot = kind switch { "hat" => CosmeticSlot.Hat, "visor" => CosmeticSlot.Visor, _ => CosmeticSlot.Plate };
        var file = kind + "_" + key;
        var sprite = LoadSprite(file, slot == CosmeticSlot.Plate);
        if (sprite == null) return;
        var item = new CustomCosmetic { Id = $"{Prefix}{kind}_{key}", Name = name, Slot = slot, Sprite = sprite };

        switch (slot)
        {
            case CosmeticSlot.Hat:
            {
                var view = Create<HatViewData>();
                view.MainImage = sprite;
                view.FloorImage = sprite;
                var climb = LoadSprite(file + "_climb", false);
                if (climb != null)
                {
                    view.ClimbImage = climb;
                    view.LeftClimbImage = climb;
                }
                item.View = view;
                var data = Create<HatData>();
                Setup(data, item);
                data.InFront = flags != "back";
                data.NoBounce = flags == "back";
                data.StoreName = name;
                data.ViewDataRef = new AssetReference(view.Pointer);
                break;
            }
            case CosmeticSlot.Visor:
            {
                var view = Create<VisorViewData>();
                view.IdleFrame = sprite;
                view.FloorFrame = sprite;
                item.View = view;
                var data = Create<VisorData>();
                Setup(data, item);
                data.ViewDataRef = new AssetReference(view.Pointer);
                break;
            }
            default:
            {
                var view = Create<NamePlateViewData>();
                view.Image = sprite;
                item.View = view;
                var data = Create<NamePlateData>();
                Setup(data, item);
                data.ViewDataRef = new AssetReference(view.Pointer);
                break;
            }
        }

        Items[item.Id] = item;
        Order.Add(item);
    }

    private static Il2CppReferenceArray<T> WithCustom<T>(Il2CppReferenceArray<T> vanilla, CosmeticSlot slot) where T : CosmeticData
    {
        var list = vanilla.Where(item => item != null && Find(item) == null).ToList();
        var custom = Order.Where(item => item.Slot == slot).Select(item => item.Data.Cast<T>()).ToList();
        var at = list.Count > 0 && IsEmpty(slot, list[0].ProductId) ? 1 : 0;
        list.InsertRange(at, custom);
        return new Il2CppReferenceArray<T>(list.ToArray());
    }

    public static string Chosen(CosmeticSlot slot)
    {
        var id = Saved[(int)slot]?.Value ?? "";
        return Find(id) != null ? id : "";
    }

    public static void Choose(CosmeticSlot slot, string id)
    {
        var entry = Saved[(int)slot];
        if (entry != null && entry.Value != id) entry.Value = id;
    }

    private static PlayerCustomizationData? Customization =>
        DataManager.IsPlayerLoaded && DataManager.Player != null ? DataManager.Player.Customization : null;

    private static string Read(PlayerCustomizationData c, CosmeticSlot slot) => slot switch
    {
        CosmeticSlot.Hat => c.hat,
        CosmeticSlot.Visor => c.visor,
        _ => c.namePlate,
    };

    private static void Write(PlayerCustomizationData c, CosmeticSlot slot, string id)
    {
        switch (slot)
        {
            case CosmeticSlot.Hat: c.hat = id; break;
            case CosmeticSlot.Visor: c.visor = id; break;
            default: c.namePlate = id; break;
        }
    }

    private static readonly CosmeticSlot[] Slots = { CosmeticSlot.Hat, CosmeticSlot.Visor, CosmeticSlot.Plate };

    /// <summary>Shows the saved custom cosmetics in the game's in-memory outfit.</summary>
    public static void Restore()
    {
        var c = Customization;
        if (c == null || !Ready) return;
        foreach (var slot in Slots)
        {
            var chosen = Chosen(slot);
            if (chosen.Length > 0 && IsEmpty(slot, Read(c, slot))) Write(c, slot, chosen);
        }
    }

    /// <summary>Puts plain Among Us values back into the in-memory outfit.</summary>
    public static void Hide()
    {
        var c = Customization;
        if (c == null) return;
        foreach (var slot in Slots)
            if (Find(Read(c, slot)) != null) Write(c, slot, Empty(slot));
    }

    public static void Equipped(CosmeticSlot slot, string? id)
    {
        var c = Customization;
        if (c == null || id == null) return;
        var stored = Read(c, slot);
        if (Find(id) != null)
        {
            if (stored != id && !IsEmpty(slot, stored)) return;
            Choose(slot, id);
            Write(c, slot, id);
        }
        else if (stored == id) Choose(slot, "");
        ApplyTo(PlayerControl.LocalPlayer);
    }

    public static void ApplyTo(PlayerControl? player)
    {
        if (!Ready || player == null || player.Data == null || player.cosmetics == null) return;
        var local = PlayerControl.LocalPlayer;
        if (local == null || local.Pointer != player.Pointer) return;
        var outfit = player.CurrentOutfit;
        if (outfit == null) return;
        var layer = player.cosmetics;

        var hat = Find(Shown(CosmeticSlot.Hat, outfit.HatId));
        if (hat != null && layer.hat != null && (layer.hat.Hat == null || layer.hat.Hat.Pointer != hat.Data.Pointer))
            layer.hat.SetHat(hat.Data.Cast<HatData>(), outfit.ColorId);

        var visor = Find(Shown(CosmeticSlot.Visor, outfit.VisorId));
        if (visor != null && layer.visor != null && (layer.visor.visorData == null || layer.visor.visorData.Pointer != visor.Data.Pointer))
            layer.visor.SetVisor(visor.Data.Cast<VisorData>(), outfit.ColorId);
    }

    public static string Network(CosmeticSlot slot, string id) => Find(id) != null ? Empty(slot) : id;

    public static string Shown(CosmeticSlot slot, string id)
    {
        if (!IsEmpty(slot, id)) return id;
        var chosen = Chosen(slot);
        return chosen.Length > 0 ? chosen : id;
    }

    public static bool IsLocal(HatParent parent)
    {
        var local = PlayerControl.LocalPlayer;
        return local != null && local.cosmetics != null && local.cosmetics.hat != null && local.cosmetics.hat.Pointer == parent.Pointer;
    }

    public static bool IsLocal(VisorLayer layer)
    {
        var local = PlayerControl.LocalPlayer;
        return local != null && local.cosmetics != null && local.cosmetics.visor != null && local.cosmetics.visor.Pointer == layer.Pointer;
    }

    public static bool IsLocal(NetworkedPlayerInfo.PlayerOutfit? outfit)
    {
        if (outfit == null) return false;
        var local = PlayerControl.LocalPlayer;
        if (local != null && local.Data != null && local.Data.DefaultOutfit != null)
            return local.Data.DefaultOutfit.Pointer == outfit.Pointer;
        return cachedLocal != IntPtr.Zero && cachedLocal == outfit.Pointer;
    }

    public static void Remember(NetworkedPlayerInfo.PlayerOutfit? outfit) => cachedLocal = outfit?.Pointer ?? IntPtr.Zero;

    public static void ShowPlate(NetworkedPlayerInfo? info, SpriteRenderer? background)
    {
        if (info == null || background == null || !IsLocal(info.DefaultOutfit)) return;
        var item = Find(Shown(CosmeticSlot.Plate, info.DefaultOutfit.NamePlateId));
        if (item != null) background.sprite = item.Sprite;
    }

    public static AddressableAsset<HatViewData> HatAsset(CustomCosmetic item) => CustomHatAsset.For(item);
    public static AddressableAsset<VisorViewData> VisorAsset(CustomCosmetic item) => CustomVisorAsset.For(item);
    public static AddressableAsset<NamePlateViewData> PlateAsset(CustomCosmetic item) => CustomPlateAsset.For(item);

    public static Il2CppEnumerator Done(Action action)
    {
        IEnumerator Run()
        {
            action();
            yield break;
        }
        return Run().WrapToIl2Cpp();
    }
}

public sealed class CustomHatAsset : AddressableAsset<HatViewData>
{
    private HatViewData view = null!;
    public CustomHatAsset(IntPtr ptr) : base(ptr) { }
    public CustomHatAsset() : base(ClassInjector.DerivedConstructorPointer<CustomHatAsset>()) => ClassInjector.DerivedConstructorBody(this);

    [HideFromIl2Cpp]
    internal static AddressableAsset<HatViewData> For(CustomCosmetic item) =>
        new CustomHatAsset { view = item.View.Cast<HatViewData>() }.Cast<AddressableAsset<HatViewData>>();

    public override HatViewData GetAsset() => view;
    public override void LoadAsync(Il2CppAction? onSuccessCb = null, Il2CppAction? onErrorcb = null, Il2CppAction? onFinishedcb = null)
    {
        onSuccessCb?.Invoke();
        onFinishedcb?.Invoke();
    }
    public override void Unload() { }
    public override void Destroy() { }
    public override AssetLoadState GetState() => AssetLoadState.Success;
}

public sealed class CustomVisorAsset : AddressableAsset<VisorViewData>
{
    private VisorViewData view = null!;
    public CustomVisorAsset(IntPtr ptr) : base(ptr) { }
    public CustomVisorAsset() : base(ClassInjector.DerivedConstructorPointer<CustomVisorAsset>()) => ClassInjector.DerivedConstructorBody(this);

    [HideFromIl2Cpp]
    internal static AddressableAsset<VisorViewData> For(CustomCosmetic item) =>
        new CustomVisorAsset { view = item.View.Cast<VisorViewData>() }.Cast<AddressableAsset<VisorViewData>>();

    public override VisorViewData GetAsset() => view;
    public override void LoadAsync(Il2CppAction? onSuccessCb = null, Il2CppAction? onErrorcb = null, Il2CppAction? onFinishedcb = null)
    {
        onSuccessCb?.Invoke();
        onFinishedcb?.Invoke();
    }
    public override void Unload() { }
    public override void Destroy() { }
    public override AssetLoadState GetState() => AssetLoadState.Success;
}

public sealed class CustomPlateAsset : AddressableAsset<NamePlateViewData>
{
    private NamePlateViewData view = null!;
    public CustomPlateAsset(IntPtr ptr) : base(ptr) { }
    public CustomPlateAsset() : base(ClassInjector.DerivedConstructorPointer<CustomPlateAsset>()) => ClassInjector.DerivedConstructorBody(this);

    [HideFromIl2Cpp]
    internal static AddressableAsset<NamePlateViewData> For(CustomCosmetic item) =>
        new CustomPlateAsset { view = item.View.Cast<NamePlateViewData>() }.Cast<AddressableAsset<NamePlateViewData>>();

    public override NamePlateViewData GetAsset() => view;
    public override void LoadAsync(Il2CppAction? onSuccessCb = null, Il2CppAction? onErrorcb = null, Il2CppAction? onFinishedcb = null)
    {
        onSuccessCb?.Invoke();
        onFinishedcb?.Invoke();
    }
    public override void Unload() { }
    public override void Destroy() { }
    public override AssetLoadState GetState() => AssetLoadState.Success;
}

public sealed class CustomPreviewAsset : AddressableAsset<PreviewViewData>
{
    private PreviewViewData view = null!;
    public CustomPreviewAsset(IntPtr ptr) : base(ptr) { }
    public CustomPreviewAsset() : base(ClassInjector.DerivedConstructorPointer<CustomPreviewAsset>()) => ClassInjector.DerivedConstructorBody(this);

    [HideFromIl2Cpp]
    internal static AddressableAsset For(CustomCosmetic item)
    {
        var data = ScriptableObject.CreateInstance<PreviewViewData>();
        data.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        data.PreviewSprite = item.Sprite;
        return new CustomPreviewAsset { view = data }.Cast<AddressableAsset>();
    }

    public override PreviewViewData GetAsset() => view;
    public override void LoadAsync(Il2CppAction? onSuccessCb = null, Il2CppAction? onErrorcb = null, Il2CppAction? onFinishedcb = null)
    {
        onSuccessCb?.Invoke();
        onFinishedcb?.Invoke();
    }
    public override void Unload() { }
    public override void Destroy() { }
    public override AssetLoadState GetState() => AssetLoadState.Success;
}

// Lookup and wardrobe lists

[AlwaysOn]
[HarmonyPatch(typeof(HatManager), nameof(HatManager.GetHatById))]
internal static class CustomHatLookupPatch
{
    public static bool Prefix([HarmonyArgument(0)] string id, ref HatData __result)
    {
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Hat }) return true;
        __result = item.Data.Cast<HatData>();
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(HatManager), nameof(HatManager.GetVisorById))]
internal static class CustomVisorLookupPatch
{
    public static bool Prefix([HarmonyArgument(0)] string id, ref VisorData __result)
    {
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Visor }) return true;
        __result = item.Data.Cast<VisorData>();
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(HatManager), nameof(HatManager.GetNamePlateById))]
internal static class CustomPlateLookupPatch
{
    public static bool Prefix([HarmonyArgument(0)] string id, ref NamePlateData __result)
    {
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Plate }) return true;
        __result = item.Data.Cast<NamePlateData>();
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(HatManager), nameof(HatManager.Initialize))]
internal static class CustomCosmeticInstallPatch
{
    public static void Postfix(HatManager __instance) => Guard.Run("CustomCosmetics", () => CustomCosmetics.Install(__instance));
}

[AlwaysOn]
[HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
internal static class CustomCosmeticMenuInstallPatch
{
    public static void Prefix() => Guard.Run("CustomCosmetics", CustomCosmetics.Ensure);
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticData), nameof(CosmeticData.GetItemName))]
internal static class CustomCosmeticNamePatch
{
    public static bool Prefix(CosmeticData __instance, ref string __result)
    {
        var item = CustomCosmetics.Find(__instance);
        if (item == null) return true;
        __result = item.Name;
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticData), nameof(CosmeticData.SetPreview))]
internal static class CustomCosmeticPreviewPatch
{
    public static bool Prefix(CosmeticData __instance, [HarmonyArgument(0)] SpriteRenderer renderer, [HarmonyArgument(1)] int color)
    {
        var item = CustomCosmetics.Find(__instance);
        if (item == null) return true;
        if (renderer != null)
        {
            renderer.sprite = item.Sprite;
            PlayerMaterial.SetColors(color, renderer);
        }
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticData), nameof(CosmeticData.CoLoadPreview))]
internal static class CustomCosmeticLoadPreviewPatch
{
    public static bool Prefix(CosmeticData __instance, [HarmonyArgument(0)] Il2CppSystem.Action<Sprite, AddressableAsset> onLoaded)
    {
        var item = CustomCosmetics.Find(__instance);
        if (item == null) return true;
        onLoaded?.Invoke(item.Sprite, CustomPreviewAsset.For(item));
        return false;
    }
}

// Assets

[AlwaysOn]
[HarmonyPatch(typeof(HatData), nameof(HatData.CreateAddressableAsset))]
internal static class CustomHatAssetPatch
{
    public static bool Prefix(HatData __instance, ref AddressableAsset<HatViewData> __result)
    {
        var item = CustomCosmetics.Find(__instance);
        if (item == null) return true;
        __result = CustomCosmetics.HatAsset(item);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(VisorData), nameof(VisorData.CreateAddressableAsset))]
internal static class CustomVisorAssetPatch
{
    public static bool Prefix(VisorData __instance, ref AddressableAsset<VisorViewData> __result)
    {
        var item = CustomCosmetics.Find(__instance);
        if (item == null) return true;
        __result = CustomCosmetics.VisorAsset(item);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(NamePlateData), nameof(NamePlateData.CreateAddressableAsset))]
internal static class CustomPlateAssetPatch
{
    public static bool Prefix(NamePlateData __instance, ref AddressableAsset<NamePlateViewData> __result)
    {
        var item = CustomCosmetics.Find(__instance);
        if (item == null) return true;
        __result = CustomCosmetics.PlateAsset(item);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(HatData), nameof(HatData.CoLoadIcon))]
internal static class CustomHatIconPatch
{
    public static bool Prefix(HatData __instance, [HarmonyArgument(0)] Il2CppSystem.Action<Sprite, AddressableAsset> onLoaded, ref Il2CppEnumerator __result)
    {
        var item = CustomCosmetics.Find(__instance);
        if (item == null) return true;
        __result = CustomCosmetics.Done(() => onLoaded?.Invoke(item.Sprite, CustomCosmetics.HatAsset(item)));
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(VisorData), nameof(VisorData.CoLoadIcon))]
internal static class CustomVisorIconPatch
{
    public static bool Prefix(VisorData __instance, [HarmonyArgument(0)] Il2CppSystem.Action<Sprite, AddressableAsset> onLoaded, ref Il2CppEnumerator __result)
    {
        var item = CustomCosmetics.Find(__instance);
        if (item == null) return true;
        __result = CustomCosmetics.Done(() => onLoaded?.Invoke(item.Sprite, CustomCosmetics.VisorAsset(item)));
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(NamePlateData), nameof(NamePlateData.CoLoadIcon))]
internal static class CustomPlateIconPatch
{
    public static bool Prefix(NamePlateData __instance, [HarmonyArgument(0)] Il2CppSystem.Action<Sprite, AddressableAsset> onLoaded, ref Il2CppEnumerator __result)
    {
        var item = CustomCosmetics.Find(__instance);
        if (item == null) return true;
        __result = CustomCosmetics.Done(() => onLoaded?.Invoke(item.Sprite, CustomCosmetics.PlateAsset(item)));
        return false;
    }
}

// Rendering

[AlwaysOn]
[HarmonyPatch(typeof(HatParent), nameof(HatParent.SetHat), typeof(string), typeof(int))]
internal static class CustomHatByIdPatch
{
    public static bool Prefix(HatParent __instance, [HarmonyArgument(0)] string id, [HarmonyArgument(1)] int color)
    {
        if (!CustomCosmetics.Ready) return true;
        if (CustomCosmetics.IsLocal(__instance)) id = CustomCosmetics.Shown(CosmeticSlot.Hat, id);
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Hat }) return true;
        __instance.SetHat(item.Data.Cast<HatData>(), color);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(HatParent), nameof(HatParent.SetHat), typeof(int))]
internal static class CustomHatRenderPatch
{
    public static bool Prefix(HatParent __instance, [HarmonyArgument(0)] int color)
    {
        var item = CustomCosmetics.Find(__instance.Hat);
        if (item == null) return true;
        __instance.SetMaterialColor(color);
        __instance.UnloadAsset();
        __instance.viewAsset = CustomCosmetics.HatAsset(item);
        __instance.PopulateFromViewData();
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(HatParent), nameof(HatParent.LateUpdate))]
internal static class CustomHatUpdatePatch
{
    public static bool Prefix(HatParent __instance) => CustomCosmetics.Find(__instance.Hat) == null;
}

[AlwaysOn]
[HarmonyPatch(typeof(VisorLayer), nameof(VisorLayer.SetVisor), typeof(string), typeof(int))]
internal static class CustomVisorByIdPatch
{
    public static bool Prefix(VisorLayer __instance, [HarmonyArgument(0)] string id, [HarmonyArgument(1)] int color)
    {
        if (!CustomCosmetics.Ready) return true;
        if (CustomCosmetics.IsLocal(__instance)) id = CustomCosmetics.Shown(CosmeticSlot.Visor, id);
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Visor }) return true;
        __instance.SetVisor(item.Data.Cast<VisorData>(), color);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(VisorLayer), nameof(VisorLayer.SetVisor), typeof(VisorData), typeof(int))]
internal static class CustomVisorRenderPatch
{
    public static bool Prefix(VisorLayer __instance, [HarmonyArgument(0)] VisorData data, [HarmonyArgument(1)] int color)
    {
        var item = CustomCosmetics.Find(data);
        if (item == null) return true;
        if (__instance.visorData == null || __instance.visorData.Pointer != data.Pointer) __instance.Image.sprite = null;
        __instance.visorData = data;
        __instance.SetMaterialColor(color);
        __instance.UnloadAsset();
        __instance.viewAsset = CustomCosmetics.VisorAsset(item);
        __instance.PopulateFromViewData();
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.GetHat))]
internal static class CustomHatCachePatch
{
    public static bool Prefix([HarmonyArgument(0)] string id, ref HatViewData __result)
    {
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Hat }) return true;
        __result = item.View.Cast<HatViewData>();
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.GetVisor))]
internal static class CustomVisorCachePatch
{
    public static bool Prefix([HarmonyArgument(0)] string id, ref VisorViewData __result)
    {
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Visor }) return true;
        __result = item.View.Cast<VisorViewData>();
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.HasVisor))]
internal static class CustomVisorCachedPatch
{
    public static bool Prefix([HarmonyArgument(0)] string id, ref bool __result)
    {
        if (CustomCosmetics.Find(id) is not { Slot: CosmeticSlot.Visor }) return true;
        __result = true;
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.GetNameplate))]
internal static class CustomPlateCachePatch
{
    public static bool Prefix([HarmonyArgument(0)] string id, ref NamePlateViewData __result)
    {
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Plate }) return true;
        __result = item.View.Cast<NamePlateViewData>();
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerVoteArea), nameof(PlayerVoteArea.SetCosmetics))]
internal static class CustomPlateVotePatch
{
    public static void Postfix(PlayerVoteArea __instance, [HarmonyArgument(0)] NetworkedPlayerInfo info)
    {
        CustomCosmetics.ShowPlate(info, __instance.Background);
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerVoteArea), nameof(PlayerVoteArea.PreviewNameplate))]
internal static class CustomPlatePreviewPatch
{
    public static bool Prefix(PlayerVoteArea __instance, [HarmonyArgument(0)] string id)
    {
        var item = CustomCosmetics.Find(id);
        if (item == null) return true;
        __instance.gameObject.SetActive(true);
        __instance.Background.sprite = item.Sprite;
        if (__instance.PlayerIcon != null) __instance.PlayerIcon.gameObject.SetActive(false);
        __instance.NameText.text = DataManager.Player.Customization.Name;
        if (ProgressionManager.Instance != null) __instance.LevelNumberText.text = ProgressionManager.Instance.CurrentVisualLevel;
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(NameplatesTab), nameof(NameplatesTab.OnEnable))]
internal static class CustomPlateTabPatch
{
    public static void Postfix(NameplatesTab __instance) => Guard.Run("PlateTab", () =>
    {
        foreach (var chip in __instance.ColorChips)
        {
            var item = CustomCosmetics.Find(chip.ProductId);
            if (item == null) continue;
            var plate = chip.TryCast<NameplateChip>();
            if (plate != null && plate.image != null) plate.image.sprite = item.Sprite;
        }
    });
}

[AlwaysOn]
[HarmonyPatch(typeof(PoolablePlayer), nameof(PoolablePlayer.UpdateFromPlayerOutfit))]
internal static class CustomOutfitPreviewPatch
{
    public static void Postfix(PoolablePlayer __instance, [HarmonyArgument(0)] NetworkedPlayerInfo.PlayerOutfit outfit)
    {
        if (!CustomCosmetics.IsLocal(outfit) || __instance.cosmetics == null) return;
        var hat = CustomCosmetics.Find(CustomCosmetics.Shown(CosmeticSlot.Hat, outfit.HatId));
        if (hat != null) __instance.cosmetics.SetHat(hat.Data.Cast<HatData>(), outfit.ColorId);
        var visor = CustomCosmetics.Find(CustomCosmetics.Shown(CosmeticSlot.Visor, outfit.VisorId));
        if (visor != null) __instance.cosmetics.SetVisor(visor.Data.Cast<VisorData>(), outfit.ColorId);
    }
}

// Keeping custom cosmetics local

[AlwaysOn]
[HarmonyPatch(typeof(PlayerCustomizationData), "set_Hat")]
internal static class CustomHatSavePatch
{
    public static void Prefix([HarmonyArgument(0)] string id) =>
        CustomCosmetics.Choose(CosmeticSlot.Hat, CustomCosmetics.Find(id) != null ? id : "");
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerCustomizationData), "set_Visor")]
internal static class CustomVisorSavePatch
{
    public static void Prefix([HarmonyArgument(0)] string id) =>
        CustomCosmetics.Choose(CosmeticSlot.Visor, CustomCosmetics.Find(id) != null ? id : "");
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerCustomizationData), "set_NamePlate")]
internal static class CustomPlateSavePatch
{
    public static void Prefix([HarmonyArgument(0)] string id) =>
        CustomCosmetics.Choose(CosmeticSlot.Plate, CustomCosmetics.Find(id) != null ? id : "");
}

[AlwaysOn]
[HarmonyPatch(typeof(AbstractUserSaveData), nameof(AbstractUserSaveData.HandleSave))]
internal static class CustomCosmeticFileSavePatch
{
    private static bool hidden;

    public static void Prefix(AbstractUserSaveData __instance)
    {
        hidden = __instance.TryCast<PlayerData>() != null;
        if (hidden) CustomCosmetics.Hide();
    }

    public static void Finalizer()
    {
        if (hidden) CustomCosmetics.Restore();
        hidden = false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerData), nameof(PlayerData.OnLoadComplete))]
internal static class CustomCosmeticFileLoadPatch
{
    public static void Postfix() => Guard.Run("RestoreCosmetics", CustomCosmetics.Restore);
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerCustomizationMenu), nameof(PlayerCustomizationMenu.Open))]
internal static class CustomCosmeticMenuPatch
{
    public static void Prefix() => Guard.Run("RestoreCosmetics", CustomCosmetics.Restore);
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetHat))]
internal static class CustomHatRpcPatch
{
    public static void Prefix([HarmonyArgument(0)] ref string id) => id = CustomCosmetics.Network(CosmeticSlot.Hat, id);
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetVisor))]
internal static class CustomVisorRpcPatch
{
    public static void Prefix([HarmonyArgument(0)] ref string id) => id = CustomCosmetics.Network(CosmeticSlot.Visor, id);
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetNamePlate))]
internal static class CustomPlateRpcPatch
{
    public static void Prefix([HarmonyArgument(0)] ref string id) => id = CustomCosmetics.Network(CosmeticSlot.Plate, id);
}

[AlwaysOn]
[HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.UpdateHat))]
internal static class CustomHatDataPatch
{
    public static void Prefix([HarmonyArgument(0)] ref string id) => id = CustomCosmetics.Network(CosmeticSlot.Hat, id);
}

[AlwaysOn]
[HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.UpdateVisor))]
internal static class CustomVisorDataPatch
{
    public static void Prefix([HarmonyArgument(0)] ref string id) => id = CustomCosmetics.Network(CosmeticSlot.Visor, id);
}

[AlwaysOn]
[HarmonyPatch(typeof(NetworkedPlayerInfo), nameof(NetworkedPlayerInfo.UpdateNamePlate))]
internal static class CustomPlateDataPatch
{
    public static void Prefix([HarmonyArgument(0)] ref string id) => id = CustomCosmetics.Network(CosmeticSlot.Plate, id);
}

[AlwaysOn]
[HarmonyPatch(typeof(HatsTab), nameof(HatsTab.OnEnable))]
internal static class CustomHatsTabListPatch
{
    public static void Prefix() => Guard.Run("RestoreCosmetics", () =>
    {
        CustomCosmetics.Ensure();
        CustomCosmetics.Restore();
    });
}

[AlwaysOn]
[HarmonyPatch(typeof(VisorsTab), nameof(VisorsTab.OnEnable))]
internal static class CustomVisorsTabListPatch
{
    public static void Prefix() => Guard.Run("RestoreCosmetics", () =>
    {
        CustomCosmetics.Ensure();
        CustomCosmetics.Restore();
    });
}

[AlwaysOn]
[HarmonyPatch(typeof(NameplatesTab), nameof(NameplatesTab.OnEnable))]
internal static class CustomNameplatesTabListPatch
{
    public static void Prefix() => Guard.Run("RestoreCosmetics", () =>
    {
        CustomCosmetics.Ensure();
        CustomCosmetics.Restore();
    });
}

[AlwaysOn]
[HarmonyPatch(typeof(HatsTab), nameof(HatsTab.SelectHat))]
internal static class CustomHatHoverPatch
{
    public static void Postfix(HatsTab __instance, [HarmonyArgument(0)] HatData hat)
    {
        var local = PlayerControl.LocalPlayer;
        if (hat == null || hat.BlocksVisors || local == null || local.Data == null) return;
        var visor = CustomCosmetics.Find(CustomCosmetics.Shown(CosmeticSlot.Visor, local.Data.DefaultOutfit.VisorId));
        if (visor != null) __instance.PlayerPreview.SetVisor(visor.Data.Cast<VisorData>(), __instance.GetDisplayColor());
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(VisorsTab), nameof(VisorsTab.SelectVisor))]
internal static class CustomVisorHoverPatch
{
    public static void Postfix(VisorsTab __instance)
    {
        var local = PlayerControl.LocalPlayer;
        if (local == null || local.Data == null) return;
        var hat = CustomCosmetics.Find(CustomCosmetics.Shown(CosmeticSlot.Hat, local.Data.DefaultOutfit.HatId));
        if (hat != null) __instance.PlayerPreview.SetHat(hat.Data.Cast<HatData>(), __instance.GetDisplayColor());
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(ShapeshifterPanel), nameof(ShapeshifterPanel.SetPlayer))]
internal static class CustomPlateShiftPatch
{
    public static void Postfix(ShapeshifterPanel __instance, [HarmonyArgument(1)] NetworkedPlayerInfo info) =>
        CustomCosmetics.ShowPlate(info, __instance.Background);
}

[AlwaysOn]
[HarmonyPatch(typeof(HideAndSeekDeathPopupNameplate), nameof(HideAndSeekDeathPopupNameplate.SetPlayer), typeof(NetworkedPlayerInfo))]
internal static class CustomPlateDeathPatch
{
    public static void Postfix(HideAndSeekDeathPopupNameplate __instance, [HarmonyArgument(0)] NetworkedPlayerInfo info) =>
        CustomCosmetics.ShowPlate(info, __instance.background);
}

[AlwaysOn]
[HarmonyPatch(typeof(EndGameManager), nameof(EndGameManager.Start))]
internal static class CustomEndGamePatch
{
    public static void Prefix() => Guard.Run("EndGameCosmetics", () =>
        CustomCosmetics.Remember(EndGameResult.CachedLocalPlayer?.Outfit));
}

[AlwaysOn]
[HarmonyPatch(typeof(PoolablePlayer), nameof(PoolablePlayer.UpdateFromDataManager), typeof(PlayerMaterial.MaskType))]
internal static class CustomSavedPreviewPatch
{
    public static void Prefix() => Guard.Run("RestoreCosmetics", CustomCosmetics.Restore);
}

[AlwaysOn]
[HarmonyPatch(typeof(PoolablePlayer), nameof(PoolablePlayer.UpdateFromDataManager), typeof(PlayerMaterial.MaskType), typeof(int))]
internal static class CustomSavedColorPreviewPatch
{
    public static void Prefix() => Guard.Run("RestoreCosmetics", CustomCosmetics.Restore);
}

[AlwaysOn]
[HarmonyPatch(typeof(HatsTab), nameof(HatsTab.ClickEquip))]
internal static class CustomHatEquipPatch
{
    public static void Postfix(HatsTab __instance) => Guard.Run("EquipHat", () =>
    {
        if (__instance.currentHat != null) CustomCosmetics.Equipped(CosmeticSlot.Hat, __instance.currentHat.ProductId);
    });
}

[AlwaysOn]
[HarmonyPatch(typeof(VisorsTab), nameof(VisorsTab.ClickEquip))]
internal static class CustomVisorEquipPatch
{
    public static void Postfix(VisorsTab __instance) => Guard.Run("EquipVisor", () =>
        CustomCosmetics.Equipped(CosmeticSlot.Visor, __instance.visorId));
}

[AlwaysOn]
[HarmonyPatch(typeof(NameplatesTab), nameof(NameplatesTab.ClickEquip))]
internal static class CustomPlateEquipPatch
{
    public static void Postfix(NameplatesTab __instance) => Guard.Run("EquipPlate", () =>
        CustomCosmetics.Equipped(CosmeticSlot.Plate, __instance.plateId));
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.SetHat))]
internal static class CustomPlayerHatPatch
{
    public static void Postfix(PlayerControl __instance) => CustomCosmetics.ApplyTo(__instance);
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.SetVisor))]
internal static class CustomPlayerVisorPatch
{
    public static void Postfix(PlayerControl __instance) => CustomCosmetics.ApplyTo(__instance);
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RawSetOutfit))]
internal static class CustomPlayerOutfitPatch
{
    public static void Postfix(PlayerControl __instance) => CustomCosmetics.ApplyTo(__instance);
}

[AlwaysOn]
[HarmonyPatch(typeof(InventoryManager), nameof(InventoryManager.CheckEquipped))]
internal static class CustomInventoryCheckPatch
{
    public static void Prefix() => Guard.Run("CustomCosmetics", CustomCosmetics.Ensure);
    public static void Postfix() => Guard.Run("RestoreCosmetics", CustomCosmetics.Restore);
}

[AlwaysOn]
[HarmonyPatch(typeof(HatParent), nameof(HatParent.SetHat), typeof(HatData), typeof(int))]
internal static class CustomHatDataRenderPatch
{
    public static void Postfix(HatParent __instance, [HarmonyArgument(0)] HatData hat)
    {
        var item = CustomCosmetics.Find(hat);
        if (item == null) return;
        if (__instance.viewAsset != null && __instance.viewAsset.TryCast<CustomHatAsset>() != null) return;
        __instance.UnloadAsset();
        __instance.viewAsset = CustomCosmetics.HatAsset(item);
        __instance.PopulateFromViewData();
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(VisorLayer), nameof(VisorLayer.SetIdleAnim))]
internal static class CustomVisorIdlePatch
{
    public static bool Prefix(VisorLayer __instance, [HarmonyArgument(0)] int color)
    {
        if (CustomCosmetics.Find(__instance.visorData) == null) return true;
        __instance.SetVisor(__instance.visorData, color);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(HatParent), nameof(HatParent.SetIdleAnim))]
internal static class CustomHatIdlePatch
{
    public static bool Prefix(HatParent __instance, [HarmonyArgument(0)] int color)
    {
        if (CustomCosmetics.Find(__instance.Hat) == null) return true;
        __instance.SetHat(color);
        var position = __instance.transform.localPosition;
        __instance.transform.localPosition = new Vector3(position.x, position.y, 0f);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.CoAddHat))]
internal static class CustomHatCacheAddPatch
{
    public static bool Prefix(CosmeticsCache __instance, [HarmonyArgument(0)] string id, ref Il2CppEnumerator __result)
    {
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Hat }) return true;
        __result = CustomCosmetics.Done(() => __instance.hats[id] = CustomCosmetics.HatAsset(item));
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.CoAddVisor))]
internal static class CustomVisorCacheAddPatch
{
    public static bool Prefix(CosmeticsCache __instance, [HarmonyArgument(0)] string id, ref Il2CppEnumerator __result)
    {
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Visor }) return true;
        __result = CustomCosmetics.Done(() => __instance.visors[id] = CustomCosmetics.VisorAsset(item));
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(CosmeticsCache), nameof(CosmeticsCache.CoAddNameplate))]
internal static class CustomPlateCacheAddPatch
{
    public static bool Prefix(CosmeticsCache __instance, [HarmonyArgument(0)] string id, ref Il2CppEnumerator __result)
    {
        var item = CustomCosmetics.Find(id);
        if (item is not { Slot: CosmeticSlot.Plate }) return true;
        __result = CustomCosmetics.Done(() => __instance.nameplates[id] = CustomCosmetics.PlateAsset(item));
        return false;
    }
}
