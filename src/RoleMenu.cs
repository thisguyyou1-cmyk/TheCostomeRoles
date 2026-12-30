using AmongUs.GameOptions;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal static class RoleMenu
{
    private const int Mask = 20;
    private static readonly int StencilComp = Shader.PropertyToID("_StencilComp");
    private static readonly int Stencil = Shader.PropertyToID("_Stencil");

    public static bool Modded;
    private static bool switching;
    private static GameSettingMenu? owner;
    private static PassiveButton? tabButton;
    private static GameObject? vanillaList;
    private static GameObject? moddedList;
    private static readonly List<PassiveButton> TeamTabs = new();
    private static readonly Dictionary<int, RoleInfo> Rows = new();
    private static readonly Dictionary<int, RoleOption> Options = new();
    private static readonly List<GameObject> Detail = new();
    private static readonly List<RoleOptionSetting> RowObjects = new();
    private static RoleTeam team = RoleTeam.Crew;
    private static float listScroll;
    private static bool inDetail;
    private static bool savedLayout;
    private static Vector3 descPos, descScale, labelPos, bgPos;
    private static Vector2 bgSize;
    private static string headerText = "";
    private static Color headerSpriteColor, headerTextColor;

    private static RolesSettingsMenu Menu => owner!.RoleSettingsTab;

    public static void Setup(GameSettingMenu gsm)
    {
        if (owner == gsm && tabButton != null) return;
        owner = gsm;
        Modded = false;
        inDetail = false;
        savedLayout = false;
        TeamTabs.Clear();
        Rows.Clear();
        Options.Clear();
        Detail.Clear();
        RowObjects.Clear();
        moddedList = null;
        vanillaList = null;

        if (!Net.IsHost || gsm.RoleSettingsTab == null || gsm.RoleSettingsButton == null) return;
        if (GameOptionsManager.Instance.CurrentGameOptions.GameMode != GameModes.Normal) return;

        var presets = gsm.GamePresetsButton.transform;
        var settings = gsm.GameSettingsButton.transform;
        var roles = gsm.RoleSettingsButton.transform;
        var step = roles.localPosition.y - settings.localPosition.y;
        if (Mathf.Abs(step) < 0.1f) step = -0.637f;

        var button = Object.Instantiate(gsm.RoleSettingsButton, roles.parent);
        button.name = "ModdedRolesButton";
        button.gameObject.SetActive(true);
        SetLabel(button, "Modded Roles");
        Tint(button, new Color(1f, 0.78f, 0.25f));
        button.OnClick = new Button.ButtonClickedEvent();
        button.OnClick.AddListener((Action)(() => Open(false)));
        button.OnMouseOver = new UnityEvent();
        button.OnMouseOver.AddListener((Action)(() => Open(true)));
        button.SelectButton(false);
        tabButton = button;

        var top = presets.localPosition;
        var spacing = step * 0.8f;
        var all = new[] { presets, settings, roles, button.transform };
        for (var i = 0; i < all.Length; i++)
        {
            var t = all[i];
            t.localPosition = new Vector3(top.x, top.y + spacing * i, top.z);
            var scale = t.localScale;
            t.localScale = new Vector3(scale.x, scale.y * 0.8f, scale.z);
        }
    }

    private static void Tint(PassiveButton button, Color color)
    {
        foreach (var sprite in new[] { button.inactiveSprites, button.activeSprites, button.selectedSprites })
        {
            if (sprite == null) continue;
            var renderer = sprite.GetComponent<SpriteRenderer>();
            if (renderer != null) renderer.color = color;
        }
    }

    private static void SetLabel(PassiveButton button, string text)
    {
        var label = button.buttonText != null ? button.buttonText : button.GetComponentInChildren<TextMeshPro>(true);
        if (label == null) return;
        Untranslate(label);
        label.text = text;
    }

    private static void Untranslate(Component component)
    {
        var translator = component.GetComponent<TextTranslatorTMP>();
        if (translator != null) Object.DestroyImmediate(translator);
    }

    private static void Open(bool preview) => Guard.Run("OpenModdedRoles", () =>
    {
        if (owner == null) return;
        if (preview && Controller.currentTouchType != Controller.TouchType.Joystick) return;
        switching = true;
        try { owner.ChangeTab(2, preview); }
        finally { switching = false; }
        if (!Modded) Enter();
        ShowList();
        owner.RoleSettingsButton.SelectButton(false);
        if (!preview && tabButton != null) tabButton.SelectButton(true);
        owner.MenuDescriptionText.text = "Change the count, chance, and options of The Custom Roles.";
    });

    public static void OnChangeTab(GameSettingMenu gsm, bool preview)
    {
        if (switching || owner != gsm) return;
        if (preview && Controller.currentTouchType != Controller.TouchType.Joystick) return;
        if (Modded) Leave();
        if (tabButton != null) tabButton.SelectButton(false);
    }

    private static void Enter()
    {
        var menu = Menu;
        if (menu.QuotaTabSelectables == null) menu.InitialSetup();
        if (menu.roleTabs == null || menu.roleTabs.Count == 0) menu.SetQuotaTab();
        vanillaList = menu.RoleChancesSettings;
        vanillaInner = menu.scrollBar.Inner;
        if (moddedList == null)
        {
            moddedList = Object.Instantiate(vanillaList, vanillaList.transform.parent);
            moddedList.name = "ModdedRoleChances";
            for (var i = moddedList.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(moddedList.transform.GetChild(i).gameObject);
        }
        Modded = true;
        vanillaList.SetActive(false);
        menu.RoleChancesSettings = moddedList;
        Scroll(moddedList.transform);
        moddedList.SetActive(true);
    }

    private static Transform? vanillaInner;

    private static void Scroll(Transform content)
    {
        var inner = vanillaInner;
        Menu.scrollBar.Inner = inner != null && content.IsChildOf(inner) ? inner : content;
    }

    private static void Leave()
    {
        var menu = Menu;
        CloseDetail();
        Modded = false;
        if (moddedList != null) moddedList.SetActive(false);
        foreach (var tab in TeamTabs) if (tab != null) tab.gameObject.SetActive(false);
        if (menu.roleTabs != null)
            foreach (var tab in menu.roleTabs) if (tab != null) tab.gameObject.SetActive(true);
        if (menu.AllButton != null) menu.AllButton.gameObject.SetActive(true);
        if (vanillaList != null)
        {
            menu.RoleChancesSettings = vanillaList;
            menu.scrollBar.Inner = vanillaInner != null ? vanillaInner : vanillaList.transform;
            vanillaList.SetActive(true);
            menu.roleChances = new Il2CppSystem.Collections.Generic.List<RoleOptionSetting>();
            menu.QuotaTabSelectables = new Il2CppSystem.Collections.Generic.List<UiElement>();
            foreach (var row in vanillaList.GetComponentsInChildren<RoleOptionSetting>(true))
            {
                menu.roleChances.Add(row);
                foreach (var b in row.ControllerSelectable) menu.QuotaTabSelectables.Add(b);
            }
            menu.scrollBar.CalculateAndSetYBounds(menu.roleChances.Count + 3, 1f, 6f, 0.43f);
            menu.scrollBar.ScrollToTop();
        }
    }

    public static void ShowList(bool keepScroll = false)
    {
        var menu = Menu;
        CloseDetail();
        if (menu.roleTabs != null)
            foreach (var tab in menu.roleTabs) if (tab != null) tab.gameObject.SetActive(false);
        if (menu.AllButton != null) menu.AllButton.gameObject.SetActive(false);
        EnsureTeamTabs();

        if (vanillaList != null) vanillaList.SetActive(false);
        moddedList!.SetActive(true);
        menu.AdvancedRolesSettings.SetActive(false);
        menu.RoleChancesSettings = moddedList;
        Scroll(moddedList.transform);

        for (var i = moddedList.transform.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(moddedList.transform.GetChild(i).gameObject);
        Rows.Clear();
        RowObjects.Clear();
        menu.roleChances = new Il2CppSystem.Collections.Generic.List<RoleOptionSetting>();
        menu.QuotaTabSelectables = new Il2CppSystem.Collections.Generic.List<UiElement>();
        menu.ControllerSelectable.Clear();

        var y = 0.662f;
        var color = RoleCatalog.TeamColor(team);
        var header = Object.Instantiate(menu.categoryHeaderEditRoleOrigin, Vector3.zero, Quaternion.identity, moddedList.transform);
        header.SetHeader(StringNames.None, Mask);
        Untranslate(header.Title);
        header.Title.text = $"MODDED {RoleCatalog.TeamName(team).ToUpperInvariant()} ROLES";
        header.Title.color = TextOn(color);
        header.Background.color = color;
        if (header.blankLabel != null) header.blankLabel.color = Shade(color, 0.5f);
        if (header.chanceLabel != null) header.chanceLabel.color = Shade(color, 0.25f);
        if (header.countLabel != null) header.countLabel.color = Shade(color, 0.25f);
        header.transform.localPosition = new Vector3(4.986f, y, -2f);
        header.gameObject.SetActive(true);
        y -= 0.522f;

        foreach (var role in RoleCatalog.All.Where(r => r.Team == team))
        {
            CreateRow(role, y);
            y -= 0.43f;
        }

        menu.scrollBar.CalculateAndSetYBounds(RowObjects.Count + 3, 1f, 6f, 0.43f);
        if (keepScroll) menu.scrollBar.ScrollPercentY(listScroll);
        else menu.scrollBar.ScrollToTop();

        for (var i = 0; i < TeamTabs.Count; i++) TeamTabs[i].SelectButton(i == (int)team);
    }

    private static void EnsureTeamTabs()
    {
        var menu = Menu;
        if (TeamTabs.Count == 0 || TeamTabs[0] == null)
        {
            TeamTabs.Clear();
            var x = -1.928f;
            foreach (var t in new[] { RoleTeam.Crew, RoleTeam.Impostor, RoleTeam.Neutral })
            {
                var tab = Object.Instantiate(menu.AllButton, Vector3.zero, Quaternion.identity, menu.roleSettingsTabParent);
                tab.name = "ModdedTab_" + t;
                tab.transform.localPosition = new Vector3(x, 2.275f, -2f);
                var color = RoleCatalog.TeamColor(t);
                foreach (var part in new[] { "Inactive", "Highlight", "Selected" })
                {
                    var child = tab.transform.Find(part);
                    var renderer = child != null ? child.GetComponent<SpriteRenderer>() : null;
                    if (renderer != null) renderer.color = color;
                }
                var textChild = tab.transform.Find("Text");
                var label = textChild != null ? textChild.GetComponent<TextMeshPro>() : tab.GetComponentInChildren<TextMeshPro>(true);
                if (label != null)
                {
                    Untranslate(label);
                    label.color = Color.black;
                    label.text = t switch { RoleTeam.Crew => "<size=45%>CREW</size>", RoleTeam.Impostor => "<size=45%>IMP</size>", _ => "<size=45%>NEUT</size>" };
                }
                var captured = t;
                tab.OnClick = new Button.ButtonClickedEvent();
                tab.OnClick.AddListener((Action)(() => Guard.Run("TeamTab", () => { team = captured; ShowList(); })));
                TeamTabs.Add(tab);
                x += 0.762f;
            }

            var general = Object.Instantiate(menu.AllButton, Vector3.zero, Quaternion.identity, menu.roleSettingsTabParent);
            general.name = "ModdedTab_General";
            general.transform.localPosition = new Vector3(x, 2.275f, -2f);
            var gChild = general.transform.Find("Text");
            var gLabel = gChild != null ? gChild.GetComponent<TextMeshPro>() : general.GetComponentInChildren<TextMeshPro>(true);
            if (gLabel != null)
            {
                Untranslate(gLabel);
                gLabel.text = "<size=40%>MOD</size>";
            }
            general.OnClick = new Button.ButtonClickedEvent();
            general.OnClick.AddListener((Action)(() => Guard.Run("GeneralTab", ShowGeneral)));
            TeamTabs.Add(general);

            var modes = Object.Instantiate(menu.AllButton, Vector3.zero, Quaternion.identity, menu.roleSettingsTabParent);
            modes.name = "ModdedTab_Modes";
            modes.transform.localPosition = new Vector3(x + 0.762f, 2.275f, -2f);
            var mChild = modes.transform.Find("Text");
            var mLabel = mChild != null ? mChild.GetComponent<TextMeshPro>() : modes.GetComponentInChildren<TextMeshPro>(true);
            if (mLabel != null)
            {
                Untranslate(mLabel);
                mLabel.text = "<size=36%>MODE</size>";
            }
            modes.OnClick = new Button.ButtonClickedEvent();
            modes.OnClick.AddListener((Action)(() => Guard.Run("ModesTab", ShowModes)));
            TeamTabs.Add(modes);
        }
        foreach (var tab in TeamTabs) tab.gameObject.SetActive(true);
    }

    private static void CreateRow(RoleInfo role, float y)
    {
        var menu = Menu;
        var row = Object.Instantiate(menu.roleOptionSettingOrigin, Vector3.zero, Quaternion.identity, moddedList!.transform);
        row.name = "ModdedRole_" + role.Id;
        row.transform.localPosition = new Vector3(-0.15f, y, -2f);
        Rows[row.GetInstanceID()] = role;
        RowObjects.Add(row);

        var basis = RoleManager.Instance.GetRole(role.Team == RoleTeam.Impostor ? RoleTypes.Shapeshifter : RoleTypes.Engineer);
        row.SetRole(GameOptionsManager.Instance.CurrentGameOptions.RoleOptions, basis, Mask);
        ApplyMask(row.gameObject);
        row.OnValueChanged = (Action<OptionBehaviour>)(_ => { });
        row.SetClickMask(menu.ButtonClickMask);
        Untranslate(row.titleText);
        RefreshRow(row, role);

        var config = Object.Instantiate(row.CountMinusBtn, row.CountMinusBtn.transform.parent, true);
        config.name = "ModdedRoleOptions";
        config.transform.localPosition += new Vector3(-2.4f, 0f, 0f);
        var glyph = config.GetComponentInChildren<TextMeshPro>(true);
        if (glyph != null)
        {
            Untranslate(glyph);
            glyph.text = ">";
            glyph.color = Color.white;
        }
        config.interactableColor = new Color(0.15f, 0.15f, 0.15f);
        config.interactableHoveredColor = Color.gray;
        if (config.buttonSprite != null) config.buttonSprite.color = config.interactableColor;
        config.OnClick = new Button.ButtonClickedEvent();
        config.OnClick.AddListener((Action)(() => Guard.Run("RoleOptions", () => ShowRole(role))));
        config.SetInteractable(true);
        config.gameObject.SetActive(true);
        ApplyMask(config.gameObject);

        row.gameObject.SetActive(true);
        menu.roleChances.Add(row);
        foreach (var b in row.ControllerSelectable)
        {
            menu.QuotaTabSelectables.Add(b);
            menu.ControllerSelectable.Add(b);
        }
    }

    public static bool TryRow(RoleOptionSetting row, out RoleInfo role) => Rows.TryGetValue(row.GetInstanceID(), out role!);

    public static void RefreshRow(RoleOptionSetting row, RoleInfo role)
    {
        row.titleText.text = role.Name;
        row.titleText.color = TextOn(role.Color);
        row.labelSprite.color = role.Color;
        row.roleMaxCount = role.Count;
        row.roleChance = role.Chance;
        row.countText.text = role.Count.ToString();
        row.chanceText.text = role.Chance + "%";
        EnableButtons(row);
    }

    public static void EnableButtons(RoleOptionSetting row)
    {
        row.CountMinusBtn.SetInteractable(true);
        row.CountPlusBtn.SetInteractable(true);
        row.ChanceMinusBtn.SetInteractable(true);
        row.ChancePlusBtn.SetInteractable(true);
    }

    public static void AdjustCount(RoleOptionSetting row, RoleInfo role, int delta)
    {
        var count = role.Count + delta;
        if (count > RoleCatalog.MaxCount) count = 0;
        if (count < 0) count = RoleCatalog.MaxCount;
        if (count > 0 && role.Chance == 0) role.Chance = 50;
        if (count == 0) role.Chance = 0;
        role.Count = count;
        RefreshRow(row, role);
    }

    public static void AdjustChance(RoleOptionSetting row, RoleInfo role, int delta)
    {
        var chance = role.Chance + delta;
        if (chance > 100) chance = 0;
        if (chance < 0) chance = 100;
        if (chance > 0 && role.Count == 0) role.Count = 1;
        if (chance == 0) role.Count = 0;
        role.Chance = chance;
        RefreshRow(row, role);
    }

    private static void ShowRole(RoleInfo role) =>
        ShowDetail(role.Name.ToUpperInvariant(), role.Blurb, role.Color, role.Options);

    private static void ShowGeneral()
    {
        ShowDetail("THE CUSTOM ROLES", "General settings for the mod.", new Color(1f, 0.78f, 0.25f), RoleCatalog.Global);
        for (var i = 0; i < TeamTabs.Count; i++) TeamTabs[i].SelectButton(i == 3);
    }

    private static void ShowModes()
    {
        ShowDetail("GAME MODES", "Pick a game mode and a map. Dleks is the hidden flipped version of The Skeld. Custom maps have their own rules and events. Type /map to see them all.", new Color(0.75f, 0.45f, 1f), RoleCatalog.Modes);
        for (var i = 0; i < TeamTabs.Count; i++) TeamTabs[i].SelectButton(i == 4);
    }

    private static void ShowDetail(string title, string description, Color color, RoleOption[] options)
    {
        var menu = Menu;
        if (!inDetail) listScroll = menu.scrollBar.GetScrollPercY();
        CloseDetail();
        inDetail = true;

        var adv = menu.AdvancedRolesSettings.transform;
        var desc = menu.roleDescriptionText.transform.parent;
        var label = adv.Find("InfoLabelBackground");
        var image = adv.Find("Imagebackground");
        var bg = adv.Find("Background");
        var headerT = adv.Find("CategoryHeaderMasked");
        var header = headerT != null ? headerT.GetComponent<CategoryHeaderMasked>() : null;

        if (!savedLayout)
        {
            savedLayout = true;
            descPos = desc.localPosition;
            descScale = desc.localScale;
            if (label != null) labelPos = label.localPosition;
            if (bg != null)
            {
                bgPos = bg.localPosition;
                bgSize = bg.GetComponent<SpriteRenderer>().size;
            }
            if (header != null) headerText = header.Title.text;
            headerSpriteColor = menu.roleHeaderSprite.color;
            headerTextColor = menu.roleHeaderText.color;
        }

        menu.advancedSettingChildren ??= new Il2CppSystem.Collections.Generic.List<OptionBehaviour>();
        foreach (var child in menu.advancedSettingChildren) if (child != null) Object.Destroy(child.gameObject);
        menu.advancedSettingChildren.Clear();

        moddedList!.SetActive(false);
        menu.AdvancedRolesSettings.SetActive(true);
        Scroll(adv);

        if (image != null) image.gameObject.SetActive(false);
        if (menu.roleScreenshot != null) menu.roleScreenshot.gameObject.SetActive(false);
        desc.localPosition = new Vector3(1.5f, -0.2731f, -1f);
        desc.localScale = new Vector3(0.09f, 0.2f, 0.5687f);
        if (label != null) label.localPosition = new Vector3(-0.7f, 0.1054f, -2.5f);
        if (bg != null)
        {
            bg.localPosition = new Vector3(1.4041f, -7.08f, 0f);
            bg.GetComponent<SpriteRenderer>().size = new Vector2(89.4628f, 100f);
        }

        Untranslate(menu.roleTitleText);
        Untranslate(menu.roleDescriptionText);
        menu.roleTitleText.text = title;
        menu.roleDescriptionText.text = description;
        menu.roleHeaderSprite.color = color;
        menu.roleHeaderText.color = TextOn(color);

        if (header != null)
        {
            Untranslate(header.Title);
            header.Title.text = "< BACK TO MODDED ROLES";
            var back = header.GetComponent<PassiveButton>();
            if (back == null)
            {
                var box = header.gameObject.AddComponent<BoxCollider2D>();
                box.size = new Vector2(7f, 0.7f);
                box.offset = new Vector2(1.5f, -0.3f);
                back = header.gameObject.AddComponent<PassiveButton>();
                back.Colliders = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Collider2D>(new Collider2D[] { box });
                var template = menu.BackButton != null ? menu.BackButton.GetComponent<PassiveButton>() : null;
                if (template != null) back.ClickSound = template.ClickSound;
                if (back.OnClick == null) back.OnClick = new Button.ButtonClickedEvent();
                back.OnMouseOver = new UnityEvent();
                back.OnMouseOut = new UnityEvent();
                back.ClickMask = menu.ButtonClickMask;
                back.OnClick.AddListener((Action)(() => Guard.Run("BackToList", () => { if (Modded) ShowList(true); })));
            }
            back.enabled = true;
            back.SetButtonEnableState(true);
        }

        menu.ControllerSelectable.Clear();
        var y = -1f;
        foreach (var option in options)
        {
            var behaviour = CreateOption(option, adv);
            behaviour.transform.localPosition = new Vector3(1.1f, y, -2f);
            behaviour.gameObject.SetActive(true);
            behaviour.Initialize();
            foreach (var element in behaviour.GetComponentsInChildren<UiElement>(false))
                menu.ControllerSelectable.Add(element);
            y -= 0.45f;
        }

        menu.scrollBar.SetYBoundsMax(Mathf.Max(0f, -y - 3f));
        menu.scrollBar.ScrollToTop();
    }

    private static OptionBehaviour CreateOption(RoleOption option, Transform parent)
    {
        var menu = Menu;
        OptionBehaviour behaviour;
        if (option.IsToggle)
        {
            var toggle = Object.Instantiate(menu.checkboxOrigin, parent);
            Options[toggle.GetInstanceID()] = option;
            var data = ScriptableObject.CreateInstance<CheckboxGameSetting>();
            data.Type = OptionTypes.Checkbox;
            data.Title = StringNames.Accept;
            toggle.SetUpFromData(data, Mask);
            toggle.CheckMark.enabled = option.On;
            Untranslate(toggle.TitleText);
            behaviour = toggle;
        }
        else
        {
            var number = Object.Instantiate(menu.numberOptionOrigin, parent);
            Options[number.GetInstanceID()] = option;
            var data = ScriptableObject.CreateInstance<FloatGameSetting>();
            data.Type = OptionTypes.Float;
            data.Title = StringNames.Accept;
            data.Value = option.Value;
            data.Increment = option.Step;
            data.ValidRange = new FloatRange(option.Min, option.Max);
            data.FormatString = "0.0";
            data.SuffixType = NumberSuffixes.None;
            number.SetUpFromData(data, Mask);
            number.Value = option.Value;
            number.oldValue = option.Value;
            number.Increment = option.Step;
            number.ValidRange = new FloatRange(option.Min, option.Max);
            Untranslate(number.TitleText);
            behaviour = number;
        }
        behaviour.name = "ModdedOption_" + option.Key;
        behaviour.OnValueChanged = (Action<OptionBehaviour>)(_ => { });
        behaviour.SetClickMask(menu.ButtonClickMask);
        if (behaviour.LabelBackground != null) behaviour.LabelBackground.enabled = false;
        ApplyMask(behaviour.gameObject);
        Detail.Add(behaviour.gameObject);
        return behaviour;
    }

    public static bool TryOption(OptionBehaviour behaviour, out RoleOption option) =>
        Options.TryGetValue(behaviour.GetInstanceID(), out option!);

    public static void RefreshNumber(NumberOption number, RoleOption option)
    {
        number.Value = option.Value;
        number.oldValue = option.Value;
        number.TitleText.text = option.Title;
        number.ValueText.text = option.Choices != null ? $"<size=60%>{option.Display()}</size>" : option.Display();
        number.PlusBtn.SetInteractable(true);
        number.MinusBtn.SetInteractable(true);
    }

    public static void RefreshToggle(ToggleOption toggle, RoleOption option)
    {
        toggle.TitleText.text = option.Title;
        toggle.CheckMark.enabled = option.On;
    }

    private static void CloseDetail()
    {
        if (owner == null) return;
        var menu = Menu;
        foreach (var go in Detail) if (go != null) Object.Destroy(go);
        Detail.Clear();
        Options.Clear();
        if (!inDetail) return;
        inDetail = false;

        var adv = menu.AdvancedRolesSettings.transform;
        var desc = menu.roleDescriptionText.transform.parent;
        desc.localPosition = descPos;
        desc.localScale = descScale;
        var label = adv.Find("InfoLabelBackground");
        if (label != null) label.localPosition = labelPos;
        var image = adv.Find("Imagebackground");
        if (image != null) image.gameObject.SetActive(true);
        if (menu.roleScreenshot != null) menu.roleScreenshot.gameObject.SetActive(true);
        var bg = adv.Find("Background");
        if (bg != null)
        {
            bg.localPosition = bgPos;
            bg.GetComponent<SpriteRenderer>().size = bgSize;
        }
        var headerT = adv.Find("CategoryHeaderMasked");
        var header = headerT != null ? headerT.GetComponent<CategoryHeaderMasked>() : null;
        if (header != null)
        {
            header.Title.text = headerText;
            var back = header.GetComponent<PassiveButton>();
            if (back != null) back.enabled = false;
        }
        menu.roleHeaderSprite.color = headerSpriteColor;
        menu.roleHeaderText.color = headerTextColor;
        menu.AdvancedRolesSettings.SetActive(false);
    }

    public static void Clear()
    {
        if (owner != null && Modded) Leave();
        if (tabButton != null) Object.Destroy(tabButton.gameObject);
        if (moddedList != null) Object.Destroy(moddedList);
        foreach (var tab in TeamTabs) if (tab != null) Object.Destroy(tab.gameObject);
        TeamTabs.Clear();
        Rows.Clear();
        Options.Clear();
        RowObjects.Clear();
        Modded = false;
        owner = null;
        tabButton = null;
        moddedList = null;
    }

    public static void RefreshAll()
    {
        foreach (var row in RowObjects)
            if (row != null && TryRow(row, out var role)) RefreshRow(row, role);
    }

    private static void ApplyMask(GameObject root)
    {
        foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
            renderer.material.SetInt(PlayerMaterial.MaskLayer, Mask);
        foreach (var text in root.GetComponentsInChildren<TextMeshPro>(true))
        {
            var material = text.fontMaterial;
            material.SetFloat(StencilComp, 3f);
            material.SetFloat(Stencil, Mask);
        }
    }

    private static Color TextOn(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.55f ? Color.black : Color.white;

    private static Color Shade(Color c, float amount) => Color.Lerp(c, Color.black, amount);
}

[HarmonyPatch(typeof(GameSettingMenu), nameof(GameSettingMenu.Start))]
internal static class SettingsStartPatch
{
    public static void Postfix(GameSettingMenu __instance) => Guard.Run("SettingsStart", () => RoleMenu.Setup(__instance));
}

[HarmonyPatch(typeof(GameSettingMenu), nameof(GameSettingMenu.ChangeTab))]
internal static class SettingsTabPatch
{
    public static void Prefix(GameSettingMenu __instance, [HarmonyArgument(1)] bool previewOnly) =>
        Guard.Run("SettingsTab", () => RoleMenu.OnChangeTab(__instance, previewOnly));
}

[HarmonyPatch(typeof(RolesSettingsMenu), nameof(RolesSettingsMenu.OpenChancesTab))]
internal static class ChancesTabPatch
{
    public static bool Prefix()
    {
        if (!RoleMenu.Modded) return true;
        Guard.Run("ModdedList", () => RoleMenu.ShowList());
        return false;
    }
}

[HarmonyPatch(typeof(RolesSettingsMenu), nameof(RolesSettingsMenu.RefreshChildren))]
internal static class RefreshPatch
{
    public static bool Prefix()
    {
        if (!RoleMenu.Modded) return true;
        Guard.Run("ModdedRefresh", RoleMenu.RefreshAll);
        return false;
    }
}

[HarmonyPatch(typeof(RolesSettingsMenu), nameof(RolesSettingsMenu.Update))]
internal static class MenuUpdatePatch
{
    public static bool Prefix(RolesSettingsMenu __instance)
    {
        if (!RoleMenu.Modded) return true;
        __instance.cachedData = GameOptionsManager.Instance.CurrentGameOptions.RoleOptions;
        return false;
    }
}

[HarmonyPatch(typeof(RoleOptionSetting), nameof(RoleOptionSetting.UpdateValuesAndText))]
internal static class RowTextPatch
{
    public static bool Prefix(RoleOptionSetting __instance)
    {
        if (!RoleMenu.TryRow(__instance, out var role)) return true;
        RoleMenu.RefreshRow(__instance, role);
        return false;
    }
}

[HarmonyPatch(typeof(RoleOptionSetting), nameof(RoleOptionSetting.IncreaseCount))]
internal static class CountUpPatch
{
    public static bool Prefix(RoleOptionSetting __instance)
    {
        if (!RoleMenu.TryRow(__instance, out var role)) return true;
        RoleMenu.AdjustCount(__instance, role, 1);
        return false;
    }
}

[HarmonyPatch(typeof(RoleOptionSetting), nameof(RoleOptionSetting.DecreaseCount))]
internal static class CountDownPatch
{
    public static bool Prefix(RoleOptionSetting __instance)
    {
        if (!RoleMenu.TryRow(__instance, out var role)) return true;
        RoleMenu.AdjustCount(__instance, role, -1);
        return false;
    }
}

[HarmonyPatch(typeof(RoleOptionSetting), nameof(RoleOptionSetting.IncreaseChance))]
internal static class ChanceUpPatch
{
    public static bool Prefix(RoleOptionSetting __instance)
    {
        if (!RoleMenu.TryRow(__instance, out var role)) return true;
        RoleMenu.AdjustChance(__instance, role, 10);
        return false;
    }
}

[HarmonyPatch(typeof(RoleOptionSetting), nameof(RoleOptionSetting.DecreaseChance))]
internal static class ChanceDownPatch
{
    public static bool Prefix(RoleOptionSetting __instance)
    {
        if (!RoleMenu.TryRow(__instance, out var role)) return true;
        RoleMenu.AdjustChance(__instance, role, -10);
        return false;
    }
}

[HarmonyPatch(typeof(RoleOptionSetting), nameof(RoleOptionSetting.AdjustCountButtonsActiveState))]
internal static class CountButtonsPatch
{
    public static bool Prefix(RoleOptionSetting __instance)
    {
        if (!RoleMenu.TryRow(__instance, out _)) return true;
        RoleMenu.EnableButtons(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(RoleOptionSetting), nameof(RoleOptionSetting.AdjustChanceButtonsActiveState))]
internal static class ChanceButtonsPatch
{
    public static bool Prefix(RoleOptionSetting __instance)
    {
        if (!RoleMenu.TryRow(__instance, out _)) return true;
        RoleMenu.EnableButtons(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(NumberOption), nameof(NumberOption.Initialize))]
internal static class NumberInitPatch
{
    public static bool Prefix(NumberOption __instance)
    {
        if (!RoleMenu.TryOption(__instance, out var option)) return true;
        RoleMenu.RefreshNumber(__instance, option);
        return false;
    }
}

[HarmonyPatch(typeof(NumberOption), nameof(NumberOption.UpdateValue))]
internal static class NumberUpdatePatch
{
    public static bool Prefix(NumberOption __instance)
    {
        if (!RoleMenu.TryOption(__instance, out var option)) return true;
        RoleMenu.RefreshNumber(__instance, option);
        return false;
    }
}

[HarmonyPatch(typeof(NumberOption), nameof(NumberOption.AdjustButtonsActiveState))]
internal static class NumberButtonsPatch
{
    public static bool Prefix(NumberOption __instance)
    {
        if (!RoleMenu.TryOption(__instance, out _)) return true;
        __instance.PlusBtn.SetInteractable(true);
        __instance.MinusBtn.SetInteractable(true);
        return false;
    }
}

internal static class NumberStep
{
    public static bool Apply(NumberOption number, int direction)
    {
        if (!RoleMenu.TryOption(number, out var option)) return true;
        var next = option.Value + option.Step * direction;
        if (next > option.Max + 0.001f) next = option.Min;
        if (next < option.Min - 0.001f) next = option.Max;
        option.Value = next;
        RoleMenu.RefreshNumber(number, option);
        if (option == RoleCatalog.LobbySize) Guard.Run("LobbySize", BigLobbies.Changed);
        if (option == RoleCatalog.Map && GameStartManager.Instance != null)
            Guard.Run("MapPreview", () => GameStartManager.Instance.UpdateMapImage((MapNames)GameOptionsManager.Instance.CurrentGameOptions.MapId));
        return false;
    }
}

[HarmonyPatch(typeof(NumberOption), nameof(NumberOption.Increase))]
internal static class NumberUpPatch
{
    public static bool Prefix(NumberOption __instance) => NumberStep.Apply(__instance, 1);
}

[HarmonyPatch(typeof(NumberOption), nameof(NumberOption.Decrease))]
internal static class NumberDownPatch
{
    public static bool Prefix(NumberOption __instance) => NumberStep.Apply(__instance, -1);
}

[HarmonyPatch(typeof(ToggleOption), nameof(ToggleOption.Initialize))]
internal static class ToggleInitPatch
{
    public static bool Prefix(ToggleOption __instance)
    {
        if (!RoleMenu.TryOption(__instance, out var option)) return true;
        RoleMenu.RefreshToggle(__instance, option);
        return false;
    }
}

[HarmonyPatch(typeof(ToggleOption), nameof(ToggleOption.UpdateValue))]
internal static class ToggleUpdatePatch
{
    public static bool Prefix(ToggleOption __instance)
    {
        if (!RoleMenu.TryOption(__instance, out var option)) return true;
        RoleMenu.RefreshToggle(__instance, option);
        return false;
    }
}

[HarmonyPatch(typeof(ToggleOption), nameof(ToggleOption.Toggle))]
internal static class TogglePatch
{
    public static bool Prefix(ToggleOption __instance)
    {
        if (!RoleMenu.TryOption(__instance, out var option)) return true;
        option.Value = option.On ? 0f : 1f;
        RoleMenu.RefreshToggle(__instance, option);
        return false;
    }
}
