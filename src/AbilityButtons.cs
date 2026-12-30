using HarmonyLib;
using MiraAPI.Utilities;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TheCustomRoles;

internal static class AbilityButtons
{
    private sealed class Ability
    {
        public string Label = "";
        public bool NeedsTarget = true;
        public Func<PlayerControl, PlayerState, PlayerControl?, string> Use = null!;
        public Func<PlayerState, int> Uses = _ => -1;
    }

    private static AbilityButton? button;
    private static Sprite? killSprite;
    private static float readyAt;
    private static PlayerControl? target;
    private const float Cooldown = 10f;

    private static readonly Dictionary<CustomRole, Ability> Abilities = new()
    {
        [CustomRole.Medic] = new()
        {
            Label = "SHIELD",
            Uses = s => s.Uses,
            Use = (me, s, t) =>
            {
                if (!Game.Shielded.Add(t!.PlayerId)) return $"{Net.Name(t)} already has a shield";
                s.Uses--;
                if (Game.Opt(CustomRole.Medic, "notify").On) Game.Notify(t, "A Medic shielded you");
                return $"Shielded {Net.Name(t)}";
            },
        },
        [CustomRole.Bodyguard] = new()
        {
            Label = "GUARD",
            Use = (me, s, t) =>
            {
                Game.Guarding[me.PlayerId] = t!.PlayerId;
                if (Game.Opt(CustomRole.Bodyguard, "notify").On) Game.Notify(t, "A Bodyguard is protecting you");
                return $"Guarding {Net.Name(t)}";
            },
        },
        [CustomRole.Oracle] = new()
        {
            Label = "REVEAL",
            Uses = s => s.Uses,
            Use = (me, s, t) => { s.Uses--; return $"{Net.Name(t!)} is {RoleCatalog.TeamName(Game.Team(t!.PlayerId))}"; },
        },
        [CustomRole.Inspector] = new()
        {
            Label = "CHECK",
            Uses = s => s.RoundUses,
            Use = (me, s, t) =>
            {
                s.RoundUses--;
                var killed = (Game.Opt(CustomRole.Inspector, "wholeGame").On ? Game.KilledThisGame : Game.KilledThisRound).Contains(t!.PlayerId);
                return $"{Net.Name(t)} {(killed ? "has" : "has not")} killed";
            },
        },
        [CustomRole.Consigliere] = new()
        {
            Label = "CHECK",
            Uses = s => s.RoundUses,
            Use = (me, s, t) => { s.RoundUses--; return $"{Net.Name(t!)} is the {RoleCatalog.NameOf(Game.Role(t!))}"; },
        },
        [CustomRole.Bloodhound] = new()
        {
            Label = "TRACK",
            Uses = s => s.RoundUses,
            Use = (me, s, t) =>
            {
                s.RoundUses--;
                var rooms = Game.State(t!.PlayerId)?.Rooms ?? new List<string>();
                var shown = rooms.Skip(Math.Max(0, rooms.Count - Game.Opt(CustomRole.Bloodhound, "rooms").Int)).ToList();
                return shown.Count == 0 ? "No trail found" : $"{Net.Name(t)}: {string.Join(", ", shown)}";
            },
        },
        [CustomRole.Lookout] = new()
        {
            Label = "WATCH",
            NeedsTarget = false,
            Use = (me, s, t) => s.Nearby.Count == 0 ? "Nobody came near you" : "Near you: " + string.Join(", ", s.Nearby.Select(Net.Name)),
        },
        [CustomRole.Arsonist] = new()
        {
            Label = "DOUSE",
            Uses = s => s.RoundUses,
            Use = (me, s, t) =>
            {
                var left = Net.AlivePlayers().Count(p => p.PlayerId != me.PlayerId && !s.Marks.Contains(p.PlayerId));
                if (left == 0) { Game.EndSolo(me); return "Ignited!"; }
                if (s.Marks.Contains(t!.PlayerId)) return $"{Net.Name(t)} is already doused";
                s.RoundUses--;
                s.Marks.Add(t.PlayerId);
                return $"Doused {Net.Name(t)}. {left - 1} left";
            },
        },
        [CustomRole.Analyst] = new()
        {
            Label = "ANALYZE",
            NeedsTarget = false,
            Use = (me, s, t) => Game.DeathsThisRound.Count == 0 ? "Nobody died this round"
                : Game.Opt(CustomRole.Analyst, "rooms").On ? string.Join(", ", Game.DeathsThisRound)
                : $"{Game.DeathsThisRound.Count} died this round",
        },
    };

