"""Sets up The Custom Roles Discord server with a bot.

Run:      python setup_server.py
Preview:  python setup_server.py --preview
"""

import json
import os
import re
import sys
import time
import urllib.error
import urllib.request as web

API = "https://discord.com/api/v10"
REPO = "thisguyyou1-cmyk/TheCostomeRoles"
GITHUB = f"https://github.com/{REPO}"
RELEASES = f"{GITHUB}/releases"
LATEST = f"{RELEASES}/latest"
ISSUES = f"{GITHUB}/issues"
RAW = f"https://raw.githubusercontent.com/{REPO}/main"
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

GOLD, CREW, IMP, NEUT, GREEN, BLUE = 0xFFD54A, 0x8CFFFF, 0xFF1919, 0xFFAB1B, 0x3FBF9F, 0x4D8CD9

VIEW = 1 << 10
SEND = 1 << 11
MANAGE_MESSAGES = 1 << 13
KICK = 1 << 1
BAN = 1 << 2
ADMIN = 1 << 3
TIMEOUT = 1 << 40
MUTE = 1 << 22
MOVE = 1 << 24
THREADS = (1 << 35) | (1 << 36) | (1 << 38)
TEXT, VOICE, CATEGORY = 0, 2, 4

ROLES = [
    ("Owner", GOLD, ADMIN, True),
    ("Admin", 0xE74C3C, ADMIN, True),
    ("Moderator", BLUE, KICK | BAN | MANAGE_MESSAGES | TIMEOUT | MUTE | MOVE, True),
    ("Helper", GREEN, MANAGE_MESSAGES, True),
    ("Host", NEUT, 0, True),
    ("Player", CREW, 0, False),
    ("Update Pings", 0x9B59B6, 0, False),
    ("Game Pings", 0x2ECC71, 0, False),
]
STAFF = ("Owner", "Admin", "Moderator")


def read_repo(name):
    path = os.path.join(ROOT, name)
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            return f.read()
    req = web.Request(f"{RAW}/{name}")
    with web.urlopen(req, timeout=20) as res:
        return res.read().decode("utf-8")


def embed(title, description="", color=GOLD, fields=None, url=None):
    data = {"title": title, "description": description, "color": color}
    if fields:
        data["fields"] = [{"name": n, "value": v, "inline": False} for n, v in fields]
    if url:
        data["url"] = url
    data["footer"] = {"text": "The Custom Roles"}
    return data


def role_sections():
    text = read_repo("ROLES.md")
    sections = []
    for block in re.split(r"^## ", text, flags=re.M)[1:]:
        lines = block.strip().splitlines()
        title = lines[0].strip()
        intro = next((l for l in lines[1:] if l.strip() and not l.startswith("|")), "")
        rows = []
        for line in lines:
            cells = [c.strip() for c in line.strip().strip("|").split("|")]
            if line.startswith("|") and len(cells) == 2 and cells[0] not in ("Role", "---"):
                rows.append(f"**{cells[0]}**: {cells[1]}")
        sections.append((title, intro, rows))
    return sections


def latest_notes():
    text = read_repo("CHANGELOG.md")
    parts = re.split(r"^## ", text, flags=re.M)
    if len(parts) < 2:
        return "Latest update", f"See {RELEASES}"
    version, _, body = parts[1].partition("\n")
    body = body.strip()
    if len(body) > 3800:
        body = body[:3800].rsplit("\n", 1)[0] + f"\n\n[Read the rest]({GITHUB}/blob/main/CHANGELOG.md)"
    return f"Version {version.strip()}", body


