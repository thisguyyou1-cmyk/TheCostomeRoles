using HarmonyLib;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal static class Visuals
{
    public static void Untranslate(Component component)
    {
        var translator = component.GetComponent<TextTranslatorTMP>();
        if (translator != null) Object.DestroyImmediate(translator);
    }

    public static void SetText(TextMeshPro? label, string text, Color color)
    {
        if (label == null) return;
        if (label.text != text)
        {
            Untranslate(label);
            label.text = text;
        }
        if (label.color != color) label.color = color;
    }

    public static void UpdateIntro()
    {
        var intro = IntroCutscene.Instance;
        var local = PlayerControl.LocalPlayer;
        if (intro == null || local == null || local.Data == null) return;
        var state = Game.State(local.PlayerId);
        if (state == null) return;

        if (!Modes.IsClassic)
        {
            var modeColor = Modes.Color(Modes.Current);
            var modeName = Modes.Name(Modes.Current);
            var modeInfo = Modes.Describe(Modes.Current);
            if (intro.TeamTitle != null && intro.TeamTitle.gameObject.activeInHierarchy)
            {
                SetText(intro.TeamTitle, modeName, modeColor);
                if (intro.BackgroundBar != null) intro.BackgroundBar.material.color = modeColor;
                if (intro.ImpostorText != null)
                {
                    intro.ImpostorText.gameObject.SetActive(true);
                    SetText(intro.ImpostorText, modeInfo, Color.white);
                }
            }
            if (intro.RoleText != null && intro.RoleText.gameObject.activeInHierarchy)
            {
                if (intro.YouAreText != null) intro.YouAreText.color = modeColor;
                SetText(intro.RoleText, Modes.Label(local), Color.white);
                SetText(intro.RoleBlurbText, $"<size=80%>{modeInfo}</size>", modeColor);
            }
            return;
        }

        var role = state.Role;
        var team = RoleCatalog.TeamOf(role);
        var color = RoleCatalog.ColorOf(role);
        var teamColor = RoleCatalog.TeamColor(team);

        if (intro.TeamTitle != null && intro.TeamTitle.gameObject.activeInHierarchy)
        {
            var title = team switch
            {
                RoleTeam.Impostor => "Impostor",
                RoleTeam.Neutral => "Neutral",
                _ => "Crewmate",
            };
            SetText(intro.TeamTitle, title, teamColor);
            if (intro.BackgroundBar != null) intro.BackgroundBar.material.color = teamColor;
            if (intro.ImpostorText != null)
            {
                intro.ImpostorText.gameObject.SetActive(true);
                var sub = team switch
                {
                    RoleTeam.Impostor => "Sabotage and kill everyone.",
                    RoleTeam.Neutral => "You play for yourself. Complete your own goal.",
                    _ => "There are enemies among us.",
                };
                SetText(intro.ImpostorText, sub + "\n<size=70%><#FFD54A>Modded game: The Custom Roles</color></size>", Color.white);
            }
        }

        if (intro.RoleText != null && intro.RoleText.gameObject.activeInHierarchy)
        {
            if (intro.YouAreText != null) intro.YouAreText.color = color;
            SetText(intro.RoleText, RoleCatalog.NameOf(role), color);
            var blurb = RoleCatalog.Describe(role);
            if (role is CustomRole.Executioner or CustomRole.Bounty && state.Target != byte.MaxValue)
                blurb += $" Your target is {Net.Name(state.Target)}.";
            SetText(intro.RoleBlurbText, $"<size=80%>{blurb}</size>", color);
        }
    }

    public static void MeetingLabels(MeetingHud meeting)
    {
        var local = PlayerControl.LocalPlayer;
        if (local == null || meeting.playerStates == null) return;
        foreach (var area in meeting.playerStates)
        {
            if (area == null || area.NameText == null) continue;
            var target = Net.Find(area.PlayerId.Value);
            if (target == null) continue;
            if (RoleCatalog.ShowIds.On) area.NameText.text = $"<#AAAAAA>{target.PlayerId}</color> {Net.Name(target)}";
            var old = area.NameText.transform.Find("ModdedRoleLabel");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (!Game.CanSeeRole(target, local)) continue;
            var label = Object.Instantiate(area.NameText, area.NameText.transform, true);
            Untranslate(label);
            label.name = "ModdedRoleLabel";
            label.transform.localPosition = new Vector3(0f, -0.18f, 0f);
            label.fontSize = 1.4f;
            label.enableWordWrapping = false;
            label.text = Game.RoleLabel(target);
            label.color = Color.white;
            area.NameText.color = RoleCatalog.ColorOf(Game.Role(target));
        }
    }

    private static TextMeshPro? banner;
    private static float nextBanner;

    public static void UpdateBanner()
    {
        if (!RoleCatalog.HostBanner.On)
        {
            ClearBanner();
            return;
        }
        if (Time.time < nextBanner) return;
        nextBanner = Time.time + 0.5f;
        if (!HudManager.InstanceExists) return;
        if (banner == null)
        {
            var go = new GameObject("CustomRolesBanner");
            go.layer = HudManager.Instance.gameObject.layer;
            go.transform.SetParent(HudManager.Instance.transform, false);
            go.transform.localPosition = new Vector3(0f, 2.65f, -50f);
            banner = go.AddComponent<TextMeshPro>();
            banner.alignment = TextAlignmentOptions.Center;
            banner.fontSize = 1.8f;
            banner.enableWordWrapping = false;
            banner.outlineColor = new Color32(0, 0, 0, 255);
            banner.outlineWidth = 0.2f;
            banner.color = Color.white;
        }
        banner.gameObject.SetActive(!Game.InMeeting && MeetingHud.Instance == null && ExileController.Instance == null);
        var alive = Net.AlivePlayers().Count;
        var local = PlayerControl.LocalPlayer;
        var mine = local != null && Game.State(local.PlayerId) != null ? $"  |  {Game.RoleLabel(local)}" : "";
        var timer = ModSettings.Current.Timer.Value ? $"  |  {Qol.Timer()}" : "";
        var map = CustomMaps.Current != null ? $"  |  {RoleCatalog.Paint(CustomMaps.Current.Tint, CustomMaps.Current.Name)}" : "";
        banner.text = $"{RoleCatalog.Paint(Modes.Color(Modes.Current), Modes.Name(Modes.Current))}{map}  |  {alive} alive{timer}{mine}";
    }

    public static void EndScreen(EndGameManager __instance) => Guard.Run("EndScreen", () =>
    {
        if (Game.LastResult.Length == 0 || __instance.WinText == null) return;
        var color = Game.LastColor;
        Visuals.Untranslate(__instance.WinText);
        __instance.WinText.color = color;
        if (__instance.BackgroundBar != null) __instance.BackgroundBar.material.color = color;

        var label = Object.Instantiate(__instance.WinText, __instance.WinText.transform.parent);
        Visuals.Untranslate(label);
        label.transform.position = __instance.WinText.transform.position + new Vector3(0f, -0.6f, 0f);
        label.transform.localScale = Vector3.one * 0.55f;
        label.alignment = TextAlignmentOptions.Center;
        label.text = Game.LastWinner;
        label.color = color;

        var camera = Camera.main;
        if (camera == null || Game.LastRoles.Count == 0 || !Modes.IsClassic) return;
        var summary = Object.Instantiate(__instance.WinText, __instance.WinText.transform.parent);
        Visuals.Untranslate(summary);
        var corner = camera.ViewportToWorldPoint(new Vector3(0f, 1f, camera.nearClipPlane));
        summary.transform.localScale = Vector3.one * 0.3f;
        summary.alignment = TextAlignmentOptions.TopLeft;
        summary.enableWordWrapping = false;
        summary.rectTransform.pivot = new Vector2(0f, 1f);
        summary.transform.position = new Vector3(corner.x + 0.2f, corner.y - 0.2f, -15f);
        summary.color = Color.white;
        summary.text = "<#FFD54A>Roles</color>\n" + string.Join("\n",
            Game.LastRoles.OrderByDescending(r => r.Winner).Select(r => $"{(r.Winner ? "* " : "")}{r.Name}: {RoleCatalog.Colored(r.Role)}"));
    });

    public static void ClearBanner()
    {
        if (banner != null) Object.Destroy(banner.gameObject);
        banner = null;
    }
}

