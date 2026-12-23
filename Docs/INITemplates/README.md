# INI Templates

These files list the controls of the windows and panels that the client builds in code, with the layout that each control has in the stock client at 1280x720. A window looks the same with its unchanged template as without it in the stock client.

To change a window:

- If your client has no INI file for the window, copy the template under the same name to your theme folder, if that has the file in the `BasedOn` key, or else to the `Resources` folder. `BasedOn` looks only in the folder of the template. If your client has several themes, also put a copy into every theme folder that has its own `GenericWindow.ini`. Otherwise these themes lose their background, borders and frame in this window.
- If your client already has an INI file for the window, copy the sections that you need into it. Do not replace it: the template does not have your changes.
- Remove the `;` from the keys that you change. See [INISystem.md](../INISystem.md) for the keys that each control type reads, and [Which INI File Configures Which Window](../INISystem.md#which-ini-file-configures-which-window) for the file of each window.

Notes:

- `$BaseSection=GenericWindow` in the section for a window keeps the properties of `[GenericWindow]`. Remove it if your `GenericWindow.ini` has a section for the window.
- `Location` is relative to the parent control, which is named after each section.
- The CnCNet and LAN lobbies, the top bar and the game in progress overlay take their size from the screen resolution. A `Size` in the INI file replaces it at every resolution, so their templates have `$Width` and `$Height` with `RESOLUTION_WIDTH` and `RESOLUTION_HEIGHT` instead.
- Some controls are moved or filled in by the code at run time. A value from the INI file does not change these.
- The templates of windows that have a stock INI file, such as `MainMenu.ini` and `OptionsWindow.ini`, contain the keys of that file without `;`.
- `MessageBox.ini`, `ChoiceNotificationBox.ini` and `PrivacyNotification.ini` list only the controls, because the code lays them out when they are shown.
- The loading screen and the windows that are built from their INI file, such as the game lobbies, have no template: their stock INI files list their controls.
- The controls that the file in `BasedOn` adds, such as the frame of the windows, are not listed.
- The controls that the code builds only with other settings in `ClientDefinitions.ini`, such as `chkRecordReplays`, are not listed. Neither are the game filters of the CnCNet lobby, which it [builds later](../INISystem.md#controls-that-the-code-builds-later).