def layout():
    version, notes = latest_notes()
    role_channels = []
    colors = {"Crewmate roles": CREW, "Impostor roles": IMP, "Neutral roles": NEUT}
    for title, intro, rows in role_sections():
        name = title.lower().replace(" ", "-")
        role_channels.append({
            "name": name, "mode": "read", "topic": f"All {title.lower()} in The Custom Roles.",
            "posts": [embed(title, intro + "\n\n" + "\n".join(rows), colors.get(title, GOLD), url=f"{GITHUB}/blob/main/ROLES.md")],
        })

    return [
        ("START HERE", [
            {"name": "welcome", "mode": "read", "topic": "Welcome to The Custom Roles!", "posts": [embed(
                "Welcome to The Custom Roles!",
                "The Custom Roles is a free, open-source Among Us mod with 37 new roles and several game modes.\n\n"
                "**Only the lobby host installs it.** Everyone else joins from a normal copy of Among Us.",
                fields=[
                    ("Get started", "1. Read {rules}.\n2. Grab the mod in {download}.\n3. Follow {install-guide}.\n4. Find a game in {looking-for-game}."),
                    ("GitHub", GITHUB),
                ])]},
            {"name": "rules", "mode": "read", "topic": "Read these before chatting.", "posts": [embed(
                "Server rules",
                "\n".join([
                    "1. Be respectful. No harassment, hate speech, or bullying.",
                    "2. No spamming, flooding, or mass pinging.",
                    "3. No NSFW or disturbing content.",
                    "4. No advertising other servers or products without staff permission.",
                    "5. Keep personal information private, yours and everyone else's.",
                    "6. Use the right channel for each topic.",
                    "7. Tell players when they are joining a modded lobby.",
                    "8. Do not use the mod to cheat in other people's lobbies or to harass players.",
                    "9. Only share official download links. Fake downloads can contain malware.",
                    "10. Follow Discord's Terms of Service and listen to staff.",
                    "",
                    "Breaking the rules can lead to a warning, timeout, kick, or ban.",
                ]), IMP, fields=[("Among Us mod policy", "https://www.innersloth.com/among-us-mod-policy/")])]},
            {"name": "announcements", "mode": "read", "topic": "News from the team."},
        ]),
        ("THE MOD", [
            {"name": "download", "mode": "read", "topic": "Official downloads and GitHub.", "posts": [embed(
                "Download The Custom Roles",
                f"**[Latest release]({LATEST})**\n**[GitHub repository]({GITHUB})**\n**[All releases]({RELEASES})**",
                GREEN, url=LATEST, fields=[
                    ("First time installing", "Download `TheCustomRoles-BepInEx-win-x64.zip`."),
                    ("Updating", "Download `TheCustomRoles.dll` and replace `BepInEx/plugins/TheCustomRoles.dll`. "
                                 "`MiraAPI.dll` and `Reactor.dll` also need to be in that folder."),
                    ("Supported", "Windows PC, 64-bit Among Us on Steam, Epic Games, and the Microsoft Store."),
                    ("Stay safe", "Only download the mod from the GitHub link above."),
                ])]},
            {"name": "install-guide", "mode": "read", "topic": "How to install and uninstall the mod.", "posts": [
                embed("How to install", "\n".join([
                    "1. Close Among Us.",
                    f"2. Download `TheCustomRoles-BepInEx-win-x64.zip` from the [latest release]({LATEST}).",
                    "3. Open the folder that contains `Among Us.exe`.",
                    "4. Extract everything from the zip into that folder.",
                    "5. Start Among Us from Steam or the Epic Games Launcher. The first launch can take a minute.",
                    "6. Check that **The Custom Roles** appears next to the version number.",
                ]), BLUE, fields=[
                    ("Steam", "Right-click Among Us, then Manage > Browse local files."),
                    ("Epic Games", "Library > three dots next to Among Us > Manage > folder icon."),
                ]),
                embed("How to uninstall", "Delete `TheCustomRoles.dll`, `MiraAPI.dll`, and `Reactor.dll` from `BepInEx/plugins`.\n\n"
                      "To remove BepInEx completely, also delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, "
                      "`changelog.txt`, `THIRD_PARTY.md`, and the `licenses`, `BepInEx`, and `dotnet` folders.", BLUE),
            ]},
            {"name": "updates", "mode": "read", "topic": "Patch notes for new versions.",
             "posts": [embed(version, notes, GOLD, url=LATEST)]},
            {"name": "how-to-play", "mode": "read", "topic": "Hosting, commands, and hotkeys.", "posts": [
                embed("Hosting a game", "\n".join([
                    "1. Create a lobby and open the game settings.",
                    "2. Click **Modded Roles** on the left.",
                    "3. Use the CREW, IMP, and NEUT tabs to pick roles.",
                    "4. Use MOD for general settings and MODE for game modes and maps.",
                    "5. Click Start, or use **Force Start** to begin right away.",
                ]), fields=[("Mod settings", "Open the Among Us settings and click **The Custom Roles** tab on the right.")]),
                embed("Commands", "Start commands with `/cmd` so other players can't see them.\n\n"
                      "`/cmd help` lists the commands\n`/cmd myrole` shows your role\n`/cmd roles` lists enabled roles\n"
                      "`/cmd RoleName` explains a role\n`/cmd last` shows the last game\n`/cmd mode` shows the game mode\n"
                      "`/cmd alive` shows how many players are alive\n`/cmd id` lists player numbers\n"
                      "`/invite` copies a lobby invite (host)\n`/end` ends the game (host)", BLUE),
                embed("Host hotkeys", "`F` use your role ability\n`H` show your role\n`F7` copy a lobby invite\n"
                      "`F8` open the practice computer\n`F9` toggle the host banner\n\nChange them in Remap Controls.", GREEN),
            ]},
            {"name": "game-modes", "mode": "read", "topic": "Game modes and maps.", "posts": [embed(
                "Game modes", "Pick a mode in the MODE tab or type `/mode Name` as the host.", fields=[
                    ("Classic", "Custom roles with Crewmates, Impostors, and Neutrals."),
                    ("Free For All", "Everyone has a kill button. The last player alive wins."),
                    ("Task Race", "Nobody can kill. The first player to finish all tasks wins."),
                    ("Infection", "The infected turn crewmates into more infected. Crewmates win by finishing all tasks."),
                    ("Chaos", "Classic roles with random roles for everyone and wild settings."),
                    ("Maps", "Keep the lobby map, pick a random map, rotate maps, or play the hidden Dleks map."),
                    ("Bigger lobbies", "Up to 100 players in local games or on the Modded NA, EU, and Asia servers."),
                ])]},
        ]),
        ("ROLES", role_channels),
        ("COMMUNITY", [
            {"name": "general", "mode": "chat", "topic": "Chat about anything Among Us."},
            {"name": "looking-for-game", "mode": "chat", "slow": 30, "topic": "Post your lobby code, server, and game mode.",
             "posts": [embed("Find a game", "Hosts: post your lobby code, server region, and game mode.\n"
                             "Use the **COPY INVITE** button in the lobby to copy everything at once.\n\n"
                             "Players: join from Play > Online > Enter Code. No mod needed!", GREEN)]},
            {"name": "clips-and-screenshots", "mode": "chat", "slow": 10, "topic": "Share your best moments."},
            {"name": "suggestions", "mode": "chat", "slow": 60, "topic": "Ideas for new roles and features.",
             "posts": [embed("Suggestions", f"Share your ideas here or open one on [GitHub]({ISSUES}/new?template=feature_request.md).")]},
        ]),
        ("SUPPORT", [
            {"name": "faq", "mode": "read", "topic": "Common questions.", "posts": [embed("Frequently asked questions", fields=[
                ("Do my friends need the mod?", "No. Only the host installs it."),
                ("The mod doesn't show up", "Make sure `winhttp.dll` and the `BepInEx` folder are next to `Among Us.exe`."),
                ("Epic account error", "Start Among Us from the Epic Games Launcher."),
                ("Why isn't anyone joining my public lobby?", "Among Us hides modded lobbies from Find Game. Share your code in {looking-for-game}."),
                ("Can I play with bots?", "Yes, in a local game from Play > Local."),
                ("Can't create a lobby after uninstalling", "Install the latest version and open Create Game once, or delete `settings.amogus` "
                 "in `%USERPROFILE%\\AppData\\LocalLow\\Innersloth\\Among Us`."),
            ])]},
            {"name": "help", "mode": "chat", "slow": 15, "topic": "Ask for help installing or playing."},
            {"name": "bug-reports", "mode": "chat", "slow": 60, "topic": "Report bugs with your log file.",
             "posts": [embed("Reporting a bug", "Tell us what you did, what you expected, and what happened. "
                             "Attach `BepInEx/LogOutput.log` if you can.\n\n"
                             f"You can also [report it on GitHub]({ISSUES}/new?template=bug_report.md).", IMP)]},
        ]),
        ("VOICE", [
            {"name": "Lobby 1", "type": VOICE, "mode": "chat"},
            {"name": "Lobby 2", "type": VOICE, "mode": "chat"},
            {"name": "Lobby 3", "type": VOICE, "mode": "chat"},
            {"name": "Chill", "type": VOICE, "mode": "chat"},
        ]),
        ("STAFF", [
            {"name": "staff-chat", "mode": "staff", "topic": "Private staff chat."},
            {"name": "mod-logs", "mode": "staff", "topic": "Moderation notes."},
            {"name": "Staff Room", "type": VOICE, "mode": "staff"},
        ]),
    ]