    public static bool Is(AbilityButton candidate) => button != null && candidate == button;

    public static void Clear()
    {
        if (button != null) Object.Destroy(button.gameObject);
        button = null;
        target = null;
    }

    public static void Update(HudManager hud)
    {
        var me = PlayerControl.LocalPlayer;
        var state = me != null ? Game.State(me.PlayerId) : null;
        Ability? ability = null;
        var show = Plugin.CustomButtons.Value && Guard.Live && Game.Started && Modes.IsClassic
            && Net.Alive(me) && state != null && Abilities.TryGetValue(state.Role, out ability)
            && !Game.InMeeting && !Game.AfterMeeting && MeetingHud.Instance == null && ExileController.Instance == null
            && hud.ReportButton != null && hud.ReportButton.gameObject.activeInHierarchy;

        if (!show || ability == null || state == null || me == null)
        {
            if (button != null && button.gameObject.activeSelf) button.ToggleVisible(false);
            return;
        }

        if (button == null) Create(hud);
        if (button == null) return;
        if (!button.gameObject.activeSelf) button.ToggleVisible(true);

        var color = RoleCatalog.ColorOf(state.Role);
        var label = ability.Label;
        var ignite = state.Role == CustomRole.Arsonist && Net.AlivePlayers().All(p => p.PlayerId == me.PlayerId || state.Marks.Contains(p.PlayerId));
        if (ignite) label = "IGNITE";
        if (button.buttonLabelText != null)
        {
            if (button.buttonLabelText.text != label) button.buttonLabelText.text = label;
        }
        var art = ButtonIcons.Ability(state.Role, ignite);
        if (art != null && button.graphic != null && button.graphic.sprite != art)
        {
            button.graphic.sprite = art;
            button.graphic.SetCooldownNormalizedUvs();
        }

        var uses = label == "IGNITE" ? -1 : ability.Uses(state);
        if (uses >= 0) button.SetUsesRemaining(uses);
        else button.SetInfiniteUses();

        target = ability.NeedsTarget ? Nearest(me) : null;
        var remaining = Mathf.Max(0f, readyAt - Time.time);
        button.SetCooldownFormat(remaining, Cooldown, remaining < 10f ? "0.0" : "0");
        var usable = remaining <= 0f && uses != 0 && (!ability.NeedsTarget || target != null || label == "IGNITE") && me.CanMove;
        if (usable)
        {
            button.SetEnabled();
            if (button.graphic != null) button.graphic.color = Color.white;
            if (button.buttonLabelText != null) button.buttonLabelText.color = color;
        }
        else button.SetDisabled();

        if (usable && Hotkeys.Pressed(Hotkeys.Ability)) Click();
    }

    private static PlayerControl? Nearest(PlayerControl me) =>
        Helpers.GetClosestPlayers(me, 2.5f, false).FirstOrDefault(p => Net.Alive(p) && !p.inVent && !p.inMovingPlat);

    private static void Click()
    {
        var me = PlayerControl.LocalPlayer;
        if (!Guard.Live || !Net.Alive(me) || Time.time < readyAt || !me.CanMove || Game.InMeeting) return;
        var state = Game.State(me.PlayerId);
        if (state == null || !Abilities.TryGetValue(state.Role, out var ability)) return;
        var ignite = state.Role == CustomRole.Arsonist && Net.AlivePlayers().All(p => p.PlayerId == me.PlayerId || state.Marks.Contains(p.PlayerId));
        if (!ignite && ability.Uses(state) == 0) return;
        var chosen = ability.NeedsTarget ? Nearest(me) : null;
        if (ability.NeedsTarget && chosen == null && !ignite) return;
        var result = ability.Use(me, state, chosen);
        readyAt = Time.time + Cooldown;
        if (!Guard.Live) return;
        Game.Notify(me, result, 5f);
        Game.RefreshNames();
    }

