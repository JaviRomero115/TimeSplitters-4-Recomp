# TimeSplitters 4 Recomp

**An unofficial Windows x64 launcher for the TimeSplitters 4 PS3 tech demo.**

The launcher imports and verifies your own copy of the `TEST01236` demo, prepares compatible audio, installs game builds, and saves your settings. This repository contains the C#/WPF launcher, its interface resources, and packaging scripts. The native game runtime is built and distributed separately.

## Project status

[Download TS4 for Windows (ZIP)](https://github.com/JaviRomero115/TimeSplitters-4-Recomp/releases/latest/download/TS4Launcher-GitHub.zip)

The public V0.3 ZIP includes the launcher and runtime. It requires Windows x64 and a hardware adapter with Direct3D 12 support.

V0.3 adds a fan-made CastleTS4 Story mission for one or two local players, with separate comics, animated cutscenes, three difficulties, enemy waves, a boss encounter, and extraction through the time portal. Story Co-op includes configurable friendly fire and mission failure rules. Free Roam adds Free Cam and a Higher Jumps toggle. This release also includes performance and frame pacing improvements for solo and two-player split-screen.

**Recommended for V0.3:** In the game's main menu, open **Video Options**, set **FPS limit** to **30 FPS**, and select **Apply**. Performance varies by hardware, scene, and bot count. Drops can still occur with all bots active. Three- and four-player split-screen are experimental.

## Screenshots

| | |
| :---: | :---: |
| ![A new menu adapted for this Tech Demo](docs/screenshots/main-menu.png) | ![A look at the TS4 castle map](docs/screenshots/castle-map.png) |
| A new menu adapted for this Tech Demo | A look at the TS4 castle map |
| ![Play with bots or with friends in various arcade modes](docs/screenshots/arcade-modes.png) | ![Supports 1 to 4 players in Split-screen](docs/screenshots/split-screen.png) |
| Play with bots or with friends in various arcade modes | Supports 1 to 4 players in Split-screen |
| ![A new (fan-made) story mode mission that can be played solo or in co-op, featuring various objectives and difficulty levels.](docs/screenshots/story-mode.png) | |
| A new (fan-made) story mode mission that can be played solo or in co-op, featuring various objectives and difficulty levels. | |

## Getting started

To play a test build, you need a Windows x64 PC with .NET Framework 4.8, Direct3D 12 and the Windows Graphics Tools optional feature, plus the launcher package, a compatible runtime build, and your own copy of the demo. The game supports keyboard and mouse, SDL2-compatible controllers such as DualSense, and XInput controllers.

1. Extract the launcher package into a writable folder with a short path, such as `C:\Games\TS4`.
2. Open `TimeSplitters4-Launcher.exe`. The GitHub ZIP includes a verified runtime and selects the GitHub update channel automatically.
3. Choose **Import / Repair** and select the `TEST01236` folder or its parent folder.
4. When the launcher asks for audio, select `PS3UPDAT.PUP` from the [official PlayStation PS3 system software page](https://www.playstation.com/en-us/support/hardware/ps3/system-software/).
5. Select **Play**. After setup, `TimeSplitters4.exe` starts the game directly with the same settings and installed runtime.

Select the full demo folder so the launcher can access the executable and the game archives:

```text
TEST01236/
└── USRDIR/
    ├── EBOOT.BIN
    └── pak/
        └── cell/
            ├── fsys.pak
            ├── fsys.pak.00
            ├── fsys.pak.01
            ├── fsys.pak.02
            └── fsys.pak.str
```

The launcher verifies the files against the supported build, prepares the executable, and extracts the compatible audio module into its local data folder. Your original files stay intact. Import also applies DevilDwarf's MeleeFix for the shotgun. The required files and hashes are listed in [requirements.json](requirements.json).

## Game menus and controls

The main menu opens on **CastleTS4** with **Free Roam**, **Deathmatch**, **Elimination**, and **Team Deathmatch**. Free Roam starts with **Bots** set to **None** on a fresh installation. Choose **Edit Mode** to configure bots and other match rules.

The playable characters are **Peasant Dopplesplitter**, **Sir Chimpalot**, **Ye Olde Wench**, **Cortez TSFP**, and **Jo-Beth Casey TSFP**. Connect controllers to add local players and choose their characters. Select **Return to Main Menu** from the pause menu to change the setup between matches.

| Action | Default input |
| --- | --- |
| Navigate the main menu | W, A, S, D, arrow keys, or mouse |
| Move | W, A, S, D |
| Look | Mouse. Click inside the game window to capture it. |
| Fire / aim | Left / right mouse button |
| Jump / crouch / reload | Space / C / R |
| Melee | Mouse button 4 |
| Next / previous weapon | Scroll down / up |
| Scores / pause | Tab / Enter or Esc to pause |
| Input settings | F1 |
| Exit the game | Quit to Desktop or close the window |

**F1** lets you remap keyboard, mouse, and controller buttons for local players. In **Visuals**, you can toggle **Hands** and **FPS Counter**. Changes to **Hands** require a game restart and apply to all local players. **Controls** in the main and pause menus contains gameplay options such as **Inverse Look**, **Vibration**, and **Crosshair**. Only Player 1 can change **Video Options** from the pause menu. In-match video changes require a restart.

The launcher opens in English on a fresh installation. Its interface and release notes are available in English, Spanish, Portuguese, French, and Italian. **Discord Rich Presence** is an opt-in setting that displays your activity in the desktop Discord client. Maintainer setup is covered in [DISCORD-SETUP.md](DISCORD-SETUP.md).

## Build the launcher

Run this from the repository root on Windows. The script uses the .NET Framework C# compiler. `-PublicBuild` excludes any private firmware module from the output. You can build the launcher without the demo, firmware, or native runtime.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -PublicBuild
```

To run the launcher self-test:

```powershell
$test = Start-Process .\TimeSplitters4-Launcher.exe -ArgumentList '--self-test' -PassThru -Wait
$test.ExitCode
Get-Content .\local\user\self-test-result.txt
```

A successful run exits with code `0` and reports `PASS`. It checks update verification, import validation, localization, settings persistence, and Discord IPC with a simulated client. Game performance and GPU compatibility are tested separately.

## Packaging and updates

If you maintain a compiled runtime, update `assets/release-notes.json` in all five languages, then prepare the local channel and packages. The runtime directory must contain `libc++.dll`, `libunwind.dll` and the x64 `SDL2.dll`.

```powershell
.\scripts\Publish-TestBuild.ps1 -Executable "C:\path\MyGameRecomp.exe" -RuntimeDirectory "C:\path\runtime"
.\scripts\Package.ps1 -Kind launcher
.\scripts\Package.ps1 -Kind runtime
```

| Output | Purpose |
| --- | --- |
| `dist/TS4Launcher.zip` | Launcher, direct game shortcut, configuration, and notices. |
| `dist/TS4Runtime-<version>.zip` | Game runtime, libraries, startup script, and notices. |
| `dist/runtime/` | Downloadable runtime files and their `channel.json` manifest. |

The release launcher checks GitHub Releases when you click **Check for updates** or open the launcher with automatic checks enabled. Both use the same source. Updates are available after a new release is published. The launcher downloads the release ZIP once, verifies its size and SHA-256 along with the required files, and restarts when the launcher itself is updated. Developer builds use `local/channel.json` by default. If you installed the older launcher that used separate release files, download and extract the new ZIP into your launcher folder once to migrate. Keep the existing `local` folder to retain your settings and imported paths.

The public release and launcher updates are available without signing in to GitHub or setting up an access token.

To publish a verified build, run `scripts/Publish-GitHubTestBuild.ps1` with your SSH deploy key and known-hosts file. The script sends the package through the `ts4-release` branch. GitHub Actions uploads and verifies the new release, marks it as latest, then verifies launcher updates from the previous release. Use the [workflow page](https://github.com/JaviRomero115/TimeSplitters-4-Recomp/actions/workflows/publish-test-build.yml) to check the result.

## Reporting issues

Include the game build, Windows version, GPU, and steps to reproduce the problem. Relevant logs are in `local/user/registros/`. Review the logs for personal paths before sharing. Keep your demo, firmware, and personal configuration local.

## Contributors

- **JaviRomero115** — Project maintainer and playtesting.
- **codex** — AI assistance with launcher development, testing, and documentation.

## Third-party credits

Thanks to **DevilDwarf**, author of the [MeleeFix](licenses/MeleeFix.txt) for the shotgun. The launcher applies this external fix when importing the demo.

The runtime uses [ps3recomp](licenses/ps3recomp-MIT.txt) and [LLVM libraries](licenses/LLVM.txt). The firmware reader's format references are listed in [Firmware-formats.txt](licenses/Firmware-formats.txt).

## License

The original launcher code is under the [MIT License](LICENSE). The game, firmware, native runtime binaries, artwork, trademarks, and third-party resources retain their own terms. See [LICENSING.md](LICENSING.md) for the scope and notices.
