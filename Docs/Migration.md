# Migrating from older versions

> [!NOTE]
> CnCNet has a program called `Migration Tool` that implements all the instructions described down below notices to automate the migration process.
> To use this tool, download the migration tool from the latest release and run `MigrationTool.exe` with the path of the older client folder as the first argument.
> 
> Example: `MigrationTool.exe C:\TiberianSunClient --from 2.12.0`
>
> Pass the current version of the older client folder to `--from`.
>
> It is recommended that you back up the client configuration before running the migration tool.

This document lists all the breaking changes and how to address them. Each section corresponds to the migration steps that are required to upgrade to the selected version. If you're skipping multiple versions in the upgrade process - you have to apply all corresponding migration steps.

> [!NOTE]
> You should always delete the `Binaries` and `BinariesNET8` folders when updating. See [How to update to latest client version](HowToUpdate.md) guide for a step-by-step process of updating the client binaries in your mod/game package.

## Unreleased

- The controls of some windows have been moved from the client's code to INI files. The client doesn't start if the INI file of such a window doesn't define them. The `Migration Tool` does all of the following steps. To do them by hand, start with the files in [MigrationTool/Layouts](/MigrationTool/Layouts), which contain the layouts that used to be in the code.
  - Add the `$CC` keys and the default values of the controls to the window's INI file, in the `Resources` folder and in every theme that has one. See [Window INI Files](INISystem.md#window-ini-files) for details.
  - A window without an INI file used to read `GenericWindow.ini`. It needs a file of its own now:
    ```ini
    [INISystem]
    BasedOn=$THEME_DIR$\GenericWindow.ini

    [ExtrasWindow]
    $BaseSection=GenericWindow ; only if `GenericWindow.ini` has no section for this window
    ```
  - Rename the `[ExtraControls]` section to `[$ExtraControls]` and add `$CC` to its keys. In `GenericWindow.ini` and in other files that several windows are based on, keep the old section as well, because the other windows still use it. If your `GenericWindow.ini` already has both, these windows switch to the controls in `[$ExtraControls]`.
  - In `OptionsWindow.ini`, move the keys of sections like `[GameOptionsPanelExtraControls]` to the section of the panel (`[GameOptionsPanel]`) and add `$CC` to them. The client used to draw these controls behind the others. If one overlaps with another control, give it a negative `DrawOrder`.
  - If you change the size of a button but not its textures, add `IdleTexture` and `HoverTexture`. The client now picks the default textures by the size in the INI file.
  - In translation files, copy the texts of the controls to `INI:Controls:<window>:<control>:Text`. For example, `Client:Main:Statistics` becomes `INI:Controls:ExtrasWindow:btnExStatistics:Text`.

  This affects the following windows:
  - `CampaignSelector`
  - `CheaterScreen`
  - `ChoiceNotificationBox`, which hasn't been reading any INI file, so its new file needs no `BasedOn`
  - `CnCNetLobby`
  - `CnCNetLoginWindow`
  - `ExtrasWindow`
  - `GameCreationWindow`
  - `GameCreationWindow_Advanced`
  - `GameInProgressWindow`
  - `GameLoadingLobby`
  - `GameLoadingWindow`
  - `GameLobbySettingsWindow`
  - `HotkeyConfigurationWindow`
  - `LANGameCreationWindow`
  - `LANLobby`
  - `LoadingScreen`
  - `LoadOrSaveGameOptionPresetWindow`
  - `MainMenu`
  - `ManualUpdateQueryWindow`
  - `MessageBox`
  - `OptionsWindow`
  - `PasswordRequestWindow`
  - `PrivacyNotification`
  - `PrivateMessageNotificationBox`, which hasn't been reading any INI file, so its new file needs no `BasedOn`
  - `PrivateMessagingWindow`
  - `StatisticsWindow`
  - `TopBar`, which hasn't been reading any INI file, so its new file needs no `BasedOn`
  - `TunnelSelectionWindow`
  - `UpdateQueryWindow`
  - `UpdateWindow`