    private static void Create(HudManager hud)
    {
        var source = hud.AbilityButton;
        if (source == null) return;
        button = Object.Instantiate(source, source.transform.parent);
        button.name = "CustomRolesAbility";
        if (button.glyph != null) button.glyph.gameObject.SetActive(false);
        if (button.commsDown != null) button.commsDown.SetActive(false);
        var art = ButtonIcons.Ability(Game.Role(PlayerControl.LocalPlayer), false);
        if (art != null) button.graphic.sprite = art;
        button.graphic.SetCooldownNormalizedUvs();
        var passive = button.GetComponent<PassiveButton>();
        passive.OnClick = new Button.ButtonClickedEvent();
        passive.OnClick.AddListener((Action)(() => Guard.Run("AbilityButton", Click)));
        button.ToggleVisible(true);
        readyAt = Time.time + 5f;
    }

    public static void StyleKillButton(HudManager hud)
    {
        var kill = hud.KillButton;
        var me = PlayerControl.LocalPlayer;
        if (kill == null || me == null || kill.buttonLabelText == null) return;
        if (!Plugin.CustomButtons.Value || !Guard.Live || !Game.Started || !Net.Alive(me) || !Game.CanKill(me))
        {
            RestoreKill(kill);
            return;
        }
        var role = Game.Role(me);
        var label = !Modes.IsClassic ? (Modes.Current == Mode.Infection ? "INFECT" : "KILL") : role switch
        {
            CustomRole.Sheriff => "SHOOT",
            CustomRole.Vigilante => "FIRE",
            CustomRole.Sprinter => "STRIKE",
            CustomRole.Bounty => "HUNT",
            CustomRole.Vampire => "BITE",
            CustomRole.Bomber => "BLAST",
            CustomRole.Cleaner => "CLEAN",
            CustomRole.Janitor => "HIDE",
            CustomRole.Warper => "WARP",
            CustomRole.Miner => "MINE",
            _ => "KILL",
        };
        if (kill.buttonLabelText.text != label) kill.buttonLabelText.text = label;
        var color = Modes.IsClassic ? RoleCatalog.ColorOf(role) : Modes.Color(Modes.Current);
        if (kill.buttonLabelText.color != color) kill.buttonLabelText.color = color;
        var art = ButtonIcons.Kill(role, Modes.IsClassic);
        if (art != null && kill.graphic != null && kill.graphic.sprite != art)
        {
            if (killSprite == null) killSprite = kill.graphic.sprite;
            kill.ChangeGraphic(art);
        }
        if (kill.graphic != null) kill.graphic.color = Color.white;
    }

    private static void RestoreKill(KillButton kill)
    {
        if (killSprite == null || kill.graphic == null || kill.graphic.sprite == killSprite) return;
        kill.ChangeGraphic(killSprite);
        killSprite = null;
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
internal static class AbilityButtonsPatch
{
    private static float nextError;

    public static void Postfix(HudManager __instance)
    {
        try
        {
            AbilityButtons.Update(__instance);
            AbilityButtons.StyleKillButton(__instance);
        }
        catch (Exception ex)
        {
            if (Time.time < nextError) return;
            nextError = Time.time + 5f;
            Plugin.Error("AbilityButtons", ex);
        }
    }
}

[HarmonyPatch(typeof(AbilityButton), nameof(AbilityButton.Update))]
internal static class AbilityButtonUpdatePatch
{
    public static bool Prefix(AbilityButton __instance) => !AbilityButtons.Is(__instance);
}

[HarmonyPatch(typeof(AbilityButton), nameof(AbilityButton.DoClick))]
internal static class AbilityButtonClickPatch
{
    public static bool Prefix(AbilityButton __instance) => !AbilityButtons.Is(__instance);
}