class Discord:
    def __init__(self, token):
        self.token = token

    def call(self, method, path, body=None):
        data = json.dumps(body).encode() if body is not None else None
        while True:
            req = web.Request(API + path, data=data, method=method, headers={
                "Authorization": f"Bot {self.token}",
                "Content-Type": "application/json",
                "User-Agent": f"DiscordBot ({GITHUB}, 1.0)",
            })
            try:
                with web.urlopen(req, timeout=30) as res:
                    raw = res.read()
                    return json.loads(raw) if raw else None
            except urllib.error.HTTPError as err:
                text = err.read().decode("utf-8", "replace")
                if err.code == 429:
                    time.sleep(float(json.loads(text).get("retry_after", 1)) + 0.2)
                    continue
                raise RuntimeError(f"{method} {path} failed ({err.code}): {text}") from None


def overwrites(guild, roles, mode):
    if mode == "read":
        out = [{"id": guild, "type": 0, "allow": "0", "deny": str(SEND | THREADS)}]
        out += [{"id": roles[r], "type": 0, "allow": str(SEND), "deny": "0"} for r in ("Owner", "Admin")]
        return out
    if mode == "staff":
        out = [{"id": guild, "type": 0, "allow": "0", "deny": str(VIEW)}]
        out += [{"id": roles[r], "type": 0, "allow": str(VIEW | SEND), "deny": "0"} for r in STAFF + ("Helper",)]
        return out
    return []