## 3.0.1

- The OK button of the password request window has been renamed from `btnOK` to `btnPasswordOK`, so that a `[btnOK]` section in `GenericWindow.ini` (such as the one used for the privacy notification) no longer moves it over the Cancel button. If you style this button in `PasswordRequestWindow.ini`, rename the `[btnOK]` section there to `[btnPasswordOK]`. Translation keys `INI:Controls:PasswordRequestWindow:btnOK:*` become `INI:Controls:PasswordRequestWindow:btnPasswordOK:*`.
- If your `GenericWindow.ini` still has `Size=490,205` in `[GameCreationWindow]` from the example theme, remove it. It clips the game creation window since the tunnel controls were added in 3.0.0.
- The `rank.png` icon above the rank column of the game lobby map list is now drawn at its own size, centered in the header, instead of being stretched to fill it. Normally, you can ignore this change. If your `rank.png` is not 19 pixels tall and you prefer the old look, resize it to 19 pixels tall.

## 3.0.0

- The client's font rendering has been updated. Your `Fonts.ini` must be migrated:
  - Per-font `Fallback=N` keys are no longer supported. Move the fallback font files to the new `[FallbackFonts]` section: set `Count` to the number of fallback files and list them as `Fallback0`, `Fallback1`, etc. Paths are relative to the `Fonts.ini` directory, same as `Path`. The fallback list is applied to every TrueType font index. Remove the old `Fallback` keys from the `[FontN]` sections. See [Fonts.md](Fonts.md) for details and examples.
  - The `Count` key in `[Fonts]` section is now ignored and should be removed. Font indexes are read starting from `[Font0]` until the first missing `[FontN]` section.
  - If your mod ships `Fonts.ini` copies in theme or translation folders, migrate every copy following the same steps above.
- The client now defaults to Dynamic (V3) tunnel mode. If you need the old V2 behavior, set `TunnelMode=2` in `[MultiPlayer]` of `Resources/UserDefaults.ini`.
- Copy [negotiating.png](/DXMainClient/Resources/DTA/negotiating.png) and [negotiationFailed.png](/DXMainClient/Resources/DTA/negotiationFailed.png) into your client's `Resources` folder.
- `OptionsWindow` has a new "Storage" tab. To fit seven tabs in the existing `576` pixel wide window, the tabs now use 78 pixel wide art. Copy [78pxtab.png](/DXMainClient/Resources/DTA/Default%20Theme/78pxtab.png) and [78pxtab_c.png](/DXMainClient/Resources/DTA/Default%20Theme/78pxtab_c.png) into your client's `Resources` folder, or provide your own `78pxtab.png`/`78pxtab_c.png` (or `78pxbtn.png`/`78pxbtn_c.png`).
- Brought by our regular UI library updates, element alignment can differ slightly. Check labels, buttons, list boxes and drop-downs for clipping or misalignment after upgrading.

## 2.13.0

- `PlayerExtraOptionsPanel` control in `GameLobbyBase` has been changed from `XNAWindow` to `XNAPanel`. INI file `PlayerExtraOptionsPanel.ini` is no longer parsed for control attributes, and therefore all contents in this file should be appended to `GameLobbyBase.ini`. In addition, the control `chkBoxForceRandomTeams` has been renamed to `chkBoxForceNoTeams`, so please rename the `[chkBoxForceRandomTeams]` section to `[chkBoxForceNoTeams]`.
- The `Ude.NetStandard.dll` file has been moved to a new path. Please follow the "delete `Binaries` and `BinariesNET8`" note above.
- The `steam_api64.dll` file has been moved to a new path. Please follow the "delete `Binaries` and `BinariesNET8`" note above.

## 2.12.12

