# New Features

This document describes optional, non-breaking changes. While not mandatory, adopting these updates unlocks new client features.

Breaking changes are not covered here; see [Migration.md](Migration.md) instead.

## 3.0.1

- In Dynamic (V3) mode, each pair of players now switches to another tunnel during a game when the current one stops responding, loses packets, or a better one is found. The timings and thresholds can be tuned in the new `[V3TunnelNegotiation]` section of `NetworkDefinitions.ini`; every key is optional. See [V3 Dynamic Tunnel Settings section of INISystem.md](INISystem.md#v3-dynamic-tunnel-settings).

- An optional, host-only "Auto Launch" checkbox is available for the CnCNet game lobby, letting the game start automatically once the room is full and all players are ready. See `chkAutoLaunch` under `MultiplayerGameLobby Controls` in [INISystem.md](INISystem.md).

- The map preview's favorite and extra icons buttons can be configured in `[MapPreviewBox_btnToggleFavoriteMap]` and `[MapPreviewBox_btnToggleExtraTextures]`. See `MapPreviewBox` in [INISystem.md](INISystem.md).

- Multi-column list boxes support a new `HeaderHeight` key that sets the height of every column header, with the header text centered. See `XNAMultiColumnListBox` in [INISystem.md](INISystem.md).

- Dynamic control properties (`$X`, `$Y`, `$Width`, `$Height`, `$CC` and the others) now work in every window, not only in those that inherit `INItializableWindow`. See [Dynamic Control Properties in Other Windows section of INISystem.md](INISystem.md#dynamic-control-properties-in-other-windows).

- The top bar, the game invitation box, the private message box and the game in progress overlay can be configured in `TopBar.ini`, `ChoiceNotificationBox.ini`, `PrivateMessageNotificationBox.ini` and `GameInProgressOverlay.ini`. See [Panels Outside Windows section of INISystem.md](INISystem.md#panels-outside-windows).

- Controls that the client builds after their window has read its INI file, such as the game filters of the CnCNet lobby and the context menus of the game lobbies, now read their sections from that file. See [Controls That the Code Builds Later section of INISystem.md](INISystem.md#controls-that-the-code-builds-later).

- Several controls that had no name got one, so INI files can configure them. See [Controls Named in 3.0.1 section of INISystem.md](INISystem.md#controls-named-in-301).

- Templates for the INI files of the windows and panels that are built in code list their controls with the stock layout. See [INITemplates](INITemplates/README.md).

## 3.0.0

- The client now supports V3 dynamic tunnels. The default host tunnel mode is Dynamic (V3), and the new "Tunnel mode" selector in both the game creation window and the Options window offers 3 options: Dynamic (V3), Static (V3), and Legacy (V2). See [Tunnel Settings section of INISystem.md](INISystem.md#tunnel-settings) for setup details.

- A new "Allow P2P connections" checkbox is added to the CnCNet tab in the Options window. When enabled, the client will attempt to establish direct P2P connections with other players. This can improve latency and reduce server load, but may not work in all network environments.

- The client now supports the Tiberian Dawn and Dune 2000 game type. Specify `[Settings]->ClientGameType=TD` or `[Settings]->ClientGameType=D2K` in `ClientDefinitions.ini` to use the corresponding game type.

- Replay recording and playback are now available to packages with a compatible spawner. Opt-in through `ReplaySupport=true` in `ClientDefinitions.ini`. Players turn recording on or off in the Game tab of the Options window. See [INISystem.md](INISystem.md) for the replay settings.

- Windows builds that use WinForms support an optional `Resources/ingameicon.ico`. When present, the client uses it as its window icon while a launched game is running, then restores `Resources/clienticon.ico` when the game exits. If the optional icon is missing or cannot be loaded, the client keeps its current icon.

## 2.13.4

- The `KeyboardCommands.ini` file now supports `DisableModifierKeys`. It is recommended to set this key for RA2/YR's `PlanningMode` (Waypoint Mode) command. See [INISystem.md](INISystem.md).

## 2.13.0

- The client now supports using TTF/OTF font files. See [Fonts.md](Fonts.md) for details.

- Custom mission support allows fan-made campaign maps to appear alongside official missions. Features include supplemental file management (string tables, palettes, loading screens), mission preview images, and save game integration. See `Custom Mission Map Files` sections in [INISystem.md](INISystem.md).

- An optional campaign tag selector is provided, allowing players to select a category of campaign missions before the mission selector. This can also be used to separate official missions from custom missions. See `Campaign Tag Selector` section in [INISystem.md](INISystem.md).

- The campaign selector now supports displaying mission preview images. See `[pnlMissionPreview]` section in [INISystem.md](INISystem.md).

- Game mode configuration in `MPMaps.ini` has been expanded. Game mode sections now support `UIName`, `DisallowedPlayerSides`, `DisallowedHumanPlayerSides`, `DisallowedComputerPlayerSides`, `ForcedOptions`, `ForcedSpawnIniOptions`, `MapCodeIniName`, `RandomizedMapCodeIniNames`, and player count overrides. See [INISystem.md](INISystem.md).

- `[CampaignForcedSpawnIniOptions]` section in `GameOptions.ini` forces spawn.ini keys for campaign missions separately from multiplayer. See [INISystem.md](INISystem.md).

- The following controls are now available to support broadcasting customized game options to the CnCNet lobby and displaying them in the game list and filters. `GameSessionCheckBox`, `GameLobbyCheckBox`, `GameSessionDropDown`, `GameLobbyDropDown`. See [INISystem.md](INISystem.md).

- The game icon in the game lobby list can be turned off. See `ShowGameIconInGameList` in [INISystem.md](INISystem.md).

- The client will now apply modders' suggested default hotkeys as long as they are missing from the user's keyboard ini. This allows modders to provide a more customized experience for their mods by editing the `KeyboardCommands.ini` file.

## 2.12.18

- The `MainMenuTheme` key in the `[General]` section of `DTACnCNetClient.ini` (which may depend on the `GlobalThemeSettings.ini` file) now supports multiple background music files, separated by commas. The client will randomly select one.

## 2.12.17

- This version includes a DirectDraw compatibility fixer that helps users remove problematic compatibility settings from game executable files. It is therefore recommended to add game executable files to the `ClientDefinitions.ini` file. Example:

```ini
[Settings]
CompatibilityCheckExecutables=CnCNetYRLauncher.exe,gamemd.exe,gamemd-spawn.exe ; comma-separated list of strings to check for DirectDraw compatibility mode issues
```

- A lobby settings update window has been added, allowing the host to change the room name, maximum player count, skill level, and password. To enable this feature, edit the `CnCNetGameLobby.ini` file. First, add `$CCMP100=btnGameLobbySettings:XNAClientButton` (the number may vary depending on your configuration) to the existing `[MultiplayerGameLobby]` section:

```ini
[MultiplayerGameLobby]
$CCMP100=btnGameLobbySettings:XNAClientButton
```

Then, add the following `[btnGameLobbySettings]` section:

```ini
[btnGameLobbySettings]
Text=Lobby Settings
Location=0,0
Size=133,23
DistanceFromBottomBorder=13
DistanceFromRightBorder=300
Visible=false
Enabled=false
```

## 2.12.15

- The client now supports long-path awareness to handle map files with paths longer than 260 characters, which can occur when downloading custom maps. However, long-path awareness must **also** be enabled on the **player’s machine**. If you use Inno Setup to distribute your mod, you can include the following in the Inno Setup script:

```iss
[Registry]
Root: HKLM; Subkey: SYSTEM\CurrentControlSet\Control\FileSystem; ValueType: dword; ValueName: LongPathsEnabled; ValueData: 1; MinVersion: 10.0.14393
```

Alternatively, you can instruct players to enable it by providing the following `.reg` file:

```reg
Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\FileSystem]
"LongPathsEnabled"=dword:00000001
```

## 2.12.13

- SpriteFont files have been revised. Please download the new [SpriteFont0.xnb](/DXMainClient/Resources/DTA/SpriteFont0.xnb) and [SpriteFont1.xnb](/DXMainClient/Resources/DTA/SpriteFont1.xnb) files and replace the old ones in the `Resources` folder. The client no longer relies on the remaining font files (SpriteFont2, 3, 4, 5, …) unless they are explicitly specified as `FontIndex` in your `.ini` files; you may remove them if unused.

## 2.12.12

- `CampaignSelector` now supports game options and forced spawn options using `CampaignCheckBox` and `CampaignDropDown` components. The keys `SaveSkirmishGameOptions` and `SaveCampaignGameOptions` are also available in the `[Settings]` section of `ClientDefinitions.ini`.

## 2.12.10

- `VersionWriter.exe` has been updated with new settings: `ExcludeHiddenAndSystemFiles`, `ApplyTimestampOnVersion`, `NoCopyMode`, and the `[ExcludeDirectories]` section. See [Updater.md](Updater.md).

## 2.12.8

- You can create a `UserDefaults.ini` file in the `Resources` folder to override default settings in the Options window. Example:

```ini
[Video]
IntegerScaledClient=True
BorderlessWindowedClient=False

[Audio]
ClientVolume=0.3
PlayMainMenuMusic=False

[MultiPlayer]
NotifyOnUserListChange=False
```

We recommend specifying `IntegerScaledClient=True` as the default.

- For `XNAClientColorDropDown` components, the `DisabledItemTexture` key can be used.

## 2.12.7

- Random selectors defined in the `[RandomSelectors]` section of the `GameOptions.ini` file now accept duplicate values, allowing adjustment of the random weight for each side.

## 2.12.6

- A `MapEncoding` key can be specified in the `Translation.ini` file. However, **you should not specify it** unless you fully understand what you are doing. For example, you should **NOT** select GB2312/GBK/GB18030/BIG5 for a Chinese translation. This feature is primarily intended for Tiberian Sun and should never be used for Red Alert 2.

- Three drawing modes are now available for `XNAClientColorDropDown` components. See `XNAClientColorDropDown` in [INISystem.md](INISystem.md).

## 2.12.5

- An inactive host detection feature has been added. To enable it, specify `InactiveHostWarningMessageSeconds` and `InactiveHostKickSeconds` with positive integer values in the `[Settings]` section of `ClientDefinitions.ini`.

## 2.12.4

- The client now displays a warning before opening unknown HTTP/HTTPS links from chat messages. You can override the default list of trusted domains using the `TrustedDomains` key in the `[Settings]` section of `ClientDefinitions.ini`. See [INISystem.md](INISystem.md).

## 2.12.2

- The client now supports randomly selecting one loading screen from multiple images. See the `LoadingScreen` section in [INISystem.md](INISystem.md).

## 2.11.7.0

- Previously, side selection could only be restricted via co-op map settings, game mode settings, or game option checkboxes. This version allows disabling specific sides for human players or AI players separately by using `DisallowedHumanPlayerSides` and `DisallowedComputerPlayerSides` in game mode sections. Example in `INI\MPMaps.ini`:

```ini
[Standard]                          ; any game mode section
; (...)
DisallowedPlayerSides=7             ; already exists - disallows sides for all players
DisallowedHumanPlayerSides=1,2,3    ; new - disallows sides for human players only
DisallowedComputerPlayerSides=4,5,6 ; new - disallows sides for computer players only
```

- The default CnCNet service URLs have been upgraded to HTTPS. If you are using non-HTTPS URLs in `ClientDefinitions.ini` or `NetworkDefinitions.ini`, especially for domains ending in `cncnet.org` or `moddb.com`, please update them to HTTPS.

## 2.11.2.0

- In versions 2.11.0.0 and 2.11.1.0, `ClientUpdater.xml` and `SecondStageUpdater.xml` files were released with the client binaries. These files are not necessary and can be safely removed.

## 2.11.1.0

- The client now offers several integer-scaled resolutions from the recommended list when not in fullscreen mode. Modders are encouraged to update the `RecommendedResolutions` setting in `ClientDefinitions.ini` so that listed resolutions are no smaller than `{MinimumRenderWidth}x{MinimumRenderHeight}` and no larger than `{MaximumRenderWidth}x{MaximumRenderHeight}`.

- Documentation has been updated to encourage modders to retain `*.pdb` files corresponding to `*.exe` and `*.dll` files even when distributing to end users (e.g., `clientdx.pdb`, `ClientCore.pdb`, etc.). Keeping these files provides significantly more detailed error logs and greatly aids troubleshooting.

- Documentation has been updated to recommend that Chinese translators use `zh-Hans` or `zh-Hant` as the name of the translation folder.

## 2.11.0.0

- A localization system has been implemented. See [Translation.md](Translation.md).

- The OpenGL variant of the client can now load background music from an `.ogg` file that is placed alongside the corresponding `.wma` file.

- Several network-related definitions can now be customized via `NetworkDefinitions.ini` file in the `Resources` folder. An example is shown below.

```ini
[Settings]
CnCNetTunnelListURL=https://cncnet.org/master-list
CnCNetPlayerCountURL=https://api.cncnet.org/status
CnCNetMapDBDownloadURL=https://mapdb.cncnet.org
CnCNetMapDBUploadURL=https://mapdb.cncnet.org/upload
DisableDiscordIntegration=False

; https://gamesurge.net/servers
[IRCServers]
1=irc.gamesurge.net|GameSurge|6667
2=LAN-Team.DE.EU.GameSurge.net|GameSurge Nuremberg, Germany|6660,6666,6667,6668,6669
3=Stockholm.SE.EU.GameSurge.net|GameSurge Stockholm, Sweden|6666,6669,7000,8080
4=NuclearFallout.WA.US.GameSurge.net|GameSurge Seattle, WA|6667,5960
5=Prothid.NY.US.GameSurge.Net|GameSurge NYC, NY|5960,6660,6666,6667,6668,6669,6697
6=192.223.27.109|GameSurge IP 192.223.27.109|5960,6660,6666,6667,6668,6669
7=162.248.94.123|GameSurge IP 162.248.94.123|6667,5960
8=128.140.107.226|GameSurge IP 128.140.107.226|6660,6666,6667,6668,6669
9=188.240.145.60|GameSurge IP 188.240.145.60|6660,6666,6667,6668,6669
```
