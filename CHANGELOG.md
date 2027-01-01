# Changelog

## 1.7.15

### Fixed
- Chaos mode only gives out roles that are turned on.

## 1.7.14

### Fixed
- A Serial Killer waits until the Bounty Hunter is gone before winning as the last killer.

## 1.7.13

### Fixed
- Other players see the role intro, and roles that change after the start still work. Sheriff, Vigilante, Serial Killer, Bounty Hunter, and Sprinter get their kill buttons.
- A living Bounty Hunter keeps the game going when Impostors would otherwise win.
- A Guardian Angel can block an infection.

## 1.7.12

### Fixed
- Other players now see the role intro when a game starts.
- Regular roles such as Scientist and Shapeshifter can receive a modded role when those roles are turned on.
- A Vampire bite or Bomber blast still goes off if a meeting is called before the delay ends.
- A Bounty Hunter can keep hunting after the last Impostor dies.
- A Guardian Angel can block a modded kill.
- The lobby map picture and label now follow Random, Rotation, and Dleks.
- The home-screen greeting no longer covers the recommended lobby line.
- A 3-character hex color is accepted, and the error text says so.

## 1.7.11

### Changed
- The Sheriff and Vigilante kill buttons are swapped. The Sheriff now uses the cowboy skull, and the Vigilante uses the police skull.

### Fixed
- Starting a game now closes the lobby before the chosen map loads, so the round does not sit on the loading screen.

## 1.7.10

### Fixed
- Starting a game no longer stops on the loading screen if the chosen map fails to load.
- A button icon error no longer interrupts the round.

## 1.7.9

### New
- Role buttons now use sticker-style icons. The Sheriff uses a police skull, the Vigilante uses a cowboy skull, and the Arsonist uses a gas can.

## 1.7.8

### Fixed
- Custom maps now load the map you picked, including its speed, vision, and events.
- The lobby map picture now shows the custom map you selected.
- Random, Rotation, and Dleks now load the map that was chosen for that game.

## 1.7.7

### Fixed
- Fixed a crash that could happen when equipping custom wardrobe items.
- Custom wardrobe items now load their images more safely.
- The Snitch no longer causes an error when a player's tasks are not ready yet.
- Custom map door events now skip maps that have no doors.

## 1.7.6

### New
- Seven custom maps: Blackout Station, Lockdown HQ, Frozen Outpost, Mirror Ship, Warp Airship, Toxic Jungle, and Phonk Arena.
- A **Random custom** map choice picks a different custom map each game.
- `/cmd map` shows the current map. The host can change it with `/map Name`.

### Fixed
- The host's custom kill button no longer targets players through walls.
- Players can no longer kill while on a ladder or a moving platform.
- Ending a game with `/end` no longer counts Survivors and Opportunists as winners.
- The Bounty Hunter no longer keeps resetting when nobody else is alive.
- `/mode` can no longer be changed while a game is starting.

## 1.7.5

### Fixed
- Fixed custom wardrobe items not showing up or staying equipped.
- `/cmd roles` now says when a team has no roles turned on.
- `/end` now waits until the intro has finished.

## 1.7.4

### New
- A **HEX COLOR** button in the color menu lets you type or paste any hex color code for your crewmate.

### Fixed
- Color chips no longer stay highlighted after you move the mouse away.
- The normal role settings still scroll after you open Modded Roles.
- The host can now use the kill and vent keys with roles like the Sheriff and Serial Killer.
- Role spawn chances now match the percentage you set.
- The lobby join button on the home screen now shows the lobby code.

## 1.7.3

### Improved
- Custom colors now stay available even when the mod is turned off.

### Fixed
- Players can no longer move or do tasks before the intro starts.
- A living Sheriff or Vigilante no longer stops the crew from winning by tasks.
- The host can now use vents as the Serial Killer and in Free For All.
- Kill cooldowns for roles like the Sheriff and Serial Killer are no longer cut short after meetings.
- An Executioner who becomes a Jester now gets the Jester's vent ability right away.
- Moving the mouse off a color in the wardrobe now shows your equipped custom color again.
- A kill that doesn't go through no longer stops the attacker from using ziplines.

## 1.7.2