[HarmonyPatch(typeof(TaskPanelBehaviour), nameof(TaskPanelBehaviour.SetTaskText))]
internal static class TaskPanelPatch
{
    public static void Postfix(TaskPanelBehaviour __instance, [HarmonyArgument(0)] string taskList) => Guard.Run("TaskPanel", () =>
    {
        var local = PlayerControl.LocalPlayer;
        if (!Guard.Live || local == null || local.Data == null || __instance.taskText == null) return;
        if (string.IsNullOrEmpty(taskList) || taskList == "None") return;
        var state = Game.State(local.PlayerId);
        if (state == null) return;

        var vanilla = local.Data.Role;
        if (vanilla != null && TranslationController.Instance != null)
            taskList = taskList.Replace($"\n{vanilla.NiceName} {TranslationController.Instance.GetString(StringNames.RoleHint)}\n{vanilla.BlurbMed}", string.Empty);

        if (!Modes.IsClassic)
        {
            var modeHeader = $"{RoleCatalog.Paint(Modes.Color(Modes.Current), Modes.Name(Modes.Current))}\n<size=80%>{Modes.Describe(Modes.Current)}</size>\n";
            __instance.taskText.text = Modes.Current == Mode.FreeForAll ? modeHeader : modeHeader + taskList;
            return;
        }

        var team = RoleCatalog.TeamOf(state.Role);
        var header = $"{RoleCatalog.Colored(state.Role, RoleCatalog.NameOf(state.Role))} ({RoleCatalog.Paint(RoleCatalog.TeamColor(team), RoleCatalog.TeamName(team))})\n<size=80%>{RoleCatalog.Describe(state.Role)}</size>\n";
        __instance.taskText.text = header + taskList;
    });
}

[HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.Start))]
internal static class HomeScreenPatch
{
    private static Sprite? sprite;
    public static bool Revealed;
    public static float RevealAt;
    public static TextMeshPro? Greeting;

