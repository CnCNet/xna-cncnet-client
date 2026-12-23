using ClientCore;
using ClientCore.Launch;
using ClientGUI.Settings;
using Microsoft.Xna.Framework;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System.Collections.Generic;
using System.Linq;

namespace ClientGUI
{
    /// <summary>
    /// A base class for all option panels.
    /// Handles custom game-specific panel options
    /// defined in INI files.
    /// </summary>
    public abstract class XNAOptionsPanel : XNAPanel
    {
        public XNAOptionsPanel(WindowManager windowManager, 
            UserINISettings iniSettings) : base(windowManager)
        {
            IniSettings = iniSettings;
            BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 128), 2, 2);
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.STRETCHED;
        }

        private readonly List<IUserSetting> userSettings = new List<IUserSetting>();
        private readonly List<XNAControl> controlsAddedByCode = new List<XNAControl>();

        private INItializableWindow ParentWindow => (INItializableWindow)Parent;

        public override void Initialize()
        {
            base.Initialize();

            userSettings.AddRange(FindUserSettings(Children));

            foreach (SettingCheckBoxBase checkBox in userSettings.OfType<SettingCheckBoxBase>())
            {
                if (checkBox.ParentCheckBoxName != null)
                    checkBox.FindParentCheckBox();
            }

            GameSessionManager.GameExited += GameProcessExited_Callback;
        }

        private static IEnumerable<IUserSetting> FindUserSettings(IEnumerable<XNAControl> controls)
            => controls.SelectMany(control => control is IUserSetting setting ? [setting] : FindUserSettings(control.Children));

        /// <summary>
        /// Finds a control that the INI file of the window has to define.
        /// </summary>
        /// <param name="childName">The name of the control.</param>
        protected T FindChild<T>(string childName) where T : XNAControl
            => ParentWindow.FindChild<T>(childName);

        /// <summary>
        /// Reads the attributes of a control that the panel creates in its code from the INI file.
        /// </summary>
        /// <param name="control">The control.</param>
        protected void ReadINIForControl(XNAControl control) => ParentWindow.ReadINIForControl(control);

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

        public override void AddChild(XNAControl child)
        {
            base.AddChild(child);

            controlsAddedByCode.Add(child);

            if (child is IUserSetting setting)
                userSettings.Add(setting);
        }

        /// <summary>
        /// Reads the attributes of the controls that the panel creates in its code from the INI file.
        /// </summary>
        public void ReadINIForControlsAddedByCode() => ReadINIForControls(controlsAddedByCode);

        private void ReadINIForControls(IEnumerable<XNAControl> controls)
        {
            foreach (XNAControl control in controls)
            {
                ReadINIForControls(control.Children);
                ReadINIForControl(control);
            }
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