- The `DTAConfig` library has been removed and its functionality merged into other parts of the client. Therefore, if using automatic updater, you must append the following lines to the `[Delete]` section of your `updateexec` file to prevent issues during the update process:

  In `updateexec`:
  ```ini
  [Delete]
  ; append those lines in the section
  Resources\Binaries\Windows\DTAConfig.dll
  Resources\Binaries\Windows\DTAConfig.pdb
  Resources\Binaries\OpenGL\DTAConfig.dll
  Resources\Binaries\OpenGL\DTAConfig.pdb
  Resources\Binaries\XNA\DTAConfig.dll
  Resources\Binaries\XNA\DTAConfig.pdb
  Resources\BinariesNET8\Windows\DTAConfig.dll
  Resources\BinariesNET8\Windows\DTAConfig.pdb
  Resources\BinariesNET8\OpenGL\DTAConfig.dll
  Resources\BinariesNET8\OpenGL\DTAConfig.pdb
  Resources\BinariesNET8\UniversalGL\DTAConfig.dll
  Resources\BinariesNET8\UniversalGL\DTAConfig.pdb
  Resources\BinariesNET8\XNA\DTAConfig.dll
  Resources\BinariesNET8\XNA\DTAConfig.pdb
  ```

## 2.12.10

- The `FontIndex` property of `CoopBriefingBox` has been changed from 3 to 0, eliminating all hard-coded font usages except for fonts 0 and 1. Normally, you can ignore this change, but if you do want to use a different font for the map briefing, check the documentation of `CoopBriefingBox` in [INISystem.md](INISystem.md) file.

## 2.12.6

- The color dropdown now defaults to show both text and color. To revert to the text-only behavior, set `ItemsDrawMode=Text` in `[ddPlayerColor0]` to `[ddPlayerColor7]` sections in `GameLobbyBase.ini` file.

- It is advised to remove the `Size` property for `[GameCreationWindow]` and `[GameCreationWindow_Advanced]` (might be defined in either `GenericWindow.ini` or `GameCreationWindow.ini`) after upgrading to this version.

## 2.12.0