### New
- The modded game message now shows the Discord invite and the GitHub link, so players can join the server and download the mod.
- `/cmd discord` and `/cmd download` show those links again at any time.
- New releases can now be announced on Discord with a ping for everyone.

### Fixed
- Fixed role changes after the game started being ignored. The Sheriff, Vigilante, Serial Killer, Bounty Hunter, and Sprinter now get their kill buttons, and the Tinkerer and Analyst get their abilities.
- Free For All, Task Race, and Infection now set up every player's role correctly.
- The Dleks map now loads instead of The Skeld.
- Removed practice bots are now fully taken out of the game.
- Doors can no longer be closed in Free For All, Task Race, and Infection.
- Turning off the role above your name no longer hides ability messages, the Bounty Hunter arrow, or the role info at the start of the game.
- An Amnesiac who remembers Sprinter or Snitch after finishing their tasks now gets that ability.
- The Sheriff's wrong shot now respects shields, Veterans, and Bodyguards when it also kills the target.
- The Analyst button now follows the option that reveals where players died.
- Fixed an error when an Escapist escaped a Judge's overrule.
- Trying to call a meeting during a sabotage no longer changes everyone's names.
- Each Swapper can now swap votes in the same meeting.
- Turning the mod off and back on now sets up the next lobby correctly.

## 1.7.1

### Fixed
- Fixed the mod not loading at all in 1.7.0. The bundled Reactor library was made for an older Among Us version and has been replaced.
- Releases are now checked before publishing so an incompatible library can't ship again.
- The Bounty Hunter's kill is now stopped by shields, Veterans, and Bodyguards like other kills.
- Medics can no longer waste a shield on a player who already has one.
- The Medic and Bodyguard ability buttons now notify the protected player when that option is on.
- Doomsayers can no longer keep guessing after a wrong guess that will kill them.
- Role ability commands are turned off in game modes that don't use roles.
- The MOD and MODE tabs now highlight when you open them.
- Turning the mod off now removes the Modded Roles menu cleanly.
- Changing the lobby size no longer fills the chat with repeated messages.
- Removed practice bots are now fully cleaned up.
- Free For All no longer ends instantly when only one player is in the game.

## 1.7.0

### New
- The mod now uses **Mira API** for its settings menu, hotkeys, and pop-up alerts. Only the host still needs to install it.
- The mod settings are now a tab on the side of the Among Us settings menu.
- **Auto Start** begins the game by itself once enough players join.
- Hotkeys for your ability, showing your role, copying an invite, the practice computer, and the host banner. You can change them in **Remap Controls**.
- Pop-up alerts show your role and what your abilities did.
- A game timer on the host banner and an optional FPS counter.
- A **Reset Roles** button and an **Open Config Folder** button in the settings.
- `/cmd alive` shows how many players are alive, and the host can end a game with `/end`.

### Improved
- You can paste text into chat with **Ctrl+V**.
- The small-lobby warning when starting a game is skipped.
- Ability cooldowns show tenths of a second, and abilities can no longer target players through walls.
- The Mira API settings tab lets you change the button size, the FPS limit, and sabotage flashes.
- The server list is laid out in two columns.

## 1.6.8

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

## 1.6.7

### New
- Public lobbies are now listed on The Custom Roles lobby board, so other players can find them.
- The home screen shows a recommended lobby, and **Play > Online** has a **JOIN** button that fills in its code.
- A **COPY INVITE** button and the `/invite` command copy your lobby code and server so you can share them anywhere.
- You can add a Discord webhook in the config file to post your public lobbies to a Discord channel.

### Fixed
- Fixed a bug that could stop you from creating lobbies after uninstalling the mod. The hidden Dleks map and temporary game mode settings are no longer saved into Among Us's own settings.
- Opening **Create Game** with the mod installed now repairs a saved Dleks map left by an older version.
- The kill button for roles like the Sheriff now stays hidden when the rest of the game buttons are hidden.
- Custom ability buttons can no longer be used while you can't move.

## 1.6.6

### Fixed
- Fixed a glitch where the Start button could stop working.
- The Start button now turns back on by itself once enough players are in the lobby.
- Force Start now starts the game immediately and reliably.
- The lobby's map setting is restored as soon as a game ends, so a leftover map can't block the next start.

