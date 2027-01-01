using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal static class HexPicker
{
    private static PlayerTab? tab;
    private static GameObject? opener;
    private static GameObject? panel;
    private static TextMeshPro? input;
    private static TextMeshPro? hint;
    private static SpriteRenderer? swatch;
    private static SpriteRenderer? openerSwatch;
    private static Sprite? white;
    private static string text = "";
    private static bool fresh;
    private static int preview;

    public static bool Open => panel != null && panel.activeInHierarchy;
    private static int closedFrame = -1;
    public static bool Capturing => Open || closedFrame == Time.frameCount;

    public static void Attach(PlayerTab owner, float y)
    {
        Clear();
        var menu = PlayerCustomizationMenu.Instance;
        if (menu == null || menu.itemName == null) return;
        tab = owner;

        var area = owner.ColorTabArea != null ? owner.ColorTabArea : owner.transform;
        var left = owner.XRange.min;
        var right = owner.XRange.max;
        var center = (left + right) / 2f;
        var width = Mathf.Clamp(Mathf.Abs(right - left) + 0.5f, 2.4f, 3.6f);

        opener = Button(area, "HexColorButton", "HEX COLOR", new Vector3(center, y, -1f), new Vector2(width * 0.8f, 0.42f),
            new Color(0.16f, 0.18f, 0.24f), Show);
        openerSwatch = Box(opener.transform, "Swatch", new Vector3(-width * 0.4f + 0.24f, 0f, -0.1f), new Vector2(0.26f, 0.26f), Rgb(CustomColors.HexValue));

        panel = new GameObject("HexColorPanel") { layer = 5 };
        panel.transform.SetParent(area, false);
        panel.transform.localPosition = new Vector3(center, owner.YStart - owner.YOffset * 1.8f, -5f);
        panel.SetActive(false);

        Box(panel.transform, "Border", new Vector3(0f, 0f, 0.1f), new Vector2(width + 0.08f, 2.38f), new Color(0.85f, 0.85f, 0.9f));
        var back = Box(panel.transform, "Back", Vector3.zero, new Vector2(width, 2.3f), new Color(0.1f, 0.11f, 0.15f));
        Clickable(back.gameObject, () => { });

        Label(panel.transform, "Type a hex color", new Vector3(0f, 0.85f, -0.2f), width - 0.2f, 2.2f);
        swatch = Box(panel.transform, "Swatch", new Vector3(-width / 2f + 0.45f, 0.25f, -0.2f), new Vector2(0.5f, 0.5f), Color.white);
        var fieldX = 0.3f;
        var fieldW = width - 1.1f;
        Box(panel.transform, "Field", new Vector3(fieldX, 0.25f, -0.1f), new Vector2(fieldW, 0.5f), new Color(0.02f, 0.02f, 0.03f));
        input = Label(panel.transform, "#", new Vector3(fieldX, 0.25f, -0.2f), fieldW - 0.1f, 2.6f);
        hint = Label(panel.transform, "", new Vector3(0f, -0.25f, -0.2f), width - 0.2f, 1.5f);

        var half = (width - 0.4f) / 2f;
        Button(panel.transform, "Apply", "APPLY", new Vector3(-half / 2f - 0.05f, -0.78f, -0.2f), new Vector2(half, 0.42f), new Color(0.2f, 0.6f, 0.3f), Apply);
        Button(panel.transform, "Cancel", "CANCEL", new Vector3(half / 2f + 0.05f, -0.78f, -0.2f), new Vector2(half, 0.42f), new Color(0.7f, 0.2f, 0.2f), Cancel);
    }

    public static void Clear()
    {
        if (panel != null && panel.activeSelf) CustomColors.Paint(CustomColors.HexValue);
        if (opener != null) Object.Destroy(opener);
        if (panel != null) Object.Destroy(panel);
        opener = panel = null;
        input = hint = null;
        swatch = openerSwatch = null;
        tab = null;
    }

    private static void Show()
    {
        if (panel == null || tab == null) return;
        text = CustomColors.HexValue.ToString("X6");
        preview = CustomColors.HexValue;
        fresh = true;
        SetChips(false);
        panel.SetActive(true);
        Refresh();
    }

    private static void Hide()
    {
        if (panel != null) panel.SetActive(false);
        closedFrame = Time.frameCount;
        SetChips(true);
        if (openerSwatch != null) openerSwatch.color = Rgb(CustomColors.HexValue);
    }

    private static void SetChips(bool visible)
    {
        if (tab == null || tab.ColorChips == null) return;
        foreach (var chip in tab.ColorChips)
            if (chip != null) chip.gameObject.SetActive(visible);
        if (opener != null) opener.SetActive(visible);
    }

    private static void Apply()
    {
        if (tab == null) return;
        if (!CustomColors.TryParseHex(text, out var rgb))
        {
            if (hint != null) hint.text = "<#FF6666>Use 3 or 6 characters, like FF8800</color>";
            return;
        }
        CustomColors.SaveHex(rgb);
        CustomColors.Equip(CustomColors.HexId);
        var chips = tab.ColorChips;
        if (chips != null && CustomColors.HexId < chips.Count)
            chips[CustomColors.HexId].Inner.SpriteColor = Palette.PlayerColors[CustomColors.HexId];
        Hide();
        tab.SelectColor(CustomColors.HexId);
    }

    private static void Cancel()
    {
        CustomColors.Paint(CustomColors.HexValue);
        Hide();
        if (tab == null) return;
        var chosen = CustomColors.ChosenId;
        tab.SelectColor(chosen >= 0 ? chosen : tab.GetDisplayColor());
    }

    public static void Update(PlayerTab owner)
    {
        if (!Open || tab == null || owner.Pointer != tab.Pointer) return;

        var ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                   Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
        var changed = false;
        if (ctrl)
        {
            if (Input.GetKeyDown(KeyCode.V) && CustomColors.TryParseHex(GUIUtility.systemCopyBuffer, out var pasted))
            {
                text = pasted.ToString("X6");
                fresh = false;
                changed = true;
            }
            else if (Input.GetKeyDown(KeyCode.C) && text.Length > 0) GUIUtility.systemCopyBuffer = "#" + text;
            else if (Input.GetKeyDown(KeyCode.A)) fresh = true;
        }
        else
        {
            for (var i = 0; i <= 9; i++)
                if (Input.GetKeyDown(KeyCode.Alpha0 + i) || Input.GetKeyDown(KeyCode.Keypad0 + i)) changed |= Type((char)('0' + i));
            for (var i = 0; i < 6; i++)
                if (Input.GetKeyDown(KeyCode.A + i)) changed |= Type((char)('A' + i));
        }

        if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.Delete))
        {
            text = fresh ? "" : text.Length > 0 ? text[..^1] : text;
            fresh = false;
            changed = true;
        }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            Apply();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cancel();
            return;
        }
        if (changed) Refresh();
        else if (input != null) input.text = Display();
    }

    private static bool Type(char c)
    {
        if (fresh)
        {
            text = "";
            fresh = false;
        }
        if (text.Length >= 6) return false;
        text += c;
        return true;
    }

    private static string Display()
    {
        if (fresh) return $"<#FFD54A>#{text}</color>";
        var caret = text.Length < 6 && Time.unscaledTime % 1f < 0.5f ? "_" : "";
        return "#" + text + caret;
    }

    private static void Refresh()
    {
        if (input != null) input.text = Display();
        var valid = CustomColors.TryParseHex(text, out var rgb);
        if (valid && (text.Length == 6 || text.Length == 3))
        {
            preview = rgb;
            CustomColors.Paint(rgb);
            if (tab != null)
            {
                tab.SelectColor(CustomColors.HexId);
                if (PlayerCustomizationMenu.Instance != null) PlayerCustomizationMenu.Instance.SetItemName(CustomColors.HexText(rgb));
            }
        }
        if (swatch != null) swatch.color = Rgb(preview);
        if (hint != null) hint.text = "<#BBBBBB>0-9 and A-F. Ctrl+V pastes. Enter applies.</color>";
    }

    private static Color Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    private static Sprite White()
    {
        if (white != null) return white;
        var texture = new Texture2D(4, 4, TextureFormat.ARGB32, false);
        var pixels = new Color32[16];
        Array.Fill(pixels, new Color32(255, 255, 255, 255));
        texture.SetPixels32(pixels);
        texture.Apply();
        texture.hideFlags |= HideFlags.HideAndDontSave;
        white = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        white.hideFlags |= HideFlags.HideAndDontSave;
        return white;
    }

    private static SpriteRenderer Box(Transform parent, string name, Vector3 position, Vector2 size, Color color)
    {
        var obj = new GameObject(name) { layer = 5 };
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = position;
        obj.transform.localScale = new Vector3(size.x, size.y, 1f);
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = White();
        renderer.color = color;
        return renderer;
    }

    private static PassiveButton Clickable(GameObject obj, Action onClick)
    {
        var collider = obj.AddComponent<BoxCollider2D>();
        collider.size = Vector2.one;
        var wasActive = obj.activeSelf;
        obj.SetActive(false);
        var button = obj.AddComponent<PassiveButton>();
        button.Colliders = new Il2CppReferenceArray<Collider2D>(new Collider2D[] { collider });
        button.OnUp = true;
        button.OnClick = new Button.ButtonClickedEvent();
        button.OnClick.AddListener((Action)(() => Guard.Run("HexPicker", onClick)));
        button.OnMouseOver = new UnityEvent();
        button.OnMouseOut = new UnityEvent();
        obj.SetActive(wasActive);
        return button;
    }

    private static GameObject Button(Transform parent, string name, string label, Vector3 position, Vector2 size, Color color, Action onClick)
    {
        var root = new GameObject(name) { layer = 5 };
        root.transform.SetParent(parent, false);
        root.transform.localPosition = position;
        Box(root.transform, "Border", new Vector3(0f, 0f, 0.05f), size + new Vector2(0.06f, 0.06f), new Color(0.9f, 0.9f, 0.95f));
        var back = Box(root.transform, "Back", Vector3.zero, size, color);
        var button = Clickable(back.gameObject, onClick);
        var hover = Color.Lerp(color, Color.white, 0.2f);
        button.OnMouseOver.AddListener((Action)(() => { if (back != null) back.color = hover; }));
        button.OnMouseOut.AddListener((Action)(() => { if (back != null) back.color = color; }));
        Label(root.transform, label, new Vector3(0f, 0f, -0.1f), size.x - 0.1f, 2f);
        return root;
    }

    private static TextMeshPro Label(Transform parent, string value, Vector3 position, float width, float size)
    {
        var source = PlayerCustomizationMenu.Instance.itemName;
        var label = Object.Instantiate(source, parent);
        label.name = "Label";
        Visuals.Untranslate(label);
        for (var i = label.transform.childCount - 1; i >= 0; i--) Object.Destroy(label.transform.GetChild(i).gameObject);
        label.gameObject.SetActive(true);
        label.transform.localPosition = position;
        label.transform.localRotation = Quaternion.identity;
        label.transform.localScale = Vector3.one;
        label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        label.rectTransform.sizeDelta = new Vector2(width, 0.4f);
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = 0.8f;
        label.color = Color.white;
        label.text = value;
        return label;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerTab), nameof(PlayerTab.Update))]