- The client now has unified different builds among game types. The game type must be defined in the `ClientDefinitions.ini` file. Please specify `ClientGameType` in `[Settings]` section of the `ClientDefinitions.ini` file, e.g., `ClientGameType=Ares`. See [this file](https://github.com/CnCNet/xna-cncnet-client/blob/0554d7974cb741170c881116568144265e6cbabb/ClientCore/Enums/ClientType.cs) for a list of available values.

- The `trbScrollRate` component in `GameOptionsPanel` was mistakenly named as `trbClientVolume` in the INI configuration file from the beginning. This has been fixed. No action is needed unless this component was explicitly modified in your configuration (rare).

## 2.11.0.0 and earlier

- `CustomSettingFileCheckBox` and `CustomSettingFileDropDown` have been renamed to simply `FileSettingCheckBox` and `FileSettingDropDown`. This requires adjusting the control names in `OptionsWindow.ini`. `FileSettingCheckBox` has a fallback to legacy behaviour if the control has any files defined with `FileX`.

- Updater no longer has hardcoded list of download mirrors or custom components. This information must now be set in `UpdaterConfig.ini` (example is included amongst default resources in client repository). For a reference, the previously hardcoded information can be found in format used by `UpdaterConfig.ini` [here](https://gist.github.com/Starkku/1d52f0040d7a00d79e57afc2fba5f97b).

- Second-stage updater no longer has hardcoded list of launcher executables to check for when restarting the client. It will now only check `ClientDefinitions.ini` for `LauncherExe` key, and it it fails to read and launch this the client will not automatically restart after updating.

- Updater DLL filename has been changed from `DTAUpdater.dll` to `ClientUpdater.dll` and second-stage updater from `clientupdt.dat` to `SecondStageUpdater.exe` for .NET 4.8 and has been moved from base folder to `Resources/Binaries/Updater`.

    - **Note:** If you want end-users to be able to update via the old client, it is necessary to preserve a copy of the old second-stage updater (`clientupdt.dat`) in the client base directory. In other words, *don't* modify or delete `clientupdt.dat` with either of the [update server scripts](/Docs/Updater.md).

- Second-stage updater is now automatically copied to `Resources/Binaries/Updater` folder by build scripts.

- To support launching the game on Linux the file defined as `UnixGameExecutableName` (defaults to `wine-dta.sh`) in `ClientDefinitions.ini` must be set up correctly. E.g. for launching a game with wine the file could contain `wine gamemd-spawn.exe $*` where `gamemd-spawn.exe` is replaced with the game executable. Note that users might need to execute `chmod +x wine-dta.sh` once to allow it to be launched.

- The use of `*.cur` mouse cursor files is not supported on the cross-platform `UniversalGL` build. To ensure the intended cursor is shown instead of a missing texture (pink square) all themes need to contain a `cursor.png` file. Existing `*.cur` files will still be used by the Windows-only builds.

- The MonoGame MCGB editor will convert the MainMenuTheme to `MainMenuTheme.wma` when publishing for MonoGame WindowsDX. MonoGame DesktopGL only supports the `*.ogg` format. To ensure the MainMenuTheme is available on both the WindowsDX & DesktopGL client versions you need to manually convert and add the missing ogg format file to each theme. Each theme should then contain both `MainMenuTheme.wma` and `MainMenuTheme.ogg` files. The client will then switch out the correct MainMenuTheme format at runtime.

- Updated XNAUI [fixes a bug](https://github.com/Rampastring/Rampastring.XNAUI/commit/6857704734241895f9cbb2c79fbd0286c350c313) that causes the border might not be drawn. However, your mod might depends on this bug and therefore the unwanted border appears in window after upgrading. In this case, please manually specify `DrawBorders=false` for your window. For example, add the following lines to `GenericWindow.ini` to turn off borders in *some* windows like the message box. But you still need to specify this property for more windows in the ini file depending on your need.

  ```ini
  [GenericWindow]
  DrawBorders=false
  ```

- The [Tiberian Sun Client v6 Changes](https://github.com/CnCNet/xna-cncnet-client/pull/275) breaks compatibility. You need to reimplement the ini files for `SkirmishLobby`, `LANLobby`, and `CnCNetLobby` with the new `INItializableWindow` format. Also, add the `[$ExtraControls]` section in `GenericWindow.ini` file if you rely on `[ExtraControls]`. Define constants in `[ParserConstants]` section in `DTACnCNetClient.ini` file, which might be used from the `INItializableWindow` configuration. See [this guide](/Docs/Migration-INI.md) for details.

- The new [player status indicators feature](https://github.com/CnCNet/xna-cncnet-client/pull/251) replaces the old "player is ready" indicators in game lobby. This requires:
  - renaming `PlayerReadyBox*` tags into `PlayerStatusIndicator*` (which now have default values of `0` and `0` instead of `7` and `4` for `X` and `Y` respectively);
  - providing the following new textures (in `Resources` folder and/or theme subfolders, like in [this example](https://github.com/CnCNet/cncnet-yr-client-package/pull/61)):
    - `statusEmpty.png`;
    - `statusUnavailable.png`;
    - `statusAI.png`;
    - `statusClear.png`;
    - `statusOk.png`;
    - `statusInProgress.png`;
    - `statusWarning.png`;
    - `statusError.png`;

- The [Tiberian Sun Client v6 Changes](https://github.com/CnCNet/xna-cncnet-client/pull/275) changes the license to GPLv3. This means that if your client is a private fork, you must either stop releasing the modified client or provide the modified source code to public with GPLv3 license.

- `BtnSaveLoadGameOptions` in game lobbies was renamed to `btnSaveLoadGameOptions` for consistency. See [this change](https://github.com/CnCNet/cncnet-ts-client-package/commit/2ac97c68978431e94e320299e0168119f75a849f) to TSC for an example of addressing this.