def setup(api, guild, plan, clear):
    existing = api.call("GET", f"/guilds/{guild}/channels")
    if clear:
        for ch in existing:
            api.call("DELETE", f"/channels/{ch['id']}")
            print(f"Removed {ch['name']}")
        existing = []

    roles = {r["name"]: r["id"] for r in api.call("GET", f"/guilds/{guild}/roles")}
    for name, color, perms, hoist in ROLES:
        if name in roles:
            continue
        role = api.call("POST", f"/guilds/{guild}/roles", {
            "name": name, "color": color, "permissions": str(perms), "hoist": hoist,
            "mentionable": name.endswith("Pings"),
        })
        roles[name] = role["id"]
        print(f"Created role {name}")

    by_name = {(c["name"], c["type"]): c for c in existing}
    made = {}
    pending = []
    for category, channels in plan:
        cat = by_name.get((category, CATEGORY))
        if cat is None:
            mode = "staff" if category == "STAFF" else "chat"
            cat = api.call("POST", f"/guilds/{guild}/channels", {
                "name": category, "type": CATEGORY, "permission_overwrites": overwrites(guild, roles, mode)})
            print(f"Created category {category}")
        for ch in channels:
            kind = ch.get("type", TEXT)
            if (ch["name"], kind) in by_name:
                made[ch["name"]] = by_name[(ch["name"], kind)]["id"]
                print(f"Skipped existing {ch['name']}")
                continue
            body = {"name": ch["name"], "type": kind, "parent_id": cat["id"],
                    "permission_overwrites": overwrites(guild, roles, ch["mode"])}
            if kind == TEXT:
                body["topic"] = ch.get("topic", "")
                body["rate_limit_per_user"] = ch.get("slow", 0)
            created = api.call("POST", f"/guilds/{guild}/channels", body)
            made[ch["name"]] = created["id"]
            pending.append((created["id"], ch.get("posts", [])))
            print(f"Created {ch['name']}")

    for channel_id, posts in pending:
        for post in posts:
            text = json.dumps(post)
            for name, cid in made.items():
                text = text.replace("{" + name + "}", f"<#{cid}>")
            api.call("POST", f"/channels/{channel_id}/messages", {"embeds": [json.loads(text)], "allowed_mentions": {"parse": []}})

    api.call("PATCH", f"/guilds/{guild}", {"system_channel_id": made["general"]})
    return made


