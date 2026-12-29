# The Custom Roles

The Custom Roles is a free, open-source mod for Among Us that adds 37 new roles and several game modes. Only the lobby host installs it. Everyone else joins from a normal copy of Among Us.

**[Download the latest release](../../releases/latest)**

<!-- PATCHNOTES -->
## What's new in 1.6.8

### New
- Added a **Lobby size** setting that lets you raise the player limit up to 100. It works in local games and on the new **Modded** servers (MNA, MEU, and MAS).
- In bigger lobbies, scroll or use the arrow keys to flip through pages in meetings, vitals, and the shapeshifter menu.
- Bigger lobbies hand out more copies of each role, and you can now have up to 20 neutrals and 99 practice bots.

### Improved
- The full install pack now starts faster and no longer opens the black console window.
- On Epic Games, the mod warns you if Among Us was started outside the Epic Games Launcher or if it can't save settings in the game folder.
- The mod does less work every frame and sends fewer name updates.

### Fixed
- Role names and private messages now reach other players in local games.

See [CHANGELOG.md](CHANGELOG.md) for older updates.
<!-- /PATCHNOTES -->

## What you should know

- Only the host needs the mod. Players who join your lobby do not install anything.
- The mod is made for the Windows PC version of Among Us (64-bit) on Steam, Epic Games, and the Microsoft Store.
- Each player sees their own role above their name. Impostors also see their teammates' roles, and dead players see everyone's roles.
- Players are told in the lobby that they are in a modded game.
- Regular Among Us roles are turned off by default when you create a lobby. You can turn them back on in the normal Roles tab.
- Players without the mod still see the regular Crewmate or Impostor opening screen. Their modded role appears above their head once the round starts.
- The Among Us home screen has a New Year's background. You can turn it off in the MOD settings tab.

## Install

1. Close Among Us.
2. Open the [latest release](../../releases/latest) and download `TheCustomRoles-BepInEx-win-x64.zip`.
3. Find your Among Us folder, the one that contains `Among Us.exe`. On Steam, right-click Among Us, then choose **Manage** and **Browse local files**. On Epic Games, open your Library, click the three dots next to Among Us, choose **Manage**, and click the folder icon.
4. Extract everything from the zip into that folder. `winhttp.dll`, `doorstop_config.ini`, and the `BepInEx` folder should sit next to `Among Us.exe`.
5. Start Among Us from Steam or the Epic Games Launcher. The first launch can take a minute while BepInEx sets up.
6. Check that **The Custom Roles** appears next to the version number on the home screen.

### Epic Games tips

- Always start Among Us from the Epic Games Launcher. Opening `Among Us.exe` directly can stop your account from signing in.
- If the mod doesn't load or your settings don't save, install Among Us in a folder outside `C:\Program Files`, such as `C:\Games`.
- Close the Epic Games Launcher completely before you add or remove mod files.

### Update

Download `TheCustomRoles.dll` from the latest release and use it to replace `BepInEx/plugins/TheCustomRoles.dll`. Keep only one copy of the mod in that folder.

### Uninstall

Delete `BepInEx/plugins/TheCustomRoles.dll`. To remove BepInEx completely, also delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `changelog.txt`, `THIRD_PARTY.md`, and the `BepInEx` and `dotnet` folders.

### Can't create a lobby after uninstalling?

Older versions could save the hidden Dleks map into Among Us's settings. To fix it, install the latest version of the mod, start Among Us, and open **Play > Online > Create Game** once. Then you can uninstall again. You can also close Among Us and delete `settings.amogus` from `%USERPROFILE%\AppData\LocalLow\Innersloth\Among Us`, which resets your Among Us settings.

## Public lobbies

Among Us does not show modded lobbies in the normal **Find Game** list. To help people find your game, The Custom Roles lists your lobby on its own lobby board whenever the lobby is set to **Public**.

- Only the lobby code, server, player count, map, and game mode are shared. Your name is not shared.
- The board uses the public ntfy.sh message service.
- Players with the mod see a recommended lobby on the home screen and can join it with the **JOIN** button under **Play > Online**.
- Turn sharing off with **Share Public Lobby** in **Custom Roles Settings**.
- Click **COPY INVITE** above the Start button, or type `/invite`, to copy an invite for friends.
- To post public lobbies to your own Discord server, paste a Discord webhook URL into `DiscordWebhook` in `BepInEx/config/the.custom.roles.cfg`.

## Bigger lobbies

Official Among Us servers only allow 15 players. To play with more:

1. Open **Play > Online > Create Game** and change the server to **Modded NA (MNA)**, **Modded EU (MEU)**, or **Modded Asia (MAS)**.
2. Create the lobby, open **Modded Roles > MOD**, and raise **Lobby size**.
3. Leave and create a new lobby on the same Modded server. The new size is used from then on.

Local games from **Play > Local** use the new size right away.

