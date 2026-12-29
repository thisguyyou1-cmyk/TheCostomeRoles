using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal static class StartButtons
{
    private static GameStartManager? owner;
    private static PassiveButton? force;
    private static PassiveButton? stop;
    private static PassiveButton? invite;

    public static void Update(GameStartManager manager)
    {
        if (!Net.IsHost || manager.StartButton == null || LobbyBehaviour.Instance == null)
        {
            Hide();
            return;
        }

        if (owner != manager || force == null || stop == null || invite == null)
        {
            Clear();
            Create(manager);
        }

        if (Practice.Local && GameData.Instance != null && manager.PlayerCounter != null && BigLobbies.Capacity > BigLobbies.Vanilla)
        {
            var count = GameData.Instance.PlayerCount;
            var capacity = BigLobbies.Capacity;
            if (count != shownCount || capacity != shownCapacity || manager.LastPlayerCount != count)
            {
                shownCount = count;
                shownCapacity = capacity;
                var color = count > manager.MinPlayers ? "#00FF00FF" : count == manager.MinPlayers ? "#FFFF00FF" : "#FF0000FF";
                manager.PlayerCounter.text = $"<color={color}>{count}/{capacity}";
            }
        }

        Qol.AutoStart(manager);
        var state = manager.startState;
        var counting = state == GameStartManager.StartingStates.Countdown;
        var idle = state == GameStartManager.StartingStates.NotStarting;

        if (idle && GameData.Instance != null)
        {
            var start = manager.StartButton;
            if (!start.gameObject.activeSelf) start.gameObject.SetActive(true);
            var ready = GameData.Instance.PlayerCount >= manager.MinPlayers;
            if (ready && !start.enabled)
            {
                start.SetButtonEnableState(true);
                manager.LastPlayerCount = -1;
            }
        }
        var visible = idle || counting;

        var show = visible && (counting || manager.StartButton.gameObject.activeSelf);
        Show(force!, show);
        Show(stop!, show);
        if (invite != null) Show(invite, show && LobbyBoard.Code() != null);
        var stoppable = counting || Qol.AutoPending;
        if (stopEnabled != stoppable)
        {
            stopEnabled = stoppable;
            stop!.SetButtonEnableState(stoppable);
        }
    }

    public static void Clear()
    {
        if (force != null) Object.Destroy(force.gameObject);
        if (stop != null) Object.Destroy(stop.gameObject);
        if (invite != null) Object.Destroy(invite.gameObject);
        force = stop = invite = null;
        owner = null;
    }

    private static void Hide()
    {
        if (force != null) force.gameObject.SetActive(false);
        if (stop != null) stop.gameObject.SetActive(false);
        if (invite != null) invite.gameObject.SetActive(false);
    }

    private static bool stopEnabled = true;
    private static int shownCount = -1, shownCapacity = -1;

    private static void Show(PassiveButton button, bool visible)
    {
        if (button.gameObject.activeSelf != visible) button.gameObject.SetActive(visible);
    }

    private static void Create(GameStartManager manager)
    {
        owner = manager;
        shownCount = -1;
        stopEnabled = true;
        var start = manager.StartButton.transform;
        var size = new Vector2(2f, 0.6f);
        var collider = manager.StartButton.GetComponentInChildren<Collider2D>(true);
        if (collider != null)
        {
            var box = collider.TryCast<BoxCollider2D>();
            if (box != null) size = box.size;
        }

        var scale = 0.6f;
        var offsetX = size.x * start.localScale.x * 0.27f;
        var offsetY = size.y * start.localScale.y * 1.05f;

        force = Clone(manager, "ForceStartButton", "FORCE START", new Color(0.95f, 0.6f, 0.1f),
            start.localPosition + new Vector3(-offsetX, offsetY, 0f), scale, ForceStart);
        stop = Clone(manager, "StopStartButton", "STOP", new Color(0.85f, 0.15f, 0.15f),
            start.localPosition + new Vector3(offsetX, offsetY, 0f), scale, Stop);
        invite = Clone(manager, "CopyInviteButton", "COPY INVITE", new Color(0.2f, 0.6f, 0.3f),
            start.localPosition + new Vector3(0f, offsetY + size.y * start.localScale.y * 0.7f, 0f), scale, LobbyBoard.CopyInvite);
    }

    private static PassiveButton Clone(GameStartManager manager, string name, string text, Color color, Vector3 position, float scale, Action onClick)
    {
        var source = manager.StartButton;
        var button = Object.Instantiate(source, source.transform.parent);
        button.name = name;
        button.transform.localPosition = position;
        var s = source.transform.localScale;
        button.transform.localScale = new Vector3(s.x * scale * 0.85f, s.y * scale, s.z);
        button.gameObject.SetActive(true);
        var aspect = button.GetComponent<AspectPosition>();
        if (aspect != null) Object.DestroyImmediate(aspect);
        button.transform.localPosition = position;
        button.Colliders = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Collider2D>(button.GetComponentsInChildren<Collider2D>(true).ToArray());

        foreach (var glyph in button.GetComponentsInChildren<ActionMapGlyphDisplay>(true))
            glyph.gameObject.SetActive(false);

        foreach (var part in new[] { button.inactiveSprites, button.activeSprites, button.selectedSprites })
        {
            if (part == null) continue;
            var renderer = part.GetComponent<SpriteRenderer>();
            if (renderer != null) renderer.color = color;
        }

        var label = button.buttonText != null ? button.buttonText : button.GetComponentInChildren<TextMeshPro>(true);
        if (label != null)
        {
            Visuals.Untranslate(label);
            label.text = text;
            label.color = Color.white;
            label.enableWordWrapping = false;
        }
        button.activeTextColor = Color.white;
        button.inactiveTextColor = Color.white;

        button.OnClick = new Button.ButtonClickedEvent();
        button.OnClick.AddListener((Action)(() => Guard.Run(name, onClick)));
        button.SetButtonEnableState(true);
        return button;
    }

    public static void ForceStart()
    {
        var manager = owner;
        if (manager == null || !Net.IsHost || PlayerControl.LocalPlayer == null) return;
        if (manager.startState == GameStartManager.StartingStates.Starting) return;

        if (manager.GameSizePopup != null) manager.GameSizePopup.SetActive(false);
        AmongUsClient.Instance.KickNotJoinedPlayers();
        Practice.Sync();
        manager.startState = GameStartManager.StartingStates.Countdown;
        manager.countDownTimer = 0f;
        manager.FinallyBegin();
    }

    public static void Stop()
    {
        var manager = owner;
        if (manager == null || !Net.IsHost) return;
        Qol.CancelAuto();
        if (manager.startState != GameStartManager.StartingStates.Countdown) return;
        manager.ResetStartState();
        if (manager.gameStartSound != null && SoundManager.Instance != null) SoundManager.Instance.StopSound(manager.gameStartSound);
        if (manager.StartButton != null) manager.StartButton.gameObject.SetActive(true);
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
internal static class StartButtonsPatch
{
    private static float nextError;

    public static void Postfix(GameStartManager __instance)
    {
        try { StartButtons.Update(__instance); }
        catch (Exception ex)
        {
            if (Time.time < nextError) return;
            nextError = Time.time + 5f;
            Plugin.Error("StartButtons", ex);
        }
    }
}