## 1.6.5

### Fixed
- Fixed a bug where all of your buttons could stop working with some roles that have a kill button.
- The custom ability button now hides whenever the rest of the game buttons are hidden.
- The kill button for roles like the Sheriff now goes away when you die.

## 1.6.4

### New
- Added a **Custom Roles Settings** button inside the regular Among Us settings. From there you can turn the mod off and back on.
- Added custom ability buttons for roles like Medic, Oracle, Inspector, Bodyguard, and Arsonist. Stand near a player and click the button or press **F**.
- Kill buttons now show a label for your role, such as SHOOT for the Sheriff and BITE for the Vampire.

## 1.6.3

### New
- Type `/RoleName` or `/cmd RoleName`, such as `/jester`, to see what that role does.

### Fixed
- Practice bots are now created more reliably and are added before the game starts.
- Games with only two players no longer end right away.
- Turning on bots in an online lobby now shows a clearer warning, because online servers block bots.

## 1.6.2

### New
- Added 13 crewmate colors to the color picker: Aqua, Navy, Wine, Olive, Hot Pink, Mango, Periwinkle, Highlighter, Peach, Indigo, Mint, Gold, and Lavender.
- These colors only show on your own screen. Other players see the closest normal color.

### Fixed
- Typing an unknown `/cmd` command now tells you it wasn't recognized.
- Choosing Sprinter on the practice computer after finishing your tasks now gives you the kill button right away.
- A Bodyguard no longer keeps guarding a player who is already dead.

## 1.6.1

### Changed
- Practice bots and the practice computer now have separate settings in the MOD tab, so you can use bots on their own.
- While the practice computer is on, you can see every player's role above their head.

### Fixed
- The game could end, or a kill could happen, in the short gap right after a meeting.
- Practice games could get stuck after a Jester or Executioner win.
- The practice win message kept repeating.
- An Executioner with no possible target was stuck. They now become a Jester.
- Bots' unfinished tasks stopped the crew from winning by tasks.
- Mod messages from a meeting could keep arriving after the meeting ended.

## 1.6.0

### New
- Added **Spawn practice bots** to the MOD settings. Turn it on in a local lobby to fill the game with bots.
- With practice bots on, the practice computer from Among Us practice mode appears on the map. Use it to change your role, change a bot's role, revive everyone, and reset abilities.
- Practice games don't end on their own, so you can keep testing. You can allow the game to end from the computer's Tools folder.

## 1.5.1

### New
- Added a **Force Start** button above the Start button. It starts the game right away, even with fewer than four players.
- Added a **Stop** button above the Start button. It cancels the countdown before the game begins.

## 1.5.0

### New
- Four new game modes: Free For All, Task Race, Infection, and Chaos.
- Map options: Random map, map Rotation, and Dleks, the hidden flipped version of The Skeld.
- Eight new roles: Guardian, Detective, Sprinter, Vampire, Warper, Jinx, Opportunist, and Bounty Hunter.
- Task progress is shown next to your role, and player numbers are shown in meetings.
- Dead players can see who killed whom.
- Short messages above your head tell you when a shield saves you or your role changes.
- A host info banner shows the game mode, how many players are alive, and your role.
- Optional random spawn points.
- New commands: `/cmd r Role`, `/cmd last`, and `/cmd mode`.

### Fixed
- Kills are now checked for range and can't happen twice in a row instantly.
- Fixed a possible black screen after meetings when no Impostor was left.
- Votes for players who left the game are now ignored.
- Meetings can no longer be started twice or by dead players.
- Executioners now get told when their target changes.

## 1.4.0

- Removed the fireworks background behind the lobby dropship.
- Published as an open-source project.

## 1.3.1

- Lobbies are now registered as modded, which fixes the host being kicked after creating a lobby.
- Chat messages from the mod are sent in a safer format.

## 1.3.0

- Roles are shown above players' heads.
- `/cmd myrole` is a private message that shows only your own role.
- Players are told they are in a modded game.
- Every player gets a modded role by default.
- Jester and other custom wins are announced to everyone.
- Added a New Year's background to the home screen.

## 1.2.0

- Added a separate Modded Roles settings menu with options for each role.