Everyone who joins a Modded server needs that server added to their own Among Us. Players with this mod already have them. Other players can add them with a region installer such as [Impostor](https://impostor.github.io/Impostor/).

In meetings, vitals, and the shapeshifter menu, scroll or press the arrow keys to see the next page of players. Players without the mod won't get these pages.

## Settings

1. Host a lobby and open the game settings.
2. Click the **Modded Roles** button on the left side.
3. Use the **CREW**, **IMP**, and **NEUT** tabs to switch teams.
4. Set each role's count and chance with the plus and minus buttons.
5. Click the **>** button on a role to open that role's own options. Click the header at the top to go back.
6. The **MOD** tab holds general settings.
7. The **MODE** tab lets you pick a game mode and a map.

By default every player gets a modded role when one is available. Turn off **Give everyone a modded role when possible** to use only the spawn chances.

Settings are saved in `BepInEx/config/the.custom.roles.cfg`.

## Turn the mod on or off

Open the regular Among Us settings and click **Custom Roles Settings**. Use **Enable Mod** to turn the mod off or on. If you change it during a game, it switches once the game is over.

## Custom buttons

As the host, some roles get an ability button in the bottom right. Stand near another player and click it or press **F**. Other players still use the chat commands. You can turn these buttons off in **Custom Roles Settings**.

## Start buttons

Above the Start button in the lobby, **Force Start** begins the game immediately and **Stop** cancels the countdown.

## Practice bots

1. Create a local game from **Play > Local**. Practice features don't work in online lobbies.
2. Open **Modded Roles > MOD** and turn on **Spawn practice bots**.
3. Choose how many bots you want and how they vote.
4. To change and test roles during the game, also turn on **Practice computer**.
5. Start the game. With the practice computer on, use the computer on the map or press **F8**.

## Extra colors

The color picker includes Aqua, Navy, Wine, Olive, Hot Pink, Mango, Periwinkle, Highlighter, Peach, Indigo, Mint, Gold, and Lavender. Because Among Us only knows its own colors, you see the new color on your screen and other players see the closest normal color.

## Roles

There are 18 Crewmate roles, 8 Impostor roles, and 11 Neutral roles. See [ROLES.md](ROLES.md) for what each one does.

## Game modes and maps

Open the **MODE** tab in the Modded Roles menu, or type `/mode Name` in the lobby as the host.

| Mode | How to play |
| --- | --- |
| Classic | Custom roles with Crewmates, Impostors, and Neutrals |
| Free For All | Everyone has a kill button. The last player alive wins |
| Task Race | Nobody can kill. The first player to finish all tasks wins |
| Infection | The infected turn crewmates into more infected. Crewmates win by finishing all tasks |
| Chaos | Classic roles with random roles for everyone and wild settings |

The **Map** setting can keep the lobby map, pick a random map, rotate through every map, or load **Dleks**, the hidden flipped version of The Skeld. Your normal lobby settings come back after each game.

## Commands

Start commands with `/cmd` so other players cannot see them.

| Command | What it does |
| --- | --- |
| `/cmd help` | Lists the commands |
| `/cmd myrole` | Shows your own role in a private message |
| `/cmd roles` | Lists the modded roles that are turned on |
| `/cmd RoleName` | Explains what that role does, for example `/cmd jester` |
| `/cmd last` | Shows the last game's results |
| `/cmd mode` | Shows the game mode. The host can change it with `/mode Name` |
| `/invite` | The host copies a lobby invite |
| `/cmd id` | Lists player numbers, which you can use instead of names |

Role abilities are used during meetings. Your role description tells you which command to use.

## Rules

- Be respectful to other players.
- Let players know they are joining a modded lobby.
- Follow the [Among Us mod policy](https://www.innersloth.com/among-us-mod-policy/).
- Do not use this mod to cheat in other people's lobbies or to harass players.
- Report bugs in the Issues tab and include your `BepInEx/LogOutput.log` file.

## Open source

All of the source code is in this repository and is released into the public domain under [The Unlicense](LICENSE). Anyone can use, copy, change, share, or build on it for any purpose, with no permission needed.

Contributions are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

### Build from source

Install the [.NET SDK](https://dotnet.microsoft.com/download) (version 6 or newer), then run:

```bash
dotnet build -c Release
```

The built mod is `bin/Release/TheCustomRoles.dll`.

## Credits

The Custom Roles is inspired by host-only mods such as [Endless Host Roles](https://github.com/Gurge44/EndlessHostRoles). It runs on [BepInEx](https://github.com/BepInEx/BepInEx), which is included in the full install pack under its own license.

Larger lobby support is based on [Overloaded](https://github.com/All-Of-Us-Mods/Overloaded) and CrowdedMod. See [THIRD_PARTY.md](THIRD_PARTY.md).

This is a fan-made mod. It is not affiliated with or endorsed by Innersloth. Among Us is a trademark of Innersloth.