def preview(plan):
    print("Roles: " + ", ".join(r[0] for r in ROLES))
    for category, channels in plan:
        print(f"\n{category}")
        for ch in channels:
            print(f"  {'(voice) ' if ch.get('type') == VOICE else '#'}{ch['name']} [{ch['mode']}]")
            for post in ch.get("posts", []):
                size = len(post["title"]) + len(post["description"]) + sum(len(f["name"]) + len(f["value"]) for f in post.get("fields", []))
                assert size <= 6000 and len(post["description"]) <= 4096, post["title"]
                assert all(len(f["value"]) <= 1024 for f in post.get("fields", [])), post["title"]
                print(f"      - {post['title']}")


def ask_token():
    print("Paste your bot token with Ctrl+V or a right-click, then press Enter.")
    while True:
        token = input("Bot token: ")
        token = "".join(c for c in token if c.isprintable()).strip().strip('"').strip("'")
        if token.lower().startswith("bot "):
            token = token[4:].strip()
        if token:
            return token
        print("No token was entered. Copy the token again and paste it here.")


def main():
    plan = layout()
    if "--preview" in sys.argv:
        preview(plan)
        return
    token = os.environ.get("DISCORD_BOT_TOKEN") or ask_token()
    api = Discord(token)
    try:
        me = api.call("GET", "/users/@me")
    except RuntimeError as error:
        if "(401)" in str(error):
            raise RuntimeError("Discord rejected that token. In the Developer Portal, open Bot, click Reset Token, and copy the new token.") from None
        raise
    guilds = api.call("GET", "/users/@me/guilds")
    if not guilds:
        print(f"The bot isn't in any server yet. Open this link to invite it:\n"
              f"https://discord.com/oauth2/authorize?client_id={me['id']}&scope=bot&permissions=8")
        return
    for i, g in enumerate(guilds, 1):
        print(f"{i}. {g['name']}")
    choice = 1 if len(guilds) == 1 else int(input("Pick a server number: "))
    guild = guilds[choice - 1]
    print(f"\nSetting up {guild['name']}.")
    clear = input("Delete all existing channels first? Type yes to delete, or press Enter to keep them: ").strip().lower() == "yes"
    if input("Continue? (y/n): ").strip().lower() != "y":
        return
    setup(api, guild["id"], plan, clear)
    print("\nDone! Give yourself the Owner role in Server Settings > Members.")


if __name__ == "__main__":
    try:
        main()
    except RuntimeError as error:
        print(error)
        sys.exit(1)
