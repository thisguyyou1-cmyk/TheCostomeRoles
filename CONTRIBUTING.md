# Contributing

Anyone can contribute to The Custom Roles.

## Report a bug or suggest an idea

Open an issue. For bugs, say what you did, what you expected, and what happened. Attach `BepInEx/LogOutput.log` if you can.

## Change the code

1. Fork this repository.
2. Make your changes on a new branch.
3. Run `dotnet build -c Release` and make sure it builds.
4. Open a pull request that explains what you changed.

## Where things are

| File | Purpose |
| --- | --- |
| `src/RoleCatalog.cs` | Role names, colors, descriptions, and settings |
| `src/Game.cs` | Role assignment, names above heads, and win conditions |
| `src/Commands.cs` | Chat commands and role abilities |
| `src/Patches.cs` | Hooks into Among Us gameplay |
| `src/Net.cs` | Messages sent to other players |
| `src/RoleMenu.cs` | The Modded Roles settings menu |
| `src/Visuals.cs` | Opening screen, end screen, and home screen |
| `src/Modes.cs` | Game modes and map selection |
| `src/StartButtons.cs` | Force Start and Stop buttons |
| `src/Practice.cs` | Practice bots |
| `src/PracticeComputer.cs` | The practice computer |
| `src/MiraBridge.cs` | Connects Mira API in host-only mode |
| `src/SettingsTab.cs` | The mod settings tab |
| `src/QualityOfLife.cs` | Hotkeys, auto start, and Mira events |
| `src/CustomColors.cs` | Extra crewmate colors |
| `src/SettingsTab.cs` | Mod settings inside the Among Us settings |
| `src/AbilityButtons.cs` | Custom ability buttons |
| `src/ModRegistration.cs` | Marks hosted lobbies as modded |

## License

By contributing, you agree that your contribution is released into the public domain under [The Unlicense](LICENSE).
