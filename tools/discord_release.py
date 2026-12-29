"""Posts a new release to Discord and pings the server.

Reads DISCORD_RELEASE_WEBHOOK and the optional DISCORD_PING_ROLE_ID from the environment.
"""

import json
import os
import re
import sys
import urllib.error
import urllib.request as web

REPO = os.environ.get("GITHUB_REPOSITORY", "thisguyyou1-cmyk/TheCostomeRoles")


def notes_for(version, path="CHANGELOG.md"):
    with open(path, encoding="utf-8") as f:
        text = f.read()
    match = re.search(rf"^## {re.escape(version)}\s*$(.*?)(?=^## |\Z)", text, flags=re.M | re.S)
    return match.group(1).strip() if match else ""


def payload(version, notes, role_id=""):
    url = f"https://github.com/{REPO}/releases/tag/v{version}"
    if len(notes) > 3500:
        notes = notes[:3500].rsplit("\n", 1)[0] + f"\n\n[Read the rest]({url})"
    if role_id.isdigit():
        ping, mentions = f"<@&{role_id}>", {"roles": [role_id]}
    else:
        ping, mentions = "@everyone", {"parse": ["everyone"]}
    return {
        "username": "The Custom Roles",
        "content": f"{ping} **The Custom Roles {version}** is out now! {url}",
        "allowed_mentions": mentions,
        "embeds": [{
            "title": f"Version {version}",
            "url": url,
            "description": (notes or "A new version is ready.") + f"\n\n[Download it here]({url})",
            "color": 0xFFD54A,
            "footer": {"text": "The Custom Roles"},
        }],
    }


def main():
    version = sys.argv[1]
    hook = os.environ.get("DISCORD_RELEASE_WEBHOOK", "").strip()
    if not hook:
        print("::warning::DISCORD_RELEASE_WEBHOOK is not set, so Discord was not notified about this release.")
        return
    body = payload(version, notes_for(version), os.environ.get("DISCORD_PING_ROLE_ID", "").strip())
    req = web.Request(hook, data=json.dumps(body).encode(), method="POST", headers={
        "Content-Type": "application/json",
        "User-Agent": f"TheCustomRoles (https://github.com/{REPO}, {version})",
    })
    try:
        with web.urlopen(req, timeout=30):
            print(f"Posted {version} to Discord.")
    except urllib.error.HTTPError as err:
        print(f"::warning::Discord rejected the release post ({err.code}).")
    except urllib.error.URLError:
        print("::warning::Could not reach Discord to post this release.")


if __name__ == "__main__":
    main()