internal static class HexPickerUpdatePatch
{
    public static void Postfix(PlayerTab __instance)
    {
        if (HexPicker.Open) Guard.Run("HexPicker", () => HexPicker.Update(__instance));
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(InventoryTab), nameof(InventoryTab.OnDisable))]
internal static class HexPickerClosePatch
{
    public static void Prefix(InventoryTab __instance)
    {
        if (__instance.TryCast<PlayerTab>() != null) Guard.Run("HexPicker", HexPicker.Clear);
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(PlayerCustomizationMenu), nameof(PlayerCustomizationMenu.Update))]
internal static class HexPickerMenuPatch
{
    public static bool Prefix(PlayerCustomizationMenu __instance)
    {
        if (!HexPicker.Capturing || ShipStatus.Instance != null) return true;
        __instance.equipButton.SetActive(false);
        __instance.equippedText.SetActive(false);
        return false;
    }
}

[AlwaysOn]
[HarmonyPatch(typeof(KeyboardJoystick), nameof(KeyboardJoystick.Update))]
internal static class HexPickerKeyboardPatch
{
    public static bool Prefix() => !HexPicker.Capturing;
}

[AlwaysOn]
[HarmonyPatch(typeof(ControllerManager), nameof(ControllerManager.Update))]
internal static class HexPickerControllerPatch
{
    public static bool Prefix() => !HexPicker.Capturing;
}

[AlwaysOn]
[HarmonyPatch(typeof(ControllerButtonBehavior), nameof(ControllerButtonBehavior.Update))]
internal static class HexPickerShortcutPatch
{
    public static bool Prefix() => !HexPicker.Capturing;
}
