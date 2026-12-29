# Discord server setup

`setup_server.py` uses a Discord bot to set up The Custom Roles server: roles, channels, rules, download links, install guide, patch notes, role lists, and an FAQ.

## 1. Create the server and the bot

1. In Discord, create a new empty server.
2. Open the [Discord Developer Portal](https://discord.com/developers/applications) and click **New Application**.
3. Open the **Bot** page and click **Reset Token**. Copy the token and keep it private.

## 2. Run the script

You need [Python 3.8 or newer](https://www.python.org/downloads/).

```bash
python setup_server.py
```

On Windows you can also double-click `setup_server.bat`.

Paste the bot token when asked. If the bot isn't in a server yet, the script prints an invite link. Open it, add the bot to your server, and run the script again.

## 3. Finish up

Give yourself the **Owner** role in **Server Settings > Members**. After setup, the bot doesn't need to stay online.

To see what will be created without connecting to Discord, run `python setup_server.py --preview`.

## Release announcements

Every new GitHub release can be posted to Discord with an **@everyone** ping and the patch notes.

1. In Discord, open **Server Settings > Integrations > Webhooks** and click **New Webhook**.
2. Pick the **updates** channel and click **Copy Webhook URL**.
3. On GitHub, open the repository's **Settings > Secrets and variables > Actions** and click **New repository secret**.
4. Name it `DISCORD_RELEASE_WEBHOOK`, paste the webhook URL, and save.

Keep the webhook URL private. To ping only one role, such as **Update Pings**, add a repository variable named `DISCORD_PING_ROLE_ID` with that role's ID.
