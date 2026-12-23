using System;
using System.Collections.Generic;

using ClientCore;

using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace ClientGUI
{
    /// <summary>
    /// A sub-window to be displayed inside the game window.
    /// Supports easy reading of child controls' attributes from an INI file.
    /// </summary>
    public class XNAWindow : XNAWindowBase
    {
        private const string GENERIC_WINDOW_INI = "GenericWindow.ini";
        private const string GENERIC_WINDOW_SECTION = "GenericWindow";
        private const string EXTRA_CONTROLS = "ExtraControls";

        public XNAWindow(WindowManager windowManager) : base(windowManager)
        {
        }

        /// <summary>
        /// The controls that have the handler of <c>$LeftClickAction=Disable</c>,
        /// so that reading the INI file again does not add a second one.
        /// </summary>
        private readonly HashSet<XNAControl> controlsWithDisableAction = new HashSet<XNAControl>();

        /// <summary>
        /// The INI file that was used for theming this window.
        /// </summary>
        protected IniFile ThemeIni { get; set; }

        /// <summary>
        /// Whether the last call of <see cref="SetAttributesFromIni"/> found the window's own INI file,
        /// named after the window, in the theme folder or the base resource folder. If not, the window
        /// fell back to GenericWindow.ini. The dynamic <c>$</c> keys are only read from the window's own INI file.
        /// </summary>
        protected bool HasOwnIniFile { get; private set; }

        public override float Alpha
        {
            get
            {
                return 1.0f;
            }
        }

        protected virtual void SetAttributesFromIni()
        {
            string ownIniFileName = FormattableString.Invariant($"{Name}.ini");

            if (SafePath.GetFile(ProgramConstants.GetResourcePath(), ownIniFileName).Exists)
            {
                HasOwnIniFile = true;
                GetINIAttributes(new CCIniFile(SafePath.CombineFilePath(ProgramConstants.GetResourcePath(), ownIniFileName)));
            }
            else if (SafePath.GetFile(ProgramConstants.GetBaseResourcePath(), ownIniFileName).Exists)
            {
                HasOwnIniFile = true;
                GetINIAttributes(new CCIniFile(SafePath.CombineFilePath(ProgramConstants.GetBaseResourcePath(), ownIniFileName)));
            }
            else if (SafePath.GetFile(ProgramConstants.GetResourcePath(), GENERIC_WINDOW_INI).Exists)
            {
                HasOwnIniFile = false;
                GetINIAttributes(new CCIniFile(SafePath.CombineFilePath(ProgramConstants.GetResourcePath(), GENERIC_WINDOW_INI)));
            }
            else
            {
                HasOwnIniFile = false;
                GetINIAttributes(new CCIniFile(SafePath.CombineFilePath(ProgramConstants.GetBaseResourcePath(), GENERIC_WINDOW_INI)));
            }
        }

        /// <summary>
        /// Reads this window's attributes from an INI file.
        /// </summary>
        /// <remarks>
        /// The plain keys are read first: those of the window's section, or of [GenericWindow] if the window
        /// has no section, then [ExtraControls], then the sections of the other controls, children before
        /// their parents. If the INI file is the window's own file, the window's $X, $Y, $Width and $Height
        /// are applied before [ExtraControls], so that the controls are laid out inside the window's final size,
        /// and all the dynamic keys follow the plain keys, parents before their children, without the controls
        /// of nested windows.
        /// </remarks>
        protected virtual void GetINIAttributes(IniFile iniFile)
        {
            ThemeIni = iniFile;

            List<string> keys = iniFile.GetSectionKeys(Name);

            if (keys != null)
            {
                foreach (string key in keys)
                    ParseINIAttribute(iniFile, key, iniFile.GetStringValue(Name, key, String.Empty));
            }
            else
            {
                keys = iniFile.GetSectionKeys(GENERIC_WINDOW_SECTION);

                if (keys != null)
                {
                    foreach (string key in keys)
                        ParseINIAttribute(iniFile, key, iniFile.GetStringValue(GENERIC_WINDOW_SECTION, key, String.Empty));
                }
            }

            INIAttributeReader reader = CreateReader(iniFile);

            // The controls are laid out inside the window, so the window takes its own position and size first.
            if (HasOwnIniFile)
                reader.ReadOwnPositionAndSize(this);

            ParseExtraControls(iniFile, EXTRA_CONTROLS);
            ReadChildControlAttributes(iniFile);

            if (HasOwnIniFile)
            {
                reader.ReadDynamicAttributes(this);
                reader.ReadLateAttributes(this);
            }
        }

        /// <summary>
        /// Reads the INI attributes of a control that was built after the window read its INI file,
        /// and those of all its descendants, as the window reads those of its other controls: first the
        /// plain keys of the control and its descendants, then, only if the window read its own INI file
        /// and not GenericWindow.ini, their dynamic keys.
        /// </summary>
        /// <remarks>
        /// Unlike <see cref="INItializableWindow"/>'s ReadINIForControl, which reads the section of the
        /// given control only, this method reads the whole tree of the control.
        /// </remarks>
        /// <param name="control">The control. It must be in the window's tree.</param>
        protected void ReadINIForControl(XNAControl control)
        {
            if (ThemeIni == null)
                return;

            control.GetAttributes(ThemeIni);

            if (HasOwnIniFile)
            {
                INIAttributeReader reader = CreateReader(ThemeIni);
                reader.ReadDynamicAttributes(control);
                reader.ReadLateAttributes(control);
            }
        }

        public override void Initialize()
        {
            base.Initialize();

            SetAttributesFromIni();
        }

        private INIAttributeReader CreateReader(IniFile iniFile)
            => new INIAttributeReader(this, iniFile, Disable, adoptExisting: true, controlsWithDisableAction);
    }
}
