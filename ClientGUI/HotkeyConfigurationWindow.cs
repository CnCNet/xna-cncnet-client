#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;

using ClientCore;
using ClientCore.Extensions;
using ClientCore.Launch;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace ClientGUI
{
    /// <summary>
    /// A window for configuring in-game hotkeys.
    /// </summary>
    public class HotkeyConfigurationWindow : INItializableWindow
    {
        private const string KEYBOARD_COMMANDS_INI = "KeyboardCommands.ini";

        public HotkeyConfigurationWindow(WindowManager windowManager) : base(windowManager)
        {
        }

        /// <summary>
        /// Keys that the client doesn't allow to be used regular hotkeys.
        /// </summary>
        private readonly Keys[] keyBlacklist = new Keys[]
        {
            Keys.LeftAlt,
            Keys.RightAlt,
            Keys.LeftControl,
            Keys.RightControl,
            Keys.LeftShift,
            Keys.RightShift
        };

        private readonly List<GameCommand> gameCommands = new List<GameCommand>();

        private XNAClientDropDown ddCategory = null!;
        private XNAMultiColumnListBox lbHotkeys = null!;

        private XNAPanel hotkeyInfoPanel = null!;
        private XNALabel lblCommandCaption = null!;
        private XNALabel lblDescription = null!;
        private XNALabel lblCurrentHotkeyValue = null!;
        private XNALabel lblNewHotkeyValue = null!;
        private XNALabel lblCurrentlyAssignedTo = null!;

        private XNALabel lblDefaultHotkeyValue = null!;
        private XNAClientButton btnResetKey = null!;

        private string hotkeyTipText = string.Empty;

        private Hotkey pendingHotkey = Hotkey.None;
        private KeyModifiers lastFrameModifiers;

        public override void Initialize()
        {
            ReadGameCommands();

            Name = "HotkeyConfigurationWindow";
            ClientRectangle = new Rectangle(0, 0, 600, 450);
            BackgroundTexture = AssetLoader.LoadTextureUncached("hotkeyconfigbg.png");

            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

            base.Initialize();

            ddCategory = FindChild<XNAClientDropDown>(nameof(ddCategory));
            lbHotkeys = FindChild<XNAMultiColumnListBox>(nameof(lbHotkeys));
            hotkeyInfoPanel = FindChild<XNAPanel>("HotkeyInfoPanel");
            lblCommandCaption = FindChild<XNALabel>(nameof(lblCommandCaption));
            lblDescription = FindChild<XNALabel>(nameof(lblDescription));
            lblCurrentHotkeyValue = FindChild<XNALabel>(nameof(lblCurrentHotkeyValue));
            lblCurrentlyAssignedTo = FindChild<XNALabel>(nameof(lblCurrentlyAssignedTo));
            lblDefaultHotkeyValue = FindChild<XNALabel>(nameof(lblDefaultHotkeyValue));

            lblNewHotkeyValue = FindChild<XNALabel>(nameof(lblNewHotkeyValue));
            hotkeyTipText = lblNewHotkeyValue.Text;

            btnResetKey = FindChild<XNAClientButton>(nameof(btnResetKey));
            btnResetKey.LeftClick += BtnReset_LeftClick;

            FindChild<XNAClientButton>("btnAssign").LeftClick += BtnAssign_LeftClick;
            FindChild<XNAClientButton>("btnSave").LeftClick += BtnSave_LeftClick;
            FindChild<XNAClientButton>("btnResetAllToDefaults").LeftClick += BtnResetToDefaults_LeftClick;
            FindChild<XNAClientButton>("btnExit").LeftClick += BtnCancel_LeftClick;

            HashSet<string> categories = new HashSet<string>();

            foreach (var command in gameCommands)
            {
                if (!categories.Contains(command.Category))
                    categories.Add(command.Category);
            }

            foreach (string category in categories)
                ddCategory.AddItem(category);

            if (categories.Count > 0)
            {
                hotkeyInfoPanel.Disable();
                lbHotkeys.SelectedIndexChanged += LbHotkeys_SelectedIndexChanged;

                ddCategory.SelectedIndexChanged += DdCategory_SelectedIndexChanged;
                ddCategory.SelectedIndex = 0;
            }
            else
                Logger.Log("No keyboard game commands exist!");

            GameSessionManager.GameExited += GameProcessLogic_GameProcessExited;

            CenterOnParent();

            Keyboard.OnKeyPressed += Keyboard_OnKeyPressed;
            EnabledChanged += HotkeyConfigurationWindow_EnabledChanged;

            // Load and apply the hotkeys so that if the default keyboard INI file is updated during a client update
            LoadKeyboardINI();
            RefreshHotkeyList();
            WriteKeyboardINI(writeEvenIfSettingsIniAsKeyboardIniHolds: true);
        }

        protected override void SetUpChildControl(XNAControl child)
        {
            if (child.Name == nameof(lbHotkeys))
            {
                var hotkeyList = (XNAMultiColumnListBox)child;
                hotkeyList.AddColumn("Command".L10N("Client:DTAConfig:Command"), 150);

                // The last column gets the remaining width of the list box
                hotkeyList.AddColumn("Shortcut".L10N("Client:DTAConfig:Shortcut"), 0);
            }
        }

        /// <summary>
        /// Reads game commands from an INI file.
        /// </summary>
        private void ReadGameCommands()
        {
            var gameCommandsIni = new IniFile(SafePath.CombineFilePath(ProgramConstants.GetBaseResourcePath(), KEYBOARD_COMMANDS_INI));

            List<string> sections = gameCommandsIni.GetSections();

            HashSet<Hotkey> defaultHotkeys = [];

            foreach (string sectionName in sections)
            {
                var gameCommand = new GameCommand(gameCommandsIni.GetSection(sectionName));
                gameCommands.Add(gameCommand);

                // Check duplicates for default hotkeys
                if (gameCommand.DefaultHotkey != null && gameCommand.DefaultHotkey != Hotkey.None)
                {
                    bool isDuplicate = !defaultHotkeys.Add(gameCommand.DefaultHotkey);

                    if (isDuplicate)
                    {
                        throw new Exception(
                            string.Format
                            (
                                (
                                    "The default hotkey {0} for command {1} is duplicated with another command's default hotkey." + " " +
                                    "Please make sure all default hotkeys in file {2} are unique."
                                ).L10N("Client:DTAConfig:ExceptionDuplicateHotkeys"),
                                gameCommand.DefaultHotkey.ToString(),
                                gameCommand.ININame,
                                KEYBOARD_COMMANDS_INI
                            )
                        );
                    }
                }
            }
        }

        /// <summary>
        /// Resets the hotkey for the currently selected game command to its
        /// default value.
        /// </summary>
        private void BtnReset_LeftClick(object? sender, EventArgs e)
        {
            if (lbHotkeys.SelectedIndex < 0 || lbHotkeys.SelectedIndex >= lbHotkeys.ItemCount)
            {
                return;
            }

            var command = (GameCommand)lbHotkeys.GetItem(0, lbHotkeys.SelectedIndex).Tag;

            if (command.DefaultHotkey == null)
            {
                command.Hotkey = null;
            }
            else
            {
                command.Hotkey = command.DefaultHotkey;

                // If the hotkey is already assigned to some other command, unbind it
                foreach (var gameCommand in gameCommands)
                {
                    if (gameCommand != command && gameCommand.Hotkey == command.Hotkey)
                        gameCommand.Hotkey = null;
                }
            }

            pendingHotkey = Hotkey.None;
            RefreshHotkeyList();
        }

        private void BtnResetToDefaults_LeftClick(object? sender, EventArgs e)
        {
            foreach (var command in gameCommands)
            {
                if (command.DefaultHotkey == null)
                    command.Hotkey = null;
                else
                    command.Hotkey = command.DefaultHotkey;
            }

            RefreshHotkeyList();
        }

        private void HotkeyConfigurationWindow_EnabledChanged(object? sender, EventArgs e)
        {
            if (Enabled)
            {
                LoadKeyboardINI();
                RefreshHotkeyList();
            }
        }

        /// <summary>
        /// Reloads Keyboard.ini when the game process has exited.
        /// </summary>
        private void GameProcessLogic_GameProcessExited()
        {
            WindowManager.AddCallback(new Action(LoadKeyboardINI), null);
        }

        private void LoadKeyboardINI()
        {
            var keyboardINI = ClientConfiguration.Instance.SettingsIniAsKeyboardIni
                ? UserINISettings.Instance.SettingsIni
                : new IniFile(SafePath.CombineFilePath(ProgramConstants.GamePath, ClientConfiguration.Instance.KeyboardINI));
            var hotkeySection = keyboardINI.GetOrAddSection(ClientConfiguration.Instance.KeyboardHotkeySection);

            // Load the hotkeys from the INI file
            var assignedHotkeys = new HashSet<Hotkey>();
            foreach (var command in gameCommands)
            {
                int? tsHotkey = hotkeySection.GetIntValueOrNull(command.ININame);

                if (tsHotkey.HasValue)
                {
                    Hotkey hotkey = new(tsHotkey.Value);
                    if (command.DisableModifierKeys && hotkey.Modifier != KeyModifiers.None)
                    {
                        command.Hotkey = null;
                        hotkeySection.RemoveKey(command.ININame);
                        continue;
                    }

                    bool isDuplicate = false;
                    if (hotkey != Hotkey.None)
                        isDuplicate = !assignedHotkeys.Add(hotkey);

                    if (!isDuplicate)
                        command.Hotkey = hotkey;
                    else
                        command.Hotkey = null;
                }
                else
                {
                    // Clear any previously assigned hotkey when no value exists in the INI
                    command.Hotkey = null;
                }
            }

            // Assign default hotkeys
            foreach (var command in gameCommands)
            {
                bool hotkeyAssigned = hotkeySection.KeyExists(command.ININame);

                if (!hotkeyAssigned && command.DefaultHotkey != null)
                {
                    // Try assigning the default hotkey if it exists and is not occupied by other commands
                    bool occupied = false;
                    if (command.DefaultHotkey != Hotkey.None)
                    {
                        foreach (var otherCommand in gameCommands)
                        {
                            if (otherCommand != command && command.DefaultHotkey == otherCommand.Hotkey)
                            {
                                occupied = true;
                                break;
                            }
                        }
                    }

                    if (!occupied)
                        command.Hotkey = command.DefaultHotkey;
                }
            }
        }

        private void LbHotkeys_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (lbHotkeys.SelectedIndex < 0 || lbHotkeys.SelectedIndex >= lbHotkeys.ItemCount)
            {
                hotkeyInfoPanel.Disable();
                return;
            }

            hotkeyInfoPanel.Enable();
            var command = (GameCommand)lbHotkeys.GetItem(0, lbHotkeys.SelectedIndex).Tag;
            lblCommandCaption.Text = command.UIName;
            lblDescription.Text = Renderer.FixText(command.Description, lblDescription.FontIndex,
                hotkeyInfoPanel.Width - lblDescription.X).Text;
            lblCurrentHotkeyValue.Text = command.Hotkey?.ToStringWithNone();

            lblDefaultHotkeyValue.Text = command.DefaultHotkey?.ToStringWithNone();
            btnResetKey.Enabled = command.DefaultHotkey != command.Hotkey;

            lblNewHotkeyValue.Text = hotkeyTipText;
            pendingHotkey = Hotkey.None;
            lblCurrentlyAssignedTo.Text = string.Empty;
        }

        private void DdCategory_SelectedIndexChanged(object? sender, EventArgs e)
        {
            lbHotkeys.ClearItems();
            lbHotkeys.TopIndex = 0;
            string category = ddCategory.SelectedItem.Text;
            foreach (var command in gameCommands)
            {
                if (command.Category == category)
                {
                    lbHotkeys.AddItem(new XNAListBoxItem[] {
                        new XNAListBoxItem() { Text = command.UIName, Tag = command },
                        new XNAListBoxItem() { Text = command.Hotkey?.ToString() }
                    });
                }
            }

            lbHotkeys.SelectedIndex = -1;
        }

        private void BtnAssign_LeftClick(object? sender, EventArgs e)
        {
            if (lbHotkeys.SelectedIndex < 0 || lbHotkeys.SelectedIndex >= lbHotkeys.ItemCount)
            {
                return;
            }

            var command = (GameCommand)lbHotkeys.GetItem(0, lbHotkeys.SelectedIndex).Tag;
            if (command.DisableModifierKeys && pendingHotkey.Modifier != KeyModifiers.None)
                return;

            // If the hotkey is already assigned to other command, unbind it
            if (pendingHotkey != Hotkey.None)
            {
                foreach (var gameCommand in gameCommands)
                {
                    if (pendingHotkey == gameCommand.Hotkey)
                        gameCommand.Hotkey = null;
                }
            }

            command.Hotkey = pendingHotkey;
            RefreshHotkeyList();
            pendingHotkey = Hotkey.None;
        }

        private void RefreshHotkeyList()
        {
            int selectedIndex = lbHotkeys.SelectedIndex;
            int topIndex = lbHotkeys.TopIndex;
            DdCategory_SelectedIndexChanged(null, EventArgs.Empty);
            lbHotkeys.TopIndex = topIndex;
            lbHotkeys.SelectedIndex = selectedIndex;
        }

        /// <summary>
        /// Detects when the user has pressed a key to generate a new hotkey.
        /// </summary>
        private void Keyboard_OnKeyPressed(object? sender, Rampastring.XNAUI.Input.KeyPressEventArgs e)
        {
            foreach (var blacklistedKey in keyBlacklist)
            {
                if (e.PressedKey == blacklistedKey)
                    return;
            }

            var currentModifiers = GetCurrentModifiers();

            // The XNA keys seem to match the Windows virtual keycodes! This saves us some work
            pendingHotkey = new Hotkey(e.PressedKey, currentModifiers);

            lblCurrentlyAssignedTo.Text = string.Empty;

            foreach (var command in gameCommands)
            {
                if (pendingHotkey == command.Hotkey)
                    lblCurrentlyAssignedTo.Text = "Currently assigned to:".L10N("Client:DTAConfig:CurrentAssignTo") + Environment.NewLine + command.UIName;
            }
        }

        private void BtnCancel_LeftClick(object? sender, EventArgs e)
        {
            Disable();
        }

        private void BtnSave_LeftClick(object? sender, EventArgs e)
        {
            WriteKeyboardINI();
            Disable();
        }

        /// <summary>
        /// Updates the logic of the window.
        /// Used for keeping the "new hotkey" display in sync with the keyboard's
        /// modifier keys.
        /// </summary>
        /// <param name="gameTime">Provides a snapshot of timing values.</param>
        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);

            var oldModifiers = pendingHotkey.Modifier;
            var currentModifiers = GetCurrentModifiers();

            if ((pendingHotkey.Key == Keys.None && currentModifiers != oldModifiers)
                ||
                (pendingHotkey.Key != Keys.None &&
                lastFrameModifiers == KeyModifiers.None &&
                currentModifiers != lastFrameModifiers))
            {
                pendingHotkey = new Hotkey(Keys.None, currentModifiers);
                lblCurrentlyAssignedTo.Text = string.Empty;
            }

            string displayString = pendingHotkey.ToString();
            if (displayString != string.Empty)
                lblNewHotkeyValue.Text = pendingHotkey.ToString();
            else
                lblNewHotkeyValue.Text = hotkeyTipText;

            lastFrameModifiers = currentModifiers;
        }

        /// <summary>
        /// Detects which key modifiers (Ctrl, Shift, Alt) the user is currently pressing.
        /// </summary>
        private KeyModifiers GetCurrentModifiers()
        {
            var currentModifiers = KeyModifiers.None;

            if (Keyboard.IsKeyHeldDown(Keys.RightControl) ||
                Keyboard.IsKeyHeldDown(Keys.LeftControl))
            {
                currentModifiers |= KeyModifiers.Ctrl;
            }

            if (Keyboard.IsKeyHeldDown(Keys.RightShift) ||
                Keyboard.IsKeyHeldDown(Keys.LeftShift))
            {
                currentModifiers |= KeyModifiers.Shift;
            }

            if (Keyboard.IsKeyHeldDown(Keys.LeftAlt) ||
                Keyboard.IsKeyHeldDown(Keys.RightAlt))
            {
                currentModifiers |= KeyModifiers.Alt;
            }

            return currentModifiers;
        }

        private bool HasDuplicateHotkeys()
        {
            var assignedHotkeys = new HashSet<Hotkey>();
            foreach (var command in gameCommands)
            {
                if (command.Hotkey != null && command.Hotkey != Hotkey.None)
                {
                    if (assignedHotkeys.Contains(command.Hotkey))
                    {
#if DEBUG
                        Debugger.Break();
#endif

                        return true;
                    }

                    assignedHotkeys.Add(command.Hotkey);
                }
            }

            return false;
        }

        private void WriteKeyboardINI(bool writeEvenIfSettingsIniAsKeyboardIniHolds = false)
        {
            Debug.Assert(!HasDuplicateHotkeys(), "There are duplicate hotkeys assigned. How could this happen?");

            IniFile keyboardIni = ClientConfiguration.Instance.SettingsIniAsKeyboardIni
                ? UserINISettings.Instance.SettingsIni
                : new IniFile(SafePath.CombineFilePath(
                    ProgramConstants.GamePath,
                    ClientConfiguration.Instance.KeyboardINI));

            var hotkeySection = keyboardIni.GetOrAddSection(ClientConfiguration.Instance.KeyboardHotkeySection);
            foreach (var command in gameCommands)
            {
                // Note: we now explicitly differentiate between null and Hotkey.None
                if (command.Hotkey == null)
                {
                    if (hotkeySection.KeyExists(command.ININame))
                        hotkeySection.RemoveKey(command.ININame);
                }
                else
                {
                    hotkeySection.SetStringValue(command.ININame, command.Hotkey.GetTSEncoded().ToString());
                }
            }

            // Do not write INI file if using Settings.ini as Keyboard.ini. The hot keys will be saved when Settings.ini is saved.
            // We choose this policy because, imagine a situation when the user pressed save in the hotkey config window, then decided they don't want changes (not the hotkey changes) they did in the options.
            // If we don't flush here, everything can be restored by hitting a cancel.
            // If we flush here -- the player can't cancel anymore at all.
            if (writeEvenIfSettingsIniAsKeyboardIniHolds || !ClientConfiguration.Instance.SettingsIniAsKeyboardIni)
                keyboardIni.WriteIniFile();
        }

        /// <summary>
        /// A game command that can be assigned into a key on the keyboard.
        /// </summary>
        private class GameCommand
        {
            public GameCommand(string uiName, string category, string description, string iniName)
            {
                UIName = uiName;
                Category = category;
                Description = description;
                ININame = iniName;
            }

            /// <summary>
            /// Creates a game command and parses its information from an INI section.
            /// </summary>
            /// <param name="iniSection">The INI section.</param>
            public GameCommand(IniSection iniSection)
            {
                ININame = iniSection.SectionName;
                UIName = iniSection.GetStringValue("UIName", "Unnamed command")
                    .L10N($"INI:Hotkeys:{ININame}:UIName");
                string category = iniSection.GetStringValue("Category", "Unknown category");
                Category = category.L10N($"INI:HotkeyCategories:{category}");
                Description = iniSection.GetStringValue("Description", "Unknown description")
                    .L10N($"INI:Hotkeys:{ININame}:Description");

                DisableModifierKeys = iniSection.GetBooleanValue("DisableModifierKeys", false);

                int? defaultTSKey = iniSection.GetIntValueOrNull("DefaultKey");
                DefaultHotkey = defaultTSKey.HasValue ? new Hotkey(defaultTSKey.Value) : null;

                if (DefaultHotkey != null && DefaultHotkey != Hotkey.None
                    && DisableModifierKeys && DefaultHotkey.Modifier != KeyModifiers.None)
                {
                    throw new Exception(
                        string.Format
                        (
                            (
                                "The default hotkey {0} for command '{1}' has modifier keys but DisableModifierKeys is set to true." + " " +
                                "Please remove the modifier from the default hotkey or set DisableModifierKeys=false in file {2}."
                            ).L10N("Client:DTAConfig:ExceptionModifierKeysDetected"),
                            DefaultHotkey,
                            ININame,
                            KEYBOARD_COMMANDS_INI
                        )
                    );
                }

                // Note: currently, we treat Hotkey.None as null for default hotkeys, since it doesn't make much sense to have a default hotkey that is explicitly "no hotkey" -- Hotkey.None prevents automatically setting a new hot key via DefaultHotkey from a future update
                if (DefaultHotkey == Hotkey.None)
                    DefaultHotkey = null;
            }

            public string UIName { get; private set; }
            public string Category { get; private set; }
            public string Description { get; private set; }
            public string ININame { get; private set; }
            public Hotkey? Hotkey { get; set; }
            public Hotkey? DefaultHotkey { get; private set; }
            public bool DisableModifierKeys { get; private set; }
        }

        [Flags]
        private enum KeyModifiers
        {
            None = 0,
            Shift = 1,
            Ctrl = 2,
            Alt = 4
        }

        /// <summary>
        /// Represents a keyboard key with modifiers.
        /// </summary>
        private sealed record Hotkey
        {
            public Keys Key { get; }
            public KeyModifiers Modifier { get; }

            public static readonly Hotkey None = new(Keys.None, KeyModifiers.None);

            /// <summary>
            /// Creates a new hotkey by decoding a Tiberian Sun / Red Alert 2
            /// encoded key value.
            /// </summary>
            /// <param name="encodedKeyValue">The encoded key value.</param>
            public Hotkey(int encodedKeyValue)
            {
                Key = (Keys)(encodedKeyValue & 255);
                Modifier = (KeyModifiers)(encodedKeyValue >> 8);
            }

            public Hotkey(Keys key, KeyModifiers modifiers)
            {
                Key = key;
                Modifier = modifiers;
            }

            public override string ToString()
            {
                if (Key == Keys.None && Modifier == KeyModifiers.None)
                    return string.Empty;

                return GetString();
            }

            public string ToStringWithNone()
            {
                if (Key == Keys.None && Modifier == KeyModifiers.None)
                    return "None".L10N("Client:DTAConfig:HotkeyNone");

                return GetString();
            }

            /// <summary>
            /// Creates the display string for this key.
            /// </summary>
            private string GetString()
            {
                string str = "";

                if (Modifier.HasFlag(KeyModifiers.Shift))
                    str += "SHIFT+";

                if (Modifier.HasFlag(KeyModifiers.Ctrl))
                    str += "CTRL+";

                if (Modifier.HasFlag(KeyModifiers.Alt))
                    str += "ALT+";

                if (Key == Keys.None)
                    return str;

                return str + GetKeyDisplayString(Key);
            }

            /// <summary>
            /// Returns the hotkey in the Tiberian Sun / Red Alert 2 Keyboard.ini encoded format.
            /// </summary>
            public int GetTSEncoded()
            {
                return ((int)Modifier << 8) + (int)Key;
            }

            /// <summary>
            /// Returns the display string for an XNA key.
            /// Allows overriding specific key enum names to be more
            /// suitable for the UI.
            /// </summary>
            /// <param name="key">The key.</param>
            /// <returns>A string.</returns>
            private string GetKeyDisplayString(Keys key)
            {
                switch (key)
                {
                    case Keys.D0:
                        return "0";
                    case Keys.D1:
                        return "1";
                    case Keys.D2:
                        return "2";
                    case Keys.D3:
                        return "3";
                    case Keys.D4:
                        return "4";
                    case Keys.D5:
                        return "5";
                    case Keys.D6:
                        return "6";
                    case Keys.D7:
                        return "7";
                    case Keys.D8:
                        return "8";
                    case Keys.D9:
                        return "9";
                    case (Keys)12:
                        return "NumPad5 (NumLock off)";
                    case (Keys)0x10:
                        return "Shift";
                    case (Keys)0x11:
                        return "Ctrl";
                    case (Keys)0x12:
                        return "Alt";
                    default:
                        return key.ToString();
                }
            }
        }
    }
}
