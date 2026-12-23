# Instructions on how to construct the UI using INI files.
> [!NOTE]
> _TODO work in progress_

## Constants
The `[ParserConstants]` section of the `GlobalThemeSettings.ini` file contains constants that can be used in other INI files.

### Predefined System Constants
`RESOLUTION_WIDTH`: the width of the window when it is initialized  
`RESOLUTION_HEIGHT`: the height of the window when it is initialized  

### User Defined Constants

```ini
MY_EXAMPLE_CONSTANT=15
```

The above user-defined or system constants can be used elsewhere as:

```ini
[MyExampleControl]
$X=MY_EXAMPLE_CONSTANT
```
_NOTE: Constants can only be used in [dynamic control properties](#dynamic-control-properties)_

### Data Types

- The `text` use `@` as a line break. To write the real `@` character, use `\@`. Also as INI syntax uses `;` to denote comments, use `\semicolon` to write the real `;` character.
- The `color` use string form `R,G,B` or `R,G,B,A`. All values must be between `0` and `255`. Example: `255,255,255`, `255,255,255,255`.
- The `boolean` string value parses as `true` if it contains one of these symbol as first character: `t`, `y`, `1`, `a`, `e`; and if first symbol is `n`, `f`, `0`, then it parses as `false`. 
- The `integer` type is actually `System.Int32`.
- The `float` type is actually `System.Single`.
- The `N integers` or `N floats` is a `integer` or `float` type values repeated `N` times, but separated with `,` character without spaces e.g., `0,0` or `0.0,0.0` for `2 integers` or `2 floats` respectively.
- The `comma-separated strings` is a string, but separated with `,` character without spaces e.g., `one,two,three`.
<!-- - The `comma separated integers` or `comma separated floats` is a `integer` or `float` type, but separated with `,` character without spaces e.g., `0,0` or `0.0,0.0` respectively. -->

## Control Properties

Below lists basic and dynamic control properties. Ordering of properties is important. If there is a property that relies on the size of a control, the properties must set the size of that control first.

### Basic Control Properties

Basic control properties cannot use constants.
> [!WARNING]
> Do not copy-paste ini-code below without edits because it won't work! It shows only how to work with properties.
> 
> For example,
> - `X` and `Y` are conflict with `Location`,
> - `BackgroundTexture` and `SolidColorBackgroundTexture` conflicts,
> - and many others.

#### [XNAControl](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNAControl.cs)

- Basic class inherited by any other control element.

```ini
[SOMECONTROL]                      ; XNAControl
X=                                 ; integer,    the X location of the control.
Y=                                 ; integer,    the Y location of the control.
Location=                          ; 2 integers, the X and Y location of the control.
Width=                             ; integer,    the Width of the control.
Height=                            ; integer,    the Height of the control.
Size=                              ; 2 integers, the Width and Height of the control.
Text=                              ; text,       the text to display for the control (ex: buttons, labels, etc...).
Visible=true                       ; boolean,    whether or not the control should be visible by default.
Enabled=true                       ; boolean,    whether or not the control can be interacted with by default.
DistanceFromRightBorder=0          ; integer,    the distance of the right edge of this control from 
                                   ;             the right edge of its parent. This control MUST have a parent.
DistanceFromBottomBorder=0         ; integer,    the distance of the bottom edge of this control from the 
                                   ;             bottom edge of its parent. This control MUST have a parent.
FillWidth=0                        ; integer,    this will set the width of this control to fill 
                                   ;             the parent/window MINUS this value, starting from the its X position.
FillHeight=0                       ; integer,    this will set the height of this control to fill 
                                   ;             the parent/window MINUS this value, starting from the its Y position.
DrawOrder=0                        ; integer,    determine the layering order of the control within 
                                   ;             its parent control's list of child controls.
UpdateOrder=0                      ; integer,    determine the layering order of the control within 
                                   ;             its parent control's list of child controls.
RemapColor=255,255,255             ; color,      this will set a theme defined color based.
ControlDrawMode=UniqueRenderTarget ; enum (UniqueRenderTarget | Normal), 
                                   ;             this will set render option to draw control on its own render 
                                   ;             target (`UniqueRenderTarget`) or to draw control on 
                                   ;             the same render target with its parent (`Normal`).
```

#### [XNAIndicator](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNAIndicator.cs)

_(inherits [XNAControl](#XNAControl))_

```ini
[SOMEINDICATOR]            ; XNAIndicator
FontIndex=0                ; integer, the index of font loaded from font list. Default value is `0`.
HighlightColor=255,255,255 ; color,   the text color when cursor above the `XNAIndicator`.
AlphaRate=0.1              ; float,   the indicator's transparency changing rate per 100 milliseconds. 
                           ;          If the indicator is transparent, it'll become non-transparent at this rate. 
```

#### [XNAPanel](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNAPanel.cs)

_(inherits [XNAControl](#XNAControl))_

```ini
[SOMEPANEL]                  ; XNAPanel
BorderColor=196,196,196      ; color,      this will set a border color based.
AlphaRate=0.01               ; float,      the panel's transparency changing rate per 100 milliseconds.
                             ;             If the panel is transparent, it'll become non-transparent at this rate.
BackgroundTexture=           ; string,     loads a texture with the specific file name with suffix.
                             ;             If the texture isn't found from any asset search path,
                             ;             returns a dummy texture.
SolidColorBackgroundTexture= ; color,      this will set background color stretched texture instead of 
                             ;             user defined picture.
DrawBorders=true             ; boolean,    enables or disables borders drawing for control. 
                             ;             Borders enabled by default.
Padding=                     ; 4 integers, css-like panel padding in client window e.g.,
                             ;             `1,2,3,4` where `1` - left, `2` - top, `3` - right, `4` - bottom.
DrawMode=Stretched           ; enum (Tiled | Centered | Stretched), 
                             ;             this will set draw mode for panel.
```

#### [XNAExtraPanel](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientGUI/XNAExtraPanel.cs)

_(inherits [XNAPanel](#XNAPanel))_

```ini
[SOMEEXTRAPANEL]   ; XNAExtraPanel
BackgroundTexture= ; string, same as XNAControl's `BackgroundTexture`.
```

#### [XNATextBlock](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNATextBlock.cs)

_(inherits [XNAPanel](#XNAPanel))_

```ini
[SOMETEXTBLOCK]       ; XNATextBlock
TextColor=196,196,196 ; color, defines text color for text block.
```

#### [XNAMultiColumnListBox](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNAMultiColumnListBox.cs)

_(inherits [XNAPanel](#XNAPanel))_

```ini
[SOMEMULTICOLUMBLISTBOX]         ; XNAMultiColumnListBox
FontIndex=0                      ; integer,        the index of font loaded from font list.
DrawSelectionUnderScrollbar=yes  ; boolean,        enable/disable scroll bar, default value is `true`.
ColumnWidthN=                    ; integer,        the default columns width in pixels. `N` is integer column index.
HeaderHeight=                    ; integer,        the height of every column header in pixels, with the header text centered.
                                 ;                 Defaults to the height of the tallest header.
ColumnX=                         ; string:integer, the column definition. `string` is a column header text. 
                                 ;                 `integer` is a column width in pixels. `X` is an any text.
ListBoxYAttribute:Attrname=Value ; string,         allows setting list box attributes. `Attrname` is column attribute.
                                 ;                 `Value` is column attribute value.
```

#### [XNATrackbar](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNATrackbar.cs)

_(inherits [XNAPanel](#XNAPanel))_

```ini
[SOMETRACKBAR] ; XNATrackbar
MinValue=0     ; integer, the minumum value available for XNATrackbar.
MaxValue=10    ; integer, the maximum value available for XNATrackbar.
Value=0        ; integer, the default value available for XNATrackbar.
ClickSound=    ; string,  loads a sound with the specific file name with suffix as XNATrackbar click sound.
```

#### [XNALabel](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNALabel.cs)

_(inherits [XNAControl](#XNAControl))_

```ini
[SOMELABEL]            ; XNALabel
RemapColor=255,255,255 ; color,    same as XNAControl's `RemapColor`.
TextColor=196,196,196  ; color,    determine color of the text in label.
FontIndex=0            ; integer,  the index of font loaded from font list.
AnchorPoint=0.0,0.0    ; 2 floats, this will set a label's text start drawing point.
TextShadowDistance=0.1 ; float,    the distance between text and its shadow.
TextAnchor=            ; enum (NONE | LEFT | RIGHT | HORIZONTAL_CENTER | TOP | BOTTOM | VERTICAL_CENTER),
                       ;           this will set a text anchor in label draw box.
```

#### [XNAButton](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNAButton.cs)

_(inherits [XNAControl](#XNAControl))_

```ini
[SOMEBUTTON]               ; XNAButton
TextColorIdle=255,255,255  ; color,   the text color when cursor isn't above the button.
TextColorHover=255,255,255 ; color,   the text color when cursor above the button.
HoverSoundEffect=          ; string,  loads a sound with the specific file name with suffix as button hover sound.
ClickSoundEffect=          ; string,  loads a sound with the specific file name with suffix as button click sound.
AdaptiveText=true          ; boolean, specifies how the client should change the start text drawing position 
                           ;          in the button to fill all the free space. Default value is `true`.
AlphaRate=0.01             ; float,   the button's transparency changing rate per 100 milliseconds. 
                           ;          If the button is transparent, it'll become non-transparent at this rate. 
FontIndex=0                ; integer, the index of loaded from font list.
IdleTexture=               ; string,  loads a texture with the specific file name with suffix as button idle texture.
HoverTexture=              ; string,  loads a texture with the specific file name with suffix as button hover texture.
TextShadowDistance=0.1     ; float,   the distance between text and its shadow.
```

#### [XNAClientButton](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientGUI/XNAClientButton.cs)

_(inherits [XNAButton](#XNAButton))_

```ini
[SOMECLIENTBUTTON] ; XNAClientButton
MatchTextureSize=  ; boolean, the button's width and height will match its texture properties. 
ToolTip=           ; text,    the tooltip for button.
```

#### [XNAClientToggleButton](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientGUI/XNAClientToggleButton.cs)

_(inherits [XNAButton](#XNAButton))_

```ini
[SOMECLIENTTOGGLEBUTTON] ; XNAClientToggleButton
CheckedTexture=          ; string, loads a texture with the specific file name with suffix as toggle button checked texture.
UncheckedTexture=        ; string, loads a texture with the specific file name with suffix as toggle button unchecked texture.
CheckedHoverTexture=     ; string, optional, the hover texture when checked.
UncheckedHoverTexture=   ; string, optional, the hover texture when unchecked.
ToolTip=                 ; text, the tooltip for toggle button.
```

#### [XNALinkButton](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientGUI/XNALinkButton.cs)

_(inherits [XNAClientButton](#XNAClientButton))_

```ini
[SOMELINKBUTTON] ; XNALinkButton
URL=             ; string, the URL-link for OS Windows.
UnixURL=         ; string, the URL-link for Unix-like OS.
Arguments=       ; string, the arguments separated with space for URL-link.
```

#### [XNACheckbox](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNACheckBox.cs)

_(inherits [XNAControl](#XNAControl))_

```ini
[SOMECHECKBOX]             ; XNACheckbox
FontIndex=0                ; integer, the index of font loaded from font list.
IdleColor=196,196,196      ; color,   the the text color when cursor isn't above the checkbox.
HighlightColor=255,255,255 ; color,   the text color when cursor above the checkbox.
AlphaRate=0.1              ; float,   the checkbox's transparency changing rate per 100 milliseconds. 
                           ;          If the checkbox is transparent, it'll become non-transparent at this rate. 
AllowChecking=true         ; boolean, the allows user to check/uncheck checkbox.
Checked=true               ; boolean, the default checkbox status.
```

#### [XNAClientCheckbox](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientGUI/XNAClientCheckBox.cs)

_(inherits [XNACheckBox](#XNACheckbox))_

```ini
[SOMECLIENTCHECKBOX] ; XNAClientCheckbox
ToolTip=             ; text, the tooltip for checkbox.
```

#### [XNADropDown](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNADropDown.cs)

_(inherits [XNAControl](#XNAControl))_

```ini
[SOMEDROPDOWN]                  ; XNADropDown
OpenUp=false                    ; boolean, defines open/close default status.
DropDownTexture=                ; string,  loads a texture with the specific file name with suffix as 
                                ;          texture when dropdown closed.
DropDownOpenTexture=            ; string,  loads a texture with the specific file name with suffix as 
                                ;          texture when dropdown opened.
ItemHeight=17                   ; integer, the height of each dropdown item in pixels.
ClickSoundEffect=               ; string,  loads a sound with the specific file name with suffix as 
                                ;          dropdown click sound.
FontIndex=0                     ; integer, the index of font loaded from font list.
BorderColor=196,196,196         ; color,   the color for dropdown's border line when it open.
FocusColor=64,64,64             ; color,   the color for dropdown item when cursore above it.
BackColor=0,0,0                 ; color,   the background color dropdown when it open.
DisabledItemColor=169,169,169   ; color,   the color for disabled dropdown item.
OptionX=                        ; string,  the text option for dropdown. `X` is an any text that helps to 
                                ;          describe this option e.g., `Option_FirstOption`.
; Option_FirstOption=1
; Option_SecondOption=two
; Option_ThirdOption=33333
```

#### [XNAClientDropDown](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientGUI/XNAClientDropDown.cs)

_(inherits XNADropDown)_

```ini
[SOMECLIENTDROPDOWN] ; XNAClientDropDown
ToolTip=            ; text, tooltip for dropdown.
```

#### [XNAClientColorDropDown](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientGUI/XNAClientColorDropDown.cs)

_(inherits XNAClientDropDown)_

```ini
[SOMECOLORDROPDOWN] ; XNAClientColorDropDown
ItemsDrawMode=TextAndIcon         ; enum (Text | Icon | TextAndIcon),
                                  ; this will set what combination of texture and text should client use.
RandomColorTexture=randomicon.png ; string, the file to load as texture for random color.
DisabledItemTexture=              ; string, the file to load as texture for disabled items, defaults to texture generated from disabled item color
ColorTextureHeight=               ; int, color icon height in pixels. Defaults to about the item height, or to fill the drop-down in Icon mode.
ColorTextureWidth=                ; int, color icon width in pixels. Defaults to about the item height, or to fill the drop-down in Icon mode.
```


#### [XNATabControl](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNATabControl.cs)

_(inherits [XNAControl](#XNAControl))_

```ini
[SOMETABCONTROL]              ; XNATabControl
RemapColor=255,255,255        ; color,   the tab text color.
TextColor=255,255,255         ; color,   the tab text color.
TextColorDisabled=169,169,169 ; color,   the color for disabled tab.
RemoveTabIndexN=false         ; boolean, `N` is `integer` equivalent of tab index.

; RemoveTabIndex0=true
```

#### [XNATextBox](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNATextBox.cs)

_(inherits [XNAControl](#XNAControl))_

```ini
[SOMETEXTBOX]                ; XNATextBox
MaximumTextLength=2147483647 ; integer, set maximum input string length.
```

#### [XNASuggestionTextBox](https://github.com/Rampastring/Rampastring.XNAUI/blob/master/XNAControls/XNASuggestionTextBox.cs)

_(inherits [XNATextBox](#XNATextBox))_

```ini
[SOMESUGGESTIONTEXTBOX] ; XNASuggestionTextBox
Suggestion=             ; string, set default background text when no text has typed.
```

### Basic Control Property Examples

```ini
[lblExample]
X=100
Y=100
Text=Text Sample
ToolTip=Big and beautiful tooltip@that help to undestand lblExample.
TextColor=255,255,255
Size=100,100
Visible=yes
Enabled=false
DistanceFromRightBorder=10
DistanceFromLeftBorder=10
FillWidth=10
FillHeight=10
```

### Special Controls & Their Properties

Some controls are only available under specific circumstances.

#### CoopBriefingBox

```ini
; GameLobbyBase.ini

[MapPreviewBox_CoopBriefingBox]
FontIndex=0
```

#### MapPreviewBox

```ini
; GameLobbyBase.ini

[MapPreviewBox]
CornerButtonLayout=Row          ; Row, Column or None. How the favorite and extra icons toggle buttons in the top-right corner are arranged.
                                ; None leaves them where their own sections put them.
```

The corner buttons are [XNAClientToggleButton](#XNAClientToggleButton)s. Checked means the map is a favorite, or the extra icons are shown.

```ini
; GameLobbyBase.ini

[MapPreviewBox_btnToggleFavoriteMap]
Width=18
Height=18
CheckedTexture=favActive.png
UncheckedTexture=favInactive.png
CheckedHoverTexture=favActive_c.png
UncheckedHoverTexture=favInactive_c.png
ToolTip=Toggle Favorite Map

[MapPreviewBox_btnToggleExtraTextures]
Width=18
Height=18
CheckedTexture=pvTexturesActive.png
UncheckedTexture=pvTexturesInactive.png
CheckedHoverTexture=pvTexturesActive_c.png
UncheckedHoverTexture=pvTexturesInactive_c.png
ToolTip=Toggle Extra Icons
```

Positions are relative to the map preview box and are only kept with `CornerButtonLayout=None`.

#### MultiplayerGameLobby Controls

Following controls are only available as children of `MultiplayerGameLobby` and derived controls.

##### chkAutoLaunch

_(type [XNAClientCheckBox](#XNAClientCheckBox), optional)_

Host-only "Auto Launch" checkbox for the CnCNet game lobby. When the host enables it, the game launches automatically once the game room has the players it is waiting for and all players are ready, locking the room first if needed and going through the same validation as a manual "Launch Game" click. The number of players waited for is the player limit of the room; spectators do not count towards it. If the selected map enforces its maximum player count (see `EnforceMaxPlayers`) and that count is lower, it is waited for instead, and auto-launch keeps waiting while there are more players than that in the room until a player leaves or becomes a spectator, or the host selects a map that fits. The host is told how many players auto-launch is waiting for when it is turned on and whenever that number changes. After the host selects a map, auto-launch waits 5 seconds before starting the game, so that players who do not have the map can report it; each further map change restarts the wait. The host is notified with a sound and a flash of the client window if the room fills up without reaching that number, if there are more players than the map allows, or if the launch does not go through. The inactivity check of the host is suspended while auto-launch is on. The checkbox disarms itself on each launch attempt and whenever a game starts, so the host must enable it again for another automatic launch. The control is optional: themes that do not declare it simply do not expose the feature. It is hidden in LAN lobbies, which have no configurable player limit.

To enable the feature, declare the control in the `[MultiplayerGameLobby]` section of `MultiplayerGameLobby.ini` (the number may vary depending on your configuration) and add a section for it. `chkAutoLaunch` is only shown to the host while `chkAutoReady` is only shown to other players, so the two controls may share a position:

```ini
[MultiplayerGameLobby]
$CCMP08=chkAutoLaunch:XNAClientCheckBox

[chkAutoLaunch]
Text=Auto Launch
ToolTip=Automatically launch the game when the room is full and all players are ready.
$X=getX(chkAutoReady)
$Y=getY(chkAutoReady)
```

#### GameLobbyBase Controls

Following controls are only available as children of `GameLobbyBase` and derived controls.

##### [GameSessionCheckBox](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Generic/GameSessionCheckBox.cs)

_(inherits [XNAClientCheckBox](#XNAClientCheckBox))_

Game option checkbox for the game lobby. Supports broadcasting game options to the CnCNet lobby and displaying them in the game list and filters.

```ini
[SOMEGAMESESSIONCHECKBOX]                  ; GameSessionCheckBox
SpawnIniOption=                            ; string,  spawn INI option to set when checked/unchecked.
EnabledSpawnIniValue=True                  ; string,  spawn INI value when checkbox is checked. Defaults to `True`.
DisabledSpawnIniValue=False                ; string,  spawn INI value when checkbox is unchecked. Defaults to `False`.
CustomIniPath=                             ; string,  custom INI path for map-specific settings.
Reversed=false                             ; boolean, reverse the checkbox behavior.
Checked=false                              ; boolean, initial checked state.
MapScoringMode=Irrelevant                  ; enum (Irrelevant | DenyWhenChecked | DenyWhenUnchecked),
                                           ;          controls whether the setting affects map scoring.
BroadcastToLobby=false                     ; boolean, include this checkbox in the GAME broadcast to CnCNet lobby.
ShowInGameList=false                       ; boolean, show icon/text in the game list.
ShowInGameListOnRight=false                ; boolean, show icon on the right side of the game list. Only applies if 
                                           ;          `ShowInGameList` is `true`.
ShowInGameInformationPanel=false           ; boolean, show icon/text in the game information panel.
ShowInGameInformationPanelAsIconOnly=false ; boolean, show only the icon in the game information panel. Only applies if 
                                           ;          `ShowInGameInformationPanel` is `true`.
ShowIconInGameLobby=false                  ; boolean, show icon in the game lobby control.
ShowInFilters=false                        ; boolean, show this setting in the filters panel for game filtering.
EnabledIcon=                               ; string,  texture name for the icon when setting is enabled.
DisabledIcon=                              ; string,  texture name for the icon when setting is disabled.
SortOrder=0                                ; integer, display order for icons in GameInformationPanel and GameListBox. 
                                           ;          Lower values appear first.
```

##### [CampaignCheckBox](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Campaign/CampaignCheckBox.cs)

_(inherits [GameSessionCheckBox](#GameSessionCheckBox))_

Use this control type for campaign checkboxes in `CampaignSelector.ini`. Inherits all properties from `GameSessionCheckBox`. Additional properties for this control type are shown below.

```ini
[SOMECAMPAIGNCHECKBOX]                  ; CampaignCheckBox
ResetToDefaultOnGameExit=false          ; boolean, reset the checkbox to default value when the game exits.
```

##### [GameLobbyCheckBox](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Multiplayer/GameLobby/GameLobbyCheckBox.cs)

_(inherits [GameSessionCheckBox](#GameSessionCheckBox))_

Use this control type for game lobby checkboxes in `GameLobbyBase.ini`. Inherits all properties from `GameSessionCheckBox`.

##### [GameSessionDropDown](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Generic/GameSessionDropDown.cs)

_(inherits [XNAClientDropDown](#XNAClientDropDown))_

Game option dropdown for the game lobby. Supports broadcasting game options to the CnCNet lobby and displaying them in the game list and filters.

```ini
[SOMEGAMESESSIONDROPDOWN]                  ; GameSessionDropDown
Items=                                     ; comma-separated strings,
                                           ;          comma-separated list of item values for the dropdown.
ItemLabels=                                ; comma-separated strings,
                                           ;          optional comma-separated list of display labels for items.
SpawnIniOption=                            ; string,  spawn INI option to set based on selected item.
DefaultIndex=0                             ; integer, default selected item index.
DataWriteMode=STRING                       ; enum (STRING | INDEX | BOOLEAN | MAPCODE),
                                           ;          determines how the value is written to spawn INI.
OptionName=                                ; string,  display name for this option.
BroadcastToLobby=false                     ; boolean, include this dropdown in the GAME broadcast to CnCNet lobby.
ShowInGameList=false                       ; boolean, show icon/text in the game list.
ShowInGameListOnRight=false                ; boolean, show icon on the right side of the game list. Only applies if 
                                           ;          `ShowInGameList` is `true`.
ShowInGameInformationPanel=false           ; boolean, show icon/text in the game information panel.
ShowInGameInformationPanelAsIconOnly=false ; boolean, show only the icon in the game information panel. Only applies if 
                                           ;          `ShowInGameInformationPanel` is `true`.
ShowIconInGameLobby=false                  ; boolean, show icon in the game lobby control.
ShowInFilters=false                        ; boolean, show this setting in the filters panel for game filtering.
Icons=                                     ; comma-separated strings,
                                           ;          texture names for the icons for each dropdown option. Should match the 
                                           ;          number of items.
SortOrder=0                                ; integer, display order for icons in GameInformationPanel and GameListBox. 
                                           ;          Lower values appear first.
```

##### [CampaignDropDown](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Campaign/CampaignDropDown.cs)

_(inherits [GameSessionDropDown](#GameSessionDropDown))_

Use this control type for campaign dropdowns in `CampaignSelector.ini`. Inherits all properties from `GameSessionDropDown`.

##### [GameLobbyDropDown](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Multiplayer/GameLobby/GameLobbyDropDown.cs)

_(inherits [GameSessionDropDown](#GameSessionDropDown))_

Use this control type for game lobby dropdowns in `GameLobbyBase.ini`. Inherits all properties from `GameSessionDropDown`.

#### XNAOptionsPanel Controls

Following controls are only available as children of `XNAOptionsPanel` and derived controls. They can use dynamic control properties if the options window has its own INI file, see [Dynamic Control Properties in Other Windows](#dynamic-control-properties-in-other-windows).

##### [SettingCheckBox](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DTAConfig/Settings/SettingCheckBox.cs)

_(inherits [XNAClientCheckBox](#XNAClientCheckBox))_

```ini
[SOMESETTINGCHECKBOX]            ; SettingCheckBox
DefaultValue=false               ; boolean, default state of the checkbox. Value of `Checked` will be used 
                                 ;          if it is set and this isn't. Otherwise defaults to `false`.
SettingSection=CustomSettings    ; string,  name of the section in settings INI the setting is saved to. 
SettingKey=                      ; string,  name of the key in settings INI the setting is saved to. 
                                 ;          Defaults to `CONTROLNAME_Value` if `WriteSettingValue` is set, 
                                 ;          otherwise `CONTROLNAME_Checked`.
WriteSettingValue=true           ; boolean, enable to write a specific string value to setting INI key 
                                 ;          instead of the checked state of the checkbox. Defaults to `false`.
EnabledSettingValue=             ; string,  value to write to setting INI key if `WriteSettingValue` 
                                 ;          is set and checkbox is checked.
DisabledSettingValue=            ; string,  value to write to setting INI key if `WriteSettingValue` 
                                 ;          is set and checkbox is not checked.
RestartRequired=false            ; boolean, whether or not this setting requires restarting the client to apply. 
ParentCheckBoxName=              ; string,  name of a `XNAClientCheckBox` control to use as a parent checkbox 
                                 ;          that is required to either be checked or unchecked, depending on value 
                                 ;          of ParentCheckBoxRequiredValue for this checkbox to be enabled. 
                                 ;          Only works if name can be resolved to an existing control belonging
                                 ;          to same parent as current checkbox.
ParentCheckBoxRequiredValue=true ; boolean, state required from the parent checkbox for this one to be enabled.
```

##### [FileSettingCheckBox](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DTAConfig/Settings/FileSettingCheckBox.cs)

_(inherits [XNAClientCheckBox](#XNAClientCheckBox))_

```ini
[SOMEFILESETTINGCHECKBOX]        ; FileSettingCheckBox
DefaultValue=false               ; boolean, default state of the checkbox. Value of `Checked` 
                                 ;          will be used if it is set and this isn't. Otherwise defaults to `false`.
SettingSection=                  ; string,  name of the section in settings INI the setting is saved to.
                                 ;          Defaults to `CustomSettings`.
SettingKey=                      ; string,  name of the key in settings INI the setting is saved to.
                                 ;          Defaults to `CONTROLNAME_Value` if `WriteSettingValue` is set,
                                 ;          otherwise `CONTROLNAME_Checked`.
RestartRequired=false            ; boolean, whether or not this setting requires restarting the client to apply. 
ParentCheckBoxName=              ; string,  name of a `XNAClientCheckBox` control to use as a parent checkbox that 
                                 ;          is required to either be checked or unchecked, depending on value of 
                                 ;          `ParentCheckBoxRequiredValue` for this checkbox to be enabled. 
                                 ;          Only works if name can be resolved to an existing control belonging
                                 ;          to same parent as current checkbox.
ParentCheckBoxRequiredValue=true ; boolean, state required from the parent checkbox for this one to be enabled.
CheckAvailability=false          ; boolean, if set, whether or not the checkbox can be (un)checked depends on if 
                                 ;          the files to copy are actually present.
ResetUnavailableValue=false      ; boolean, if set together with `CheckAvailability`, checkbox set to a value that 
                                 ;          is unavailable will be reset back to `DefaultValue`.
EnabledFileN=                    ; comma-separated strings, 
                                 ;          files to copy if checkbox is checked.
                                 ;          `N` starts from 0 and is incremented by 1 until no value is found. 
                                 ;          Expects 2-3 comma-separated strings in following format: 
                                 ;          source path relative to game root folder, destination path 
                                 ;          relative to game root folder and a file operation option 
                                 ;          (see #appendix-file-operation-options).
DisabledFileN=                   ; comma-separated strings, 
                                 ;          files to copy if checkbox is not checked. 
                                 ;          `N` starts from 0 and is incremented by 1 until no value is found. 
                                 ;          Expects 2-3 comma-separated strings in following format: 
                                 ;          source path relative to game root folder, destination path
                                 ;          relative to game root folder and a file operation option 
                                 ;          (see #appendix-file-operation-options).
```

##### [SettingDropDown](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DTAConfig/Settings/SettingDropDown.cs)

_(inherits [XNAClientDropDown](#XNAClientDropDown))_

```ini
[SOMESETTINGDROPDOWN]  ; SettingDropDown
Items=                 ; comma-separated strings,
                       ;          comma-separated list of strings to include as items to display on the dropdown control.
DefaultValue=0         ; integer, default item index of the dropdown.
SettingSection=        ; string,  name of the section in settings INI the setting is saved to. Defaults to `CustomSettings`.
SettingKey=            ; string,  name of the key in settings INI the setting is saved to. Defaults to `CONTROLNAME_Value` 
                       ;          if `WriteSettingValue` is set, otherwise `CONTROLNAME_SelectedIndex`.
WriteItemValue=false   ; boolean, enable to write selected item value to the setting INI key instead of the 
                       ;          checked state of the checkbox.
RestartRequired=true   ; boolean, whether or not this setting requires restarting the client to apply.
```

##### [FileSettingDropDown](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DTAConfig/Settings/FileSettingDropDown.cs)

_(inherits [XNAClientDropDown](#XNAClientDropDown))_

```ini
[SOMEFILESETTINGDROPDOWN]            ; FileSettingDropDown
Items=                               ; comma-separated strings,
                                     ;          comma-separated list of strings to include as items
                                     ;          to display on the dropdown control.
DefaultValue=0                       ; integer, default item index of the dropdown.
SettingSection=CustomSettings        ; string,  name of the section in settings INI the setting is saved to.
SettingKey=CONTROLNAME_SelectedIndex ; string,  name of the key in settings INI the setting is saved to. 
RestartRequired=false                ; boolean, whether or not this setting requires restarting the client to apply.
ResetUnavailableValue=false          ; boolean, determines if the client would adjust the setting value automatically
                                     ;          if the current value becomes unavailable.
ItemXFileN=                          ; comma-separated strings, 
                                     ;          files to copy when dropdown item `X` is selected. 
                                     ;          `N` starts from 0 and is incremented by 1 until no value is found. 
                                     ;          Expects 2-3 comma-separated strings in following format: 
                                     ;          source path relative to game root folder,
                                     ;          destination path relative to game root folder and a file operation option 
                                     ;          (see #appendix-file-operation-options).
```

##### Appendix: File Operation Options

Valid file operation options available for files defined for `FileSettingCheckBox` and `FileSettingDropDown` are as follows:

- `AlwaysOverwrite`: Always overwrites the destination file with source file.
- `OverwriteOnMismatch`: Overwrites the destination file with source file only if they are different.
- `DontOverwrite`: Never overwrites the destination file with source file if destination file is already present.
- `KeepChanges`: Carries over the destination file with any changes manually made to by caching the file if deleted by disabling the option and then re-enabling it.
- `AlwaysOverwrite_LinkAsReadOnly`: Try to make a hard link (will look the same as the file but the content of the file will be shared) to the source file (copies the file as a fallback if the linking fails). Recommended to use with any binary source files such as `opengl32.dll`, `d3d9.dll`, `dxgi.dll` and not recommended to use with text files. While link is established, source file and target file has property `Read-only` which protects original file and created link from edits.

### Dynamic Control Properties

Dynamic Control Properties CAN use constants.

```ini
$X=10            ; integer, the X location of the control  
$Y=20            ; integer, the Y location of the control  
$Width=50        ; integer, the Width of the control  
$Height=10       ; integer, the Height of the control  
$TextAnchor=LEFT ; enum (NONE | LEFT | RIGHT | HORIZONTAL_CENTER | TOP | BOTTOM | VERTICAL_CENTER | CENTER),
                 ;          this will set a text anchor in label draw box.
$AnchorPoint=0,0 ; 2 integers, labels only, the point that $TextAnchor uses. Write it after $TextAnchor.
                 ;          Without it, a label with a $TextAnchor jumps to the upper left corner of
                 ;          its parent when its text changes.
$CC00=           ; name:type, declares a child of this control, e.g. $CC00=lblExample:XNALabel.
$LeftClickAction=Disable ; a click on the control disables the window. Disable is the only value.
NextControl=     ; string, text boxes only, the control that gets the focus with Tab.
PreviousControl= ; string, text boxes only, the control that gets the focus with Shift+Tab.
```

Dynamic control properties can use the position and the size of other controls: `getX(name)`, `getY(name)`, `getWidth(name)`, `getHeight(name)`, `getRight(name)` and `getBottom(name)`. `$Self` is the control of the section, and `$ParentControl` is its parent. Other names are looked up in the whole window, so keep the names that expressions use unique in the window.

Expressions can use `+`, `-`, `*`, `/` and parentheses. There is no operator precedence: `*` and `/` apply to everything before them and everything after them. Use only one of them in an expression, at its end, for example `(getWidth($ParentControl) - getWidth($Self)) / 2` or `getWidth($ParentControl) - 12 - (getWidth($Self) / 2)`.

- Windows that inherit the `INItializableWindow` class, such as the game lobbies, read the keys of each section in order. A `$CC` key creates its control and reads its section before the next key is read.
- Other windows read dynamic control properties from their own INI file only. See [Dynamic Control Properties in Other Windows](#dynamic-control-properties-in-other-windows).

### Dynamic Control Property Examples

```ini
[lblExample]
$X=100
$X=MY_X_CONSTANT
$Y=100
$Y=MY_Y_CONSTANT
$Width=100
$Width=MY_WIDTH_CONSTANT
$Height=100
$Height=MY_HEIGHT_CONSTANT
```

### Dynamic Control Properties in Other Windows

Windows that are built in code, such as the main menu, the options window and the LAN lobby, read dynamic control properties since 3.0.1.

- They read them only from their own INI file, `<WindowName>.ini`, in the theme folder or in the `Resources` folder, including what the file takes in through `BasedOn` and `$BaseSection`. A window that uses `GenericWindow.ini` because it has no file of its own reads no dynamic control properties.
- The order is:
  1. the basic properties of the window's section, or of `[GenericWindow]` if the file has no section for the window;
  2. `$X`, `$Y`, `$Width` and `$Height` of the window's section;
  3. `[ExtraControls]` and the basic properties of the other controls, children before their parents;
  4. the dynamic properties of the window and its controls, parents before their children. The keys of step 2 are evaluated again from the values after step 1, so `$Width=getWidth($Self) + 100` adds 100 once;
  5. `NextControl` and `PreviousControl` of text boxes.
- In step 4, controls with the same parent are read in the order in which the code has added them, not in the order of the file. An expression that names a control which is read later uses the position and the size that this control has before its dynamic properties, without an error. To read a control earlier, name it in a `$CC` key of its parent's section, as `btnOptions` in the example below.
- Basic properties that place a control inside its parent, such as `DistanceFromRightBorder` and `FillHeight`, use the dynamic size of the window, but not the dynamic size of their own control. Use an expression for that.
- A window's own INI file replaces `GenericWindow.ini`, and a section for the window replaces `[GenericWindow]`. To keep the properties of both, add `BasedOn=GenericWindow.ini` to `[INISystem]` and `$BaseSection=GenericWindow` to the section. `$BaseSection` does nothing if the file has no `[GenericWindow]`, its own or from `BasedOn`.
- `BasedOn` looks in the folder of the INI file. In a theme folder without its own `GenericWindow.ini`, write `BasedOn=../GenericWindow.ini`. In the `Resources` folder, `BasedOn=$THEME_DIR$/GenericWindow.ini,GenericWindow.ini` takes the file of the theme first, if the theme has one, and what that file lacks from `Resources`.
- A `$CC` key with the name of a control that the code has built reads that control's dynamic properties at that point instead of creating a second control. The type must be the control's type or a type that it inherits.
- `[ExtraControls]` (`0=name:Type`) works as before. `[$ExtraControls]` is read by `INItializableWindow` only.
- A window inside another window, such as the game creation window inside the CnCNet lobby, reads its own INI file.
- The options panels, such as `[DisplayOptionsPanel]`, read dynamic control properties from `OptionsWindow.ini`. `$ParentControl` in the section of a panel is the options window, and `$LeftClickAction=Disable` disables the options window.
- Code that moves a window after it has read its INI file, for example to center it on the screen, still wins.
- An error in a dynamic control property stops the client with a message that names the INI file, the section and the key.

```ini
; LANLobby.ini in the Resources folder
[INISystem]
BasedOn=GenericWindow.ini    ; the frame of the window and [GenericWindow]

[LANLobby]
$BaseSection=GenericWindow   ; needs BasedOn=GenericWindow.ini
$Width=RESOLUTION_WIDTH - 64

[btnMainMenu]
$Width=200
$X=getWidth($ParentControl) - getWidth($Self) - 12 ; instead of DistanceFromRightBorder=12

; MainMenu.ini
[MainMenu]
$CC00=btnOptions:XNAClientButton ; built by the code, reads [btnOptions] now
$CC01=lblNote:XNALabel           ; not built by the code, creates the label

[btnOptions]
$Y=getBottom(btnLan) + 20

[lblNote]
Text=Have fun!
$X=getRight(btnOptions) + 10
$Y=getY(btnOptions)
```

### Controls That the Code Builds Later

Some controls are built after their window has read its INI file. Since 3.0.1, they read their sections from that file when they are built. In an `INItializableWindow` a control reads its own section; in other windows it reads its section and those of its descendants.

- `btnChangeTunnel` in `GameLoadingLobby.ini`, or `GenericWindow.ini`.
- `icon<name>Filter`, `lbl<name>Filter`, `dd<name>Filter`, `dividerGameOptionFiltersTop` and `dividerGameOptionFiltersBottom` in `CnCNetLobby.ini`, when the game filters are first opened. `<name>` is the name of the game lobby check box or drop-down, for example `ddchkShortGameFilter`.
- `mapContextMenu`, `searchContextMenu` and `loadSaveGameOptionsMenu` in the INI files of the game lobbies.
- `playerStatusIndicator0` to `playerStatusIndicator7` in `CnCNetGameLobby.ini` and `LANGameLobby.ini`.
- `MapSharingConfirmationPanel` and `GlobalContextMenu` in `CnCNetGameLobby.ini`.
- `lblGameInProgress` in `GameInProgressWindow.ini`, or `GenericWindow.ini`.

Other sections of the window cannot name these controls in expressions or `$CC` keys, because the controls do not exist yet. The sections of the game filters can name every filter: they are read one filter after the other, in each the icon first, then the label and the drop-down. An error in the sections of the game filters shows when the filters are first opened. Controls that the code builds again each time the data changes, such as list items and the option icons of the game information panel, read no INI file.

## Window Properties

Children of [XNAWindow](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientGUI/XNAWindow.cs) that define their own properties.

### [LoadingScreen](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Generic/LoadingScreen.cs)

```ini
; LoadingScreen.ini
[LoadingScreen]
RandomBackgroundTextures=  ; comma-separated list of strings,
                           ; paths of files to use randomly as BackgroundTexture
```

### Panels Outside Windows

Since 3.0.1, these panels read an INI file of their own, from the theme folder or the `Resources` folder, with basic and dynamic control properties. The client ships none of these files. There is no `[ExtraControls]` section and no `GenericWindow.ini` fallback; use `$CC` keys to add controls.

```ini
; TopBar.ini
[TopBar]                         ; controls: btnMainButton, btnCnCNetLobby, btnPrivateMessages, btnOptions,
                                 ; btnLogout, lblTime, lblDate, lblConnectionStatus, and with
                                 ; DisplayPlayerCountInTopBar=true also lblCnCNetStatus, lblCnCNetPlayerCount

; ChoiceNotificationBox.ini
[ChoiceNotificationBox]          ; the game invitation box, read when an invitation arrives
                                 ; controls: lblHeader, gameIconPanel, lblSender, lblChoiceText,
                                 ; affirmativeButton, negativeButton

; PrivateMessageNotificationBox.ini
[PrivateMessageNotificationBox]  ; controls: lblHeader, linePanel, lblHint, gameIconPanel, lblSender, lblMessage

; GameInProgressOverlay.ini
[GameInProgressOverlay]          ; contains the GameInProgressWindow window, which reads its own file
```

- These panels have no parent, so their own sections cannot use `$ParentControl`. Use `RESOLUTION_WIDTH` and `RESOLUTION_HEIGHT` instead.
- The top bar and both boxes slide in from above the screen, so `Y` and `$Y` in their own sections have no effect.
- The top bar centers `lblConnectionStatus` each time the status changes, unless the label has a `TextAnchor`. Such a label needs an `AnchorPoint` too.
- The code sets the texts of the time, date, status, sender and message labels, and the background of `gameIconPanel`, at run time.

### Which INI File Configures Which Window

Windows without a file of their own read `GenericWindow.ini`. The stock client has no file for the windows marked with `*`. [INITemplates](INITemplates/README.md) has templates for the windows and panels that are built in code, with their controls and the stock layout.

- Built from their INI file (`INItializableWindow`): `SkirmishLobby.ini`, `CnCNetGameLobby.ini` and `LANGameLobby.ini` (`[MultiplayerGameLobby]`), `CampaignTagSelector.ini`.
- Built in code, then read their own INI file: `LoadingScreen.ini`, `PrivacyNotification.ini`*, `MainMenu.ini`, `OptionsWindow.ini` (with the options panels), `HotkeyConfigurationWindow.ini`*, `StatisticsWindow.ini`, `ExtrasWindow.ini`, `GameLoadingWindow.ini`* (with `[ReplaysPanel]`), `CampaignSelector.ini`, `CheaterScreen.ini`, `UpdateQueryWindow.ini`*, `ManualUpdateQueryWindow.ini`*, `UpdateWindow.ini`*, `MessageBox.ini`*, `GameInProgressWindow.ini`*, `LANLobby.ini` and `CnCNetLobby.ini` (with `[panelGameInformation]`, and the game filters in the CnCNet lobby), `LANGameCreationWindow.ini`*, `CnCNetLoginWindow.ini`*, `GameCreationWindow.ini`* and `GameCreationWindow_Advanced.ini`*, `PasswordRequestWindow.ini`*, `PrivateMessagingWindow.ini`*, `GameLobbySettingsWindow.ini`*, `TunnelSelectionWindow.ini`*, `LoadOrSaveGameOptionPresetWindow.ini`*, `GameLoadingLobby.ini`* (CnCNet and LAN).
- Panels with their own INI file: see [Panels Outside Windows](#panels-outside-windows).
- Not configurable: the tunnel negotiation status panel, the darkening panels behind windows, the rows of the team start mapping panel, the start location indicators of the map preview, column headers and tooltips.

### Controls Named in 3.0.1

These controls had no name before 3.0.1, so no INI section could reach them.

- `lblMessageBoxCaption`, `pnlMessageBoxLine`, `lblMessageBoxDescription` in message boxes.
- `btnCancelUpdate` in the update window.
- `btnCancelPreset` in the game option preset window.
- `panelPlayers` in the game loading lobbies.
- `mclbRecentPlayerList` in the private messaging window. Its lists are now `mclbRecentPlayerList_lb0` to `mclbRecentPlayerList_lb2` instead of `_lb0` to `_lb2`.
- `lblGameInfoTitle`, `lblGameInfoGameMode`, `lblGameInfoMap`, `lblGameInfoHost`, `lblGameInfoPing`, `lblGameInfoVersion`, `lblGameInfoSkillLevel`, `lblGameInfoPlayers`, `lblGameInfoPlayerName0` to `lblGameInfoPlayerName7`, `pnlGameInfoIconLegend` and `pnlGameInfoGameOptions` in the game information panel of the LAN and CnCNet lobbies. The code sets their texts, their visibility and the position of the panel when a game is selected.
- `dividerGameOptionFiltersTop`, `dividerGameOptionFiltersBottom` in the game filters of the CnCNet lobby.
- `GameInProgressOverlay` and `lblGameInProgress`.

## [CampaignSelector](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Campaign/CampaignSelector.cs)

### Mission Properties

The following keys are supported in mission sections in `Battle.ini` and in `[ClientMissionConfig]` sections of custom mission map files:

```ini
[MISSION_SECTION]                    ; Mission
CD=0                                 ; integer, CD number.
Side=0                               ; integer, side index for the mission.
Scenario=                            ; string,  relative path to the map file.
Description=Undefined mission        ; string,  mission display name. Supports localization.
SideName=                            ; string,  mission icon asset prefix, not a full path.
                                     ;          The client appends `icon.png` when loading it
                                     ;          (for example, `SideName=GDI` loads `GDIicon.png`).
LongDescription=                     ; string,  mission description text. Supports localization
                                     ;          and line breaks via `@`.
FinalMovie=none                      ; string,  movie to play after mission completion.
RequiredAddon=false                  ; boolean, whether the mission requires the expansion.
Enabled=true                         ; boolean, whether the mission is selectable.
BuildOffAlly=false                   ; boolean, whether the player can build off ally structures.
PlayerAlwaysOnNormalDifficulty=false ; boolean, forces the human player to Normal difficulty
                                     ;          regardless of the difficulty slider.
Tags=                                ; comma-separated strings, tags for filtering in the campaign
                                     ;          tag selector. Custom missions always get the "CUSTOM" tag.
PreviewImage=                        ; string,  path relative to `Resources/Mission Previews/`
                                     ;          for the mission preview image.
```

### Custom Mission Map Files

Custom mission `.map` files placed in the `CustomMissionPath` directory (see [ClientDefinition](#ClientDefinition)) are scanned for two INI sections:

- **`[ClientMissionConfig]`** — **required** for the map to be recognized as a custom mission. Supports the client-facing keys from [Mission Properties](#mission-properties), except that for custom missions `Scenario` is derived from the `.map` filename/path and `Tags` is always set to `CUSTOM`.
- **`[GameMissionConfig]`** — **optional**. Key-value pairs are written to `spawn.ini` at launch time. Used for loading screen configuration and other engine-level settings.

```ini
; In a custom mission .map file

[ClientMissionConfig]
Description=My Custom Mission
Side=0
Enabled=true

[GameMissionConfig]
; Optional. Written to spawn.ini at launch.
; If loading screen keys are present, ReadMissionSection=Yes is set in spawn.ini.
```

If `[GameMissionConfig]` is not present or does not specify loading screen keys, the client automatically looks for `.shp` and `.pal` supplement files as fallback loading screen assets. 

Note, supplemental mission files must be configured in `ClientDefinitions.ini` using `CustomMissionPath` together with `CustomMissionSupplementFileNExtension` and `CustomMissionSupplementFileNCopyAs` as sequential `(extension, copy-as filename)` pairs, where `N` refers to a sequential number.

### [pnlMissionPreview](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Campaign/CampaignSelector.cs)

_(inherits [XNAPanel](#XNAPanel))_

You can now set the preview image for each mission in the campaign selector, known as the mission preview panel.

To activate this feature, in `Resources` folder, create a `Mission Previews` folder. Then put an image of your desire inside and rename it as `Default.png`.

To adjust panel size and position, modify `pnlMissionPreview` in `CampaignSelector.ini`. Inherits all properties from `XNAPanel`.

```ini
[pnlMissionPreview]          ; XNAPanel
...
```

To configure which preview image in `Resources/Mission Previews` folder to use for each mission, add the `PreviewImage` property in the mission's section in `Battle.ini` (or `[ClientMissionConfig]` for custom missions) and set its value to the path of the image file relative to the `Resources/Mission Previews` folder.

In `Battle.ini`:
```ini
[YourMissionSection]
PreviewImage= ; string, path to the image file relative to the `Resources/Mission Previews` folder to use as mission preview image.
```

If `PreviewImage` property is not set for a mission, `Resources/Mission Previews/Default.png` will be used as default.

### [tbMissionDescription](https://github.com/CnCNet/xna-cncnet-client/blob/develop/DXMainClient/DXGUI/Campaign/CampaignSelector.cs)

_(inherits [XNATextBlock](#XNATextBlock))_

This control shows the mission description in the campaign selector. Note that, when mission preview panel is active, the *default* size of mission description text block size will be automatically changed.

To adjust the text block size and position, modify `tbMissionDescription` in `CampaignSelector.ini`. Inherits all properties from `XNATextBlock`.

```ini
[tbMissionDescription]       ; XNATextBlock
...
```

### Campaign Tag Selector

When `CampaignTagSelectorEnabled=true` in `ClientDefinitions.ini`, a tag selector window appears before the campaign selector. It allows players to filter missions by their `Tags` property.

Define tag buttons in `CampaignTagSelector.ini` using the naming pattern `ButtonTag_{TagName}`:

```ini
[CampaignTagSelector]
$CC00=ButtonTag_Story:XNAClientButton
$CC01=ButtonTag_Challenge:XNAClientButton
$CC02=btnShowAllMission:XNAClientButton
$CC03=btnCancel:XNAClientButton

[ButtonTag_Story]
; Button properties...

[ButtonTag_Challenge]
; Button properties...

[btnShowAllMission]
; "Show All Missions" button - shows all missions regardless of tags.
```

The tag name in `ButtonTag_{TagName}` is matched against mission `Tags` values. Custom missions automatically receive the `CUSTOM` tag.

### Campaign Game Options and Forced Spawn Options

`CampaignCheckBox` and `CampaignDropDown` controls can be added to `CampaignSelector.ini` to provide player-selectable options for campaign missions. See [GameSessionCheckBox](#GameSessionCheckBox) and [GameSessionDropDown](#GameSessionDropDown).

A `[CampaignForcedSpawnIniOptions]` section in `GameOptions.ini` defines keys that are always written to `spawn.ini` for campaign missions, regardless of UI options. This is separate from the multiplayer `[ForcedSpawnIniOptions]` section. See [GameOptions](#GameOptions).

## KeyboardCommands

The `KeyboardCommands.ini` file defines in-game hotkey commands that the client writes to the game's keyboard INI file, the filename of which is defined as `KeyboardINI` in `[Settings]` section of `ClientDefinitions.ini` file. Each section represents a game command with its default key binding.

The file is located in the `Resources` directory and is read by the Hotkey Configuration window.

In `KeyboardCommands.ini`:
```ini
[CommandName]
UIName=Display name       ; string,  display name for the command in the hotkey configuration UI.
Category=CategoryName     ; string,  grouping category used in the hotkey configuration UI dropdown.
Description=Description   ; string,  description text shown in the hotkey configuration UI.
DefaultKey=0              ; integer, the default TS-encoded key value (low byte = key code, high byte = modifier flags).
                          ;          Use 0 for commands with no default hotkey.
DisableModifierKeys=false ; boolean, whether to prevent modifier keys (Ctrl, Shift, Alt) from being combined with this command.
                          ;          When true, only single keys can be assigned. Defaults to false.
```

### Command Properties

- **`UIName`** — display name for the command. Supports localization via `INI:Hotkeys:{CommandName}:UIName`.
- **`Category`** — category used to group commands in the hotkey configuration dropdown. Supports localization via `INI:HotkeyCategories:{Category}`.
- **`Description`** — description text shown when the command is selected. Supports localization via `INI:Hotkeys:{CommandName}:Description`.
- **`DefaultKey`** — the default key binding in TS-encoded integer format (`(modifier << 8) + key`). Modifier flags: 0 = None, 1 = Shift, 2 = Ctrl, 4 = Alt. Set to `0` if the command has no default hotkey.
- **`DisableModifierKeys`** — when `true`, the hotkey configuration window will not allow modifier key combinations for this command. Only a single key (without Ctrl, Shift, or Alt) can be assigned. This is useful for certain commands that do not support modifier-combined hotkeys.

### Example

```ini
[PlanningMode]
UIName=Waypoint Mode
Category=Interface
Description=Enable waypoint mode.
DefaultKey=90
DisableModifierKeys=true
```

# Global Config Files

## [UserDefaults](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientCore/Settings/UserINISettings.cs)
> [!NOTE]
> _TODO work in progress_

The client's user settings file is configured by `SettingsFile` in `ClientDefinitions.ini`. Mod packages can provide initial values for settings that a user has not changed by adding them to `Resources/UserDefaults.ini`.

### Tunnel Settings

The `[MultiPlayer]` section supports these tunnel settings:

```ini
[MultiPlayer]
TunnelMode=1   ; 0 = Static (V3), 1 = Dynamic (V3, default), 2 = Legacy (V2)
EnableP2P=false ; whether dynamic V3 tunnels may be upgraded to direct player-to-player connections
```

- **Dynamic (V3)** automatically negotiates the best tunnel for each pair of players and does not require the host to select a tunnel manually.
- **Static (V3)** uses one V3 tunnel that the host selects manually.
- **Legacy (V2)** preserves the previous manual V2 tunnel selection behavior, which was the only behavior in versions before 3.0.0.

Users can select a mode for an individual game from the "Tunnel mode:" dropdown in the game creation window, or change their default with "Tunnel mode for games you host:" in the CnCNet options tab in the Options window. Enabling direct P2P connections shares each player's IP address with the other players in the game session, so the client displays a warning when this option is enabled.

### V3 Dynamic Tunnel Settings

In Dynamic (V3) mode each pair of players keeps its own connection: the two sides swap tunnel ping tables, bring up the best few tunnels, and send heartbeats on the one they use. If that tunnel goes quiet, loses packets, or a better one is found, the pair moves to another tunnel, in the lobby and during a game. The timings and thresholds can be tuned in `Resources/NetworkDefinitions.ini` (or a `NetworkDefinitions.local.ini` override). Every key is optional; the values below are the defaults.

```ini
[V3TunnelNegotiation]
; Measuring tunnels
MaxPingsPerTunnelPerMinute=6     ; V3 UDP pings sent to one tunnel per minute; servers answer at most 20 per public IP
UdpPingTimeoutMs=1500            ; how long to wait for a UDP ping reply
RetainedPingFailures=2           ; unanswered pings in a row before a tunnel's last good ping is discarded
CurrentTunnelPingIntervalSeconds=20 ; how often the selected tunnel is pinged in Static (V3) and Legacy (V2) modes
CyclesPerTunnelListRefresh=3     ; ping cycles between refreshes of the tunnel list
PacketLossWeight=10              ; ms of penalty per percent of packet loss when comparing paths

; Connecting
RankedListSize=16                ; tunnels in a pair's ranked list; the head is tried first, the rest are fallbacks
BringUpBatchSize=4               ; tunnels brought up together when a pair connects
BringUpBatchTimeoutMs=6000       ; time a batch has to answer before the next is tried
BringUpSettleMs=2000             ; measuring time after the first tunnel answers before one is chosen
RetryDelaysSeconds=5,15,60       ; delays between automatic retries of a pair that could not connect; the last repeats
RetriesBeforeHint=3              ; failed retries before the lobby suggests Renegotiate All

; Monitoring and failover
HeartbeatIntervalLobbyMs=500     ; heartbeat interval per path in the lobby
HeartbeatIntervalGameMs=250      ; heartbeat interval per path in game
SuspectAfterLobbyMs=2000         ; silence in the lobby before fallbacks are brought up
CommitAfterLobbyMs=5000          ; silence in the lobby before the path is abandoned
SuspectAfterGameMs=1000          ; silence in game before fallbacks are brought up; roughly how long a dead tunnel stalls the game
CommitAfterGameMs=3000           ; silence in game before the path is abandoned
FailoverBatchSize=2              ; fallbacks brought up together when a path goes quiet
FailoverBatchTimeoutMs=2000      ; time a failover batch has to answer before the next is tried
FailoverSettleMs=300             ; wait after the first fallback answers before the best one is promoted
PeerLostSeconds=15               ; silence on every path before the pair is reported as failed
PingTableIntervalSeconds=30      ; how often the two sides swap fresh ping tables to keep the fallback list current
LoadProbeIntervalSeconds=120     ; how often a lobby pair sends a short burst at game rate to measure loss under load; 0 disables

; Moving to a better tunnel
DegradeLossPercent=2.0           ; packet loss over the last 10 s at which a fallback is trialled
DegradeMarginMs=25               ; smallest improvement a fallback must offer to be adopted
DegradeMarginFraction=0.2        ; same, as a fraction of the current score; the larger of the two applies
DegradeSustainSeconds=10         ; how long a fallback must keep predicting better before it is trialled
TrialDurationMs=5000             ; how long a trialled tunnel carries a copy of the traffic before the decision
SwitchCooldownSeconds=30         ; minimum time between voluntary path changes of one pair
DegradeFreezeAfterSwitches=3     ; voluntary switches within five minutes that freeze further ones
DegradeFreezeSeconds=600         ; how long voluntary switching stays frozen; failure switching is never frozen

[V3Matchmaking]
Enabled=true                     ; swap ping tables over the matchmaking servers; otherwise, or if none answers, over IRC
ExchangeTimeoutMs=15000          ; how long to wait for the other side's table or ranked list before retrying later
RetryIntervalMs=400              ; delay between repeats of the table while waiting
IrcFallbackDelayMs=3000          ; how long to wait on the matchmaking servers before also sending the table over IRC
CapacityThreshold=0.85           ; fraction of a tunnel's capacity at which it stops being ranked
HandshakeFailureThreshold=2      ; bring-ups in a row a tunnel may answer pings but relay nothing before it is ranked last; 0 disables
```

## [ClientDefinition](https://github.com/CnCNet/xna-cncnet-client/blob/develop/ClientCore/ClientConfiguration.cs)
> [!NOTE]
> _TODO work in progress_

The `ClientDefinitions.ini` file defines the client's global settings, including the game type, recommended resolutions and the executable file used to launch the game.

In `ClientDefinitions.ini`:
```ini
[Settings]
TrustedDomains=                ; comma-separated list of strings,
                               ; domain names to match links and prevent the message box from appearing before they open by default browser
                               ; example: cncnet.org,github.com,moddb.com
```

```ini
[Settings]
SaveSkirmishGameOptions=false  ; boolean, whether or not previously used game options in skirmish are saved across client sessions
SaveCampaignGameOptions=false  ; boolean, whether or not previously used game options in campaign are saved across client sessions
```

```ini
[Settings]
MinimumRenderWidth=1024   ; integer, the minimum internal render width for the client UI.
                          ;          If the selected client resolution is smaller, the rendered client is downscaled to fit.
MinimumRenderHeight=600   ; integer, the minimum internal render height for the client UI.
                          ;          If the selected client resolution is smaller, the rendered client is downscaled to fit.
MaximumRenderWidth=1280   ; integer, the maximum internal render width for the client UI.
                          ;          If the selected client resolution is larger, the rendered client is upscaled to fit.
MaximumRenderHeight=720   ; integer, the maximum internal render height for the client UI.
                          ;          If the selected client resolution is larger, the rendered client is upscaled to fit.
MinimumClientWidth=800    ; integer, the minimum client resolution width offered in the client resolution selection.
MinimumClientHeight=600   ; integer, the minimum client resolution height offered in the client resolution selection.
```

```ini
[Settings]
CustomMissionPath=Maps/CustomMissions ; path to the folder containing fan-made maps
CustomMissionSupplementFile0Extension=csf ; extension of the first supplement file
CustomMissionSupplementFile0CopyAs=stringtable99.csf ; target filename for the first supplement file (required if Extension is present)
CustomMissionSupplementFile1Extension=pal ; extension of the second supplement file
CustomMissionSupplementFile1CopyAs=custommission.pal ; target filename for the second supplement file (required if Extension is present)
CustomMissionSupplementFile2Extension=shp ; extension of the third supplement file
CustomMissionSupplementFile2CopyAs=custommission.shp ; target filename for the third supplement file (required if Extension is present)
; supplement files that are supposed to be copied to the game folder when a custom mission is played
; the iteration stops if a number is missing (e.g., if File3Extension is missing, only File0, File1, and File2 are processed)
; both Extension and CopyAs must be provided for each file number; each Extension value must be unique - duplicate extensions are not allowed
```

```ini
[Settings]
ReturnToMainMenuOnMissionLaunch=true ; whether or not client returns to main menu when launching a mission
```

```ini
[Settings]
CampaignTagSelectorEnabled=false ; turns on the campaign tag selector, showing a window to let users choose which group of missions to play
```

```ini
[Settings]
CompatibilityCheckExecutables=CnCNetYRLauncher.exe,gamemd.exe,gamemd-spawn.exe ; comma-separated list of strings, to check for DirectDraw compatibility mode issues
```

```ini
[Settings]
ShowGameIconInGameList=true ; boolean, whether to show the game icon in the game listing. Defaults to true.
```

```ini
[Settings]
AllowedCustomGameModes=Standard,Custom Map ; comma-separated list of strings,
                                           ; game modes that custom (unofficial) maps are allowed to appear in.
                                           ; Official maps are not affected by this filter.
```

```ini
[Settings]
ReplaySupport=false            ; boolean, enables replay recording and playback for packages with a compatible spawner.
                               ; The current implementation targets RA2/YR and is off by default.
ReplaysDirectory=Replays       ; string,  directory, relative to the game directory, that replays are
                               ; recorded into and listed from.
ReplayFileExtension=yrrp       ; string,  file extension of replay files, without a leading dot.
ReleasesURL=                   ; string,  page where players can download other versions of the game package.
```

```ini
[ClientLogs]
MaxKeptLogFiles=20      ; maximum number of timestamped old log files; 0 = unlimited
MaxLogFolderSizeMB=50   ; maximum combined size of old log files in MB; 0 = unlimited
```

Game logs are the game's own `debug` folder (Ares, Phobos and spawner logs, and the snapshot folders for crashes and desyncs), pruned at client startup when `ClientGameType` is `Ares`. Each log file or snapshot folder is kept or deleted whole, and the newest is always kept when applying the size limit.

```ini
[GameLogs]
MaxGameLogAgeDays=7         ; delete entries not written to for this many days; 0 = never
MaxGameLogFolderSizeMB=0    ; maximum combined size of the debug folder in MB, oldest deleted first; 0 = unlimited (default)
```

Packages can provide initial values in `Resources/UserDefaults.ini`; existing user settings take precedence.

```ini
[SavedGames]
MaxKeptSavedGames=0           ; maximum number of single-player saved games; 0 = unlimited (default)
MaxSavedGameFolderSizeMB=0    ; maximum combined size of single-player saved games in MB; 0 = unlimited (default)
```

```ini
[Replays]                          ; only used when ReplaySupport=true
RecordReplays=true                 ; record the player's games to replays
MaxKeptReplays=50                  ; maximum number of replays; 0 = unlimited
MaxReplayFolderSizeMB=2048         ; maximum combined size of replays in MB, oldest deleted first; 0 = unlimited
ReplayKeyframeStorageLimitMB=512   ; maximum size of the seek keyframes written during playback in MB; 0 = unlimited
```

## Game Modes

Game modes are defined in the `[GameModes]` section of `MPMaps.ini`. Each game mode can have its own configuration section with the same name.

In `MPMaps.ini`:
```ini
[GameModes]
0=Standard
1=No Bases
2=Infantry Only

[Standard]
UIName=Standard
; Game mode properties...

[No Bases]
UIName=No Bases
; Game mode properties...
```

### Game Mode Properties

```ini
[GAME_MODE_NAME]                       ; GameMode
UIName=                                ; string,  display name for the game mode. Defaults to the section name.
MinPlayersOverride=                    ; integer, override for minimum player count.
MaxPlayersOverride=                    ; integer, override for maximum player count.
DisallowedPlayerSides=                 ; comma-separated integers,
                                       ;          side indices that ALL players cannot select.
DisallowedHumanPlayerSides=            ; comma-separated integers,
                                       ;          side indices that HUMAN players cannot select.
DisallowedComputerPlayerSides=         ; comma-separated integers,
                                       ;          side indices that AI players cannot select.
ForcedOptions=                         ; string,  name of an INI section whose keys become forced
                                       ;          checkbox/dropdown values.
ForcedSpawnIniOptions=                 ; string,  name of an INI section whose key-value pairs are
                                       ;          written to spawn.ini [Settings].
                                       ;          Defaults to `{Name}ForcedSpawnIniOptions`.
MapCodeIniName=                        ; string,  name of the map code INI file in `INI/Map Code/`.
                                       ;          Defaults to `{Name}.ini`.
RandomizedMapCodeIniNames=             ; comma-separated strings,
                                       ;          additional randomized map code INI names.
RandomizedMapCodesCount=1              ; integer, how many of the randomized map codes to pick.
```

### GameModeMapBase Properties

The following properties are shared between maps (in `MPMaps.ini` map sections) and game modes. When both a map and its game mode define the same property, the map value takes priority unless noted otherwise.

```ini
; Map section keys:
[MAP_NAME]
ClientMinPlayer=                      ; integer,  minimum player count (client-side). The following alternative key names are also supported: `MinPlayers`, `MinPlayer`.
ClientMaxPlayer=                      ; integer,  maximum player count (client-side). The following alternative key names are also supported: `MaxPlayers`, `MaxPlayer`.
EnforceMinPlayers=                    ; boolean,  whether minimum player count is enforced.
EnforceMaxPlayers=                    ; boolean,  whether maximum player count is enforced.
AllowedStartingLocations=             ; comma-separated integers, restricts which starting locations can be used. Starts from 0. If not set, all starting locations are allowed.
IsCoopMission=                        ; boolean,  marks the map as a co-op mission.
ClientMultiplayerOnly=                ; boolean,  whether the map cannot be played in Skirmish.
HumanPlayersOnly=                     ; boolean,  whether AI players are forbidden.
ForceRandomStartLocations=            ; boolean,  force random starting positions.
ForceNoTeams=                         ; boolean,  force no team assignments.
CoopDifficultyLevel=                  ; integer,  co-op difficulty override.

; Game mode section keys:
[GAME_MODE]
MinPlayersOverride=                   ; integer,  minimum player count. Has higher priority than Map.ClientMinPlayer.
MaxPlayersOverride=                   ; integer,  maximum player count. Has higher priority than Map.ClientMaxPlayer.
EnforceMinPlayers=                    ; boolean,  whether minimum player count is enforced.
EnforceMaxPlayers=                    ; boolean,  whether maximum player count is enforced.
AllowedStartingLocations=             ; comma-separated integers, restricts which starting locations can be used. Starts from 0. If not set, all starting locations are allowed.
IsCoopMission=                        ; boolean,  marks the mode as co-op.
MultiplayerOnly=                      ; boolean,  whether maps in this mode cannot be played in Skirmish.
HumanPlayersOnly=                     ; boolean,  whether AI players are forbidden.
ForceRandomStartLocations=            ; boolean,  force random starting positions.
ForceNoTeams=                         ; boolean,  force no team assignments.
CoopDifficultyLevel=                  ; integer,  co-op difficulty override.
```

Priority resolution for player counts:
- `MaxPlayers`: `GameMode.MaxPlayersOverride` > `Map.ClientMaxPlayer` > `Map.MaxPlayer`
- `MinPlayers`: `GameMode.MinPlayersOverride` > `Map.ClientMinPlayer` > `Map.MinPlayer`

### Map Extra INI

Maps can specify an extra INI file to consolidate into the map's INI at game launch:

```ini
; In a map section of MPMaps.ini
ExtraIniName=MyExtraCode.ini  ; filename in `INI/Map Code/` to consolidate into the map INI
```

### Map Preview Overlays

Map previews support both manually placed overlay icons and automatically detected building overlays.

Manual overlays are defined per map in `MPMaps.ini`:

```ini
[MAP_NAME]
ExtraTexture0=oilderrick.png,200,150
ExtraTexture1=techairport.png,260,180,2,true
```

`ExtraTextureN` format:
- `ImageFile,X,Y[,Level][,Toggleable]`
- `Level` is optional and defaults to `0`. For isometric maps, set this when the icon belongs on raised terrain so the preview position remains correct.
- `Toggleable` is optional and defaults to `false`. Toggleable icons respect the user's `DisplayToggleableExtraTextures` setting.

Automatic building overlays are configured globally in `ClientDefinitions.ini`:

```ini
[AutoMapOverlays]
0=CAOILD,oilderrick.png,Neutral,0,0,true
1=TECH*,techbuilding.png,,0,0
```

`[AutoMapOverlays]` entry format:
- `BuildingID,ImageFile,OwnerFilter,CellOffsetX,CellOffsetY[,Toggleable]`
- `BuildingID` may end with `*` to match any building ID with that prefix.
- `OwnerFilter` can be left empty to match any owner.
- `CellOffsetX` and `CellOffsetY` shift the detected building cell before placing the preview icon, which is useful for better centering of overlays.
- `Toggleable` is optional and defaults to `false`.

## GameOptions

The `GameOptions.ini` file defines sides, random selectors, multiplayer colors, and forced spawn options.

### ForcedSpawnIniOptions

Forced spawn options define keys that are always written to `spawn.ini` regardless of UI settings. They can be defined at multiple levels:

1. **Global** — `[ForcedSpawnIniOptions]` in `GameOptions.ini`: applied to all multiplayer games.
2. **Campaign** — `[CampaignForcedSpawnIniOptions]` in `GameOptions.ini`: applied to campaign missions only.
3. **Per game mode** — each game mode section in `MPMaps.ini` can specify `ForcedSpawnIniOptions=SectionName` pointing to a section whose keys are written to `spawn.ini`.
4. **Per map** — maps can specify `ForcedSpawnIniOptions=SectionName` (comma-separated for multiple sections) in `MPMaps.ini`.

Spawn.ini writing order for multiplayer:
1. Game lobby checkboxes/dropdowns
2. Global `[ForcedSpawnIniOptions]` from `GameOptions.ini`
3. Game mode specific forced options
4. Map specific forced options

Later steps override earlier ones. Forced options can also override most keys the client writes itself, such as `FrameSendRate` or `Protocol`, but not the keys that connect players: `Port`, `Host` and `GameID` in `[Settings]`, and the `[Tunnel]` section, are always written after them.

In `GameOptions.ini`:
```ini
[ForcedSpawnIniOptions]
FogOfWar=no
MultiEngineer=yes
; Keys written here override lobby UI values for all multiplayer games.

[CampaignForcedSpawnIniOptions]
; Keys written here override all other options for campaign missions.
AutoSaveInterval=0
```

In `MPMaps.ini`:
```ini
[MyGameMode]
ForcedSpawnIniOptions=MyModeForcedOptions

[MyModeForcedOptions]
; Keys here are written to spawn.ini when this game mode is active.
SomeOption=value

[MyMap]
ForcedSpawnIniOptions=MyMapForcedOptions

[MyMapForcedOptions]
; Keys here are written to spawn.ini when this specific map is played.
AnotherOption=value
```