    public static void Postfix(MainMenuManager __instance) => Guard.Run("HomeScreen", () =>
    {
        if (!RoleCatalog.MenuBackground.On) return;
        sprite ??= LoadSprite();
        if (sprite == null) return;

        var background = new GameObject("CustomRolesBackground");
        background.transform.SetParent(__instance.transform);
        background.transform.position = new Vector3(0f, 0f, 520f);
        var renderer = background.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;

        var camera = Camera.main;
        if (camera != null && camera.orthographic)
        {
            var height = camera.orthographicSize * 2f;
            var width = height * camera.aspect;
            var size = sprite.bounds.size;
            var scale = Mathf.Max(width / size.x, height / size.y);
            var parent = __instance.transform.lossyScale;
            if (scale > 0f && parent.x != 0f && parent.y != 0f)
                background.transform.localScale = new Vector3(scale / parent.x, scale / parent.y, 1f);
        }

        var particles = Object.FindObjectOfType<PlayerParticles>();
        if (particles != null) particles.gameObject.SetActive(false);

        var greeting = new GameObject("CustomRolesGreeting");
        greeting.transform.SetParent(__instance.transform);
        greeting.transform.position = new Vector3(0f, -2.5f, 0f);
        var text = greeting.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 3f;
        text.color = Color.white;
        text.outlineColor = new Color32(0, 0, 0, 255);
        text.outlineWidth = 0.2f;
        text.enableWordWrapping = false;
        text.fontWeight = FontWeight.Black;
        text.text = "<b><#FFD54A>Happy New Year!</color> <#FFFFFF>from The Custom Roles</color></b>";

        Greeting = text;
        var vanilla = GameObject.Find("BackgroundTexture");
        if (vanilla != null && Revealed) vanilla.SetActive(false);
        RevealAt = Time.time + 4f;
    });

    public static void Remove()
    {
        var background = GameObject.Find("CustomRolesBackground");
        if (background != null) Object.Destroy(background);
        if (Greeting != null) Object.Destroy(Greeting.gameObject);
        Greeting = null;
        var particles = Object.FindObjectOfType<PlayerParticles>(true);
        if (particles != null) particles.gameObject.SetActive(true);
        if (background != null && background.transform.parent != null)
        {
            foreach (var t in background.transform.parent.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "BackgroundTexture") continue;
                t.gameObject.SetActive(true);
                var pos = t.position;
                t.position = new Vector3(pos.x, 0f, pos.z);
            }
        }
        Revealed = false;
    }

    private static Sprite? LoadSprite()
    {
        using var stream = typeof(HomeScreenPatch).Assembly.GetManifestResourceStream("TheCustomRoles.newyear-bg.jpg");
        if (stream == null) return null;
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var texture = new Texture2D(2, 2, TextureFormat.ARGB32, true);
        if (!texture.LoadImage(memory.ToArray(), false))
        {
            Object.Destroy(texture);
            return null;
        }
        texture.hideFlags |= HideFlags.HideAndDontSave;
        var loaded = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.height / 6f);
        loaded.hideFlags |= HideFlags.HideAndDontSave;
        return loaded;
    }
}

[HarmonyPatch(typeof(SignInStatusComponent), nameof(SignInStatusComponent.SetOnline))]
internal static class OnlinePatch
{
    public static void Postfix() => HomeScreenPatch.RevealAt = Time.time + 0.1f;
}

[HarmonyPatch(typeof(MainMenuManager), nameof(MainMenuManager.LateUpdate))]
internal static class HomeScreenRevealPatch
{
    public static void Postfix()
    {
        if (HomeScreenPatch.Greeting != null)
        {
            var pulse = 1f + Mathf.Sin(Time.time * 2f) * 0.04f;
            HomeScreenPatch.Greeting.transform.localScale = new Vector3(pulse, pulse, 1f);
        }
        if (HomeScreenPatch.Revealed || !RoleCatalog.MenuBackground.On || Time.time < HomeScreenPatch.RevealAt) return;
        var vanilla = GameObject.Find("BackgroundTexture");
        if (vanilla == null) return;
        var pos = vanilla.transform.position;
        vanilla.transform.position = Vector3.Lerp(pos, new Vector3(pos.x, 7.1f, pos.z), Time.deltaTime * 1.4f);
        if (pos.y > 7f)
        {
            HomeScreenPatch.Revealed = true;
            vanilla.SetActive(false);
        }
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.FixedUpdate))]
internal static class HostNamePatch
{
    private static readonly float[] Next = new float[256];
    private static float nextError;

    public static void Postfix(PlayerControl __instance)
    {
        if (!Game.Started || !Guard.Live || __instance == null) return;
        var local = PlayerControl.LocalPlayer;
        if (local == null || local.Data == null) return;
        var id = __instance.PlayerId;
        var now = Time.unscaledTime;
        if (now < Next[id]) return;
        Next[id] = now + 0.2f;
        try { Game.DrawHostName(__instance, local); }
        catch (Exception ex)
        {
            if (Time.time < nextError) return;
            nextError = Time.time + 5f;
            Plugin.Error("HostName", ex);
        }
    }
}
