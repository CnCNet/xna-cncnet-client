using System.Collections.Generic;

using ClientCore;
using ClientCore.Launch;

using ClientGUI.Settings;

using Microsoft.Xna.Framework;

using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace ClientGUI
{
    /// <summary>
    /// A base class for all option panels.
    /// Handles custom game-specific panel options
    /// defined in INI files.
    /// </summary>
    public abstract class XNAOptionsPanel : XNAWindowBase
    {
        public XNAOptionsPanel(WindowManager windowManager,
            UserINISettings iniSettings) : base(windowManager)
        {
            IniSettings = iniSettings;
        }

        private readonly List<IUserSetting> userSettings = new List<IUserSetting>();

        /// <summary>
        /// The controls that have the handler of <c>$LeftClickAction=Disable</c>,
        /// so that reading the INI file again does not add a second one.
        /// </summary>
        private readonly HashSet<XNAControl> controlsWithDisableAction = new HashSet<XNAControl>();

        public override void Initialize()
        {
            ClientRectangle = new Rectangle(12, 47,
                Parent.Width - 24,
                Parent.Height - 94);
            BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 128), 2, 2);
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.STRETCHED;

            base.Initialize();

            GameSessionManager.GameExited += GameProcessExited_Callback;
        }

        private void GameProcessExited_Callback()
        {
            foreach (IUserSetting setting in userSettings)
            {
                if (!setting.ResetToDefaultOnGameExit)
                    continue;

                if (setting is SettingCheckBoxBase cb)
                    cb.Checked = cb.DefaultValue;
                else if (setting is SettingDropDownBase dd)
                    dd.SelectedIndex = dd.DefaultValue;

                setting.Save();
            }
        }

        /// <summary>
        /// Parses user-defined game options from an INI file.
        /// </summary>
        /// <param name="iniFile">The INI file.</param>
        /// <param name="readDynamicAttributes">
        /// Whether to read the dynamic <c>$</c> keys of the panel and its controls after the plain keys.
        /// The options window passes true only if <paramref name="iniFile"/> is its own INI file,
        /// not the GenericWindow.ini fallback.
        /// </param>
        public void ParseUserOptions(IniFile iniFile, bool readDynamicAttributes = false)
        {
            // $LeftClickAction=Disable closes the window that shows the panel.
            var reader = new INIAttributeReader(this, iniFile, () => (Parent ?? this).Disable(),
                adoptExisting: true, controlsWithDisableAction);

            GetAttributes(iniFile);

            // The controls are laid out inside the panel, so the panel takes its own position and size first.
            if (readDynamicAttributes)
                reader.ReadOwnPositionAndSize(this);

            ParseExtraControls(iniFile, Name + "ExtraControls");
            ReadChildControlAttributes(iniFile);

            if (!readDynamicAttributes)
                return;

            reader.ReadDynamicAttributes(this);
            reader.ReadLateAttributes(this);

            // OnChildAdded has registered the settings controls that $CC keys have created as direct children.
            // Register those that they have created deeper in the panel too.
            foreach (XNAControl control in reader.CreatedControls)
            {
                if (control is IUserSetting setting && !userSettings.Contains(setting))
                    userSettings.Add(setting);
            }
        }

        /// <summary>
        /// Registers the settings controls that are added as direct children, however they are added:
        /// also those that the INI file creates with <c>$CC</c>, which are added without being initialized.
        /// </summary>
        public override void OnChildAdded(XNAControl child)
        {
            base.OnChildAdded(child);

            if (child is IUserSetting setting)
                userSettings.Add(setting);
        }

        protected UserINISettings IniSettings { get; private set; }

        /// <summary>
        /// Saves the options of this panel.
        /// <returns>A bool that determines whether the 
        /// client needs to restart for changes to apply.</returns>
        /// </summary>
        public virtual bool Save()
        {
            bool restartRequired = false;
            foreach (var setting in userSettings)
                restartRequired = setting.Save() || restartRequired;

            return restartRequired;
        }

        /// <summary>
        /// Refreshes the panel's settings to account for possible
        /// changes that could affect the functionality.
        /// </summary>
        /// <returns>A bool that determines whether the 
        /// setting's value was changed.</returns>
        public virtual bool RefreshPanel()
        {
            bool valuesChanged = false;
            foreach (var setting in userSettings)
            {
                if (setting is IFileSetting fileSetting)
                    valuesChanged = fileSetting.RefreshSetting() || valuesChanged;
            }

            return valuesChanged;
        }

        /// <summary>
        /// Loads the options of this panel.
        /// </summary>
        public virtual void Load()
        {
            foreach (var setting in userSettings)
                setting.Load();
        }

        /// <summary>
        /// Enables or disables any options that should only be available when
        /// options window was opened in main menu.
        /// </summary>
        /// <param name="enable">If true enables options, disables if false.</param>
        public virtual void ToggleMainMenuOnlyOptions(bool enable)
        {
        }
    }
}
