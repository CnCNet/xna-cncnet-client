using ClientCore;
using ClientCore.Extensions;
using ClientCore.I18N;
using ClientGUI.Settings;
using Microsoft.Xna.Framework;
using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ClientGUI
{
    public class INItializableWindow : XNAPanel
    {
        public INItializableWindow(WindowManager windowManager) : base(windowManager)
        {
        }

        protected CCIniFile ConfigIni { get; private set; }

        private bool hasCloseButton = false;
        private bool _initialized = false;
        private bool _updatingLayout = false;

        /// <summary>
        /// If not null, the client will read an INI file with this name
        /// instead of the window's name.
        /// </summary>
        protected string IniNameOverride { get; set; }

        public T FindChild<T>(string childName, StringComparison comparisonType = StringComparison.Ordinal, bool optional = false, bool recursive = true) where T : XNAControl
        {
            T child = ClientGUI.Extensions.XNAControlExtensions.FindChild<T>(this, childName, comparisonType, optional: true, recursive);

            if (child == null && !optional)
            {
                throw new INIConfigException($"Window {Name} requires a control named {childName}, but " +
                    (ConfigIni == null ? $"there is no {Name}.ini. " : $"{ConfigIni.FilePath} does not define it. ") +
                    "If you have updated the client, run the migration tool to update the INI files. " +
                    "If you have changed ReplaySupport or ClientGameType, see Docs/Migration.md.");
            }

            return child;
        }

        public List<T> FindChildrenStartWith<T>(string prefix, StringComparison comparisonType = StringComparison.Ordinal, bool recursive = true) where T : XNAControl
            => ClientGUI.Extensions.XNAControlExtensions.FindChildrenStartWith<T>(this, prefix, comparisonType, recursive);

        /// <summary>
        /// Attempts to locate the ini config file for the current control.
        /// Only return a config path if it exists.
        /// </summary>
        /// <returns>The ini config file path</returns>
        protected string GetConfigPath()
        {
            string iniFileName = string.IsNullOrWhiteSpace(IniNameOverride) ? Name : IniNameOverride;

            // get theme specific path
            FileInfo configIniPath = SafePath.GetFile(ProgramConstants.GetResourcePath(), FormattableString.Invariant($"{iniFileName}.ini"));
            if (configIniPath.Exists)
                return configIniPath.FullName;

            // get base path
            configIniPath = SafePath.GetFile(ProgramConstants.GetBaseResourcePath(), FormattableString.Invariant($"{iniFileName}.ini"));
            if (configIniPath.Exists)
                return configIniPath.FullName;

            if (iniFileName == Name)
                return null; // IniNameOverride must be null, no need to continue

            iniFileName = Name;

            // get theme specific path
            configIniPath = SafePath.GetFile(ProgramConstants.GetResourcePath(), FormattableString.Invariant($"{iniFileName}.ini"));
            if (configIniPath.Exists)
                return configIniPath.FullName;

            // get base path
            configIniPath = SafePath.GetFile(ProgramConstants.GetBaseResourcePath(), FormattableString.Invariant($"{iniFileName}.ini"));
            return configIniPath.Exists ? configIniPath.FullName : null;
        }

        public override void Initialize()
        {
            if (_initialized)
                throw new InvalidOperationException("INItializableWindow cannot be initialized twice.");

            string configIniPath = GetConfigPath();

            if (string.IsNullOrEmpty(configIniPath))
            {
                base.Initialize();
                return;
            }

            ReadINI(configIniPath);

            base.Initialize();

            _initialized = true;
        }

        /// <summary>
        /// Reads the INI file for the current name of the window again. Allows a window to change its name
        /// to switch to another layout. Controls that already exist are updated instead of being created again.
        /// </summary>
        protected void ReadINIForCurrentName()
        {
            string configIniPath = GetConfigPath()
                ?? throw new INIConfigException($"There is no {Name}.ini. If you have updated the client, run the migration tool to update the INI files.");

            _updatingLayout = true;
            ReadINI(configIniPath);

            // The new INI file can also have sections for controls that only the previous one has created
            List<string> readControls = new[] { Name, "$ExtraControls" }
                .SelectMany(sectionName => ConfigIni.GetSection(sectionName)?.Keys ?? [])
                .Where(kvp => kvp.Key.StartsWith("$CC"))
                .Select(kvp => kvp.Value.Split(':')[0])
                .ToList();

            foreach (XNAControl child in Children.Where(child => !readControls.Contains(child.Name)).ToList())
                ReadINIForControl(child);

            _updatingLayout = false;
        }

        private void ReadINI(string configIniPath)
        {
            ConfigIni = new CCIniFile(configIniPath);

            ReadINIForControl(this);
            ReadLateAttributesForControl(this);

            ParseExtraControls();

            // The parent of a check box can be defined after it
            foreach (SettingCheckBoxBase checkBox in Children.OfType<SettingCheckBoxBase>().Where(checkBox => checkBox.ParentCheckBoxName != null))
                checkBox.FindParentCheckBox();
        }

        /// <summary>
        /// Called for every child control that is defined in the INI file, before its attributes are read.
        /// Allows a window to set up what the INI file can't define but its attributes can change or depend on,
        /// like tabs, columns, or a text that is only known at runtime.
        /// </summary>
        /// <param name="child">The new child control.</param>
        protected virtual void SetUpChildControl(XNAControl child)
        {
        }

        private void ParseExtraControls()
        {
            var section = ConfigIni.GetSection("$ExtraControls");

            if (section == null)
                return;

            foreach (var kvp in section.Keys)
            {
                if (!kvp.Key.StartsWith("$CC"))
                    continue;

                string[] parts = kvp.Value.Split(':');
                if (parts.Length != 2)
                    throw new ClientConfigurationException("Invalid $ExtraControl specified in " + Name + ": " + kvp.Value);

                XNAControl existingChild = Children.FirstOrDefault(child => child.Name == parts[0]);

                if (existingChild == null)
                {
                    var control = CreateChildControl(this, kvp.Value);
                    control.Name = parts[0];
                    control.DrawOrder = -Children.Count;
                    InitializeChildControl(control);
                }
                else if (_updatingLayout)
                {
                    ReadINIForControl(existingChild);
                }
            }
        }

        protected override void ParseControlINIAttribute(IniFile iniFile, string key, string value)
        {
            if (key == "HasCloseButton")
                hasCloseButton = iniFile.GetBooleanValue(Name, key, hasCloseButton);

            base.ParseControlINIAttribute(iniFile, key, value);
        }

        /// <summary>
        /// Reads the attributes of a control from the INI file.
        /// </summary>
        /// <param name="control">The control.</param>
        protected internal void ReadINIForControl(XNAControl control)
        {
            var section = ConfigIni.GetSection(control.Name);
            if (section == null)
                return;

            if (Parser.Instance == null)
                _ = new Parser(WindowManager); // Note: Parser.Instance will be set by calling new Parser()

            Parser.Instance.SetPrimaryControl(this);

            // shorthand for localization function
            static string Localize(XNAControl control, string attributeName, string defaultValue, TranslationNotificationLevel notificationLevel = TranslationNotificationLevel.Default)
                => Translation.Instance.LookUp(control, attributeName, defaultValue, notificationLevel);

            foreach (var kvp in section.Keys)
            {
                if (kvp.Key.StartsWith("$CC"))
                {
                    XNAControl existingChild = _updatingLayout
                        ? control.Children.FirstOrDefault(child => child.Name == kvp.Value.Split(':')[0])
                        : null;

                    if (existingChild != null)
                        ReadINIForControl(existingChild);
                    else
                        InitializeChildControl(CreateChildControl(control, kvp.Value));

                    // The child may have created a window that has been reading its own INI file
                    Parser.Instance.SetPrimaryControl(this);
                }
                else if (kvp.Key == "$X")
                {
                    control.X = Parser.Instance.GetExprValue(
                        Localize(control, kvp.Key, kvp.Value, TranslationNotificationLevel.Verbose), control);
                }
                else if (kvp.Key == "$Y")
                {
                    control.Y = Parser.Instance.GetExprValue(
                        Localize(control, kvp.Key, kvp.Value, TranslationNotificationLevel.Verbose), control);
                }
                else if (kvp.Key == "$Width")
                {
                    control.Width = Parser.Instance.GetExprValue(
                        Localize(control, kvp.Key, kvp.Value, TranslationNotificationLevel.Verbose), control);
                }
                else if (kvp.Key == "$Height")
                {
                    control.Height = Parser.Instance.GetExprValue(
                        Localize(control, kvp.Key, kvp.Value, TranslationNotificationLevel.Verbose), control);
                }
                else if (kvp.Key == "$TextAnchor" && control is XNALabel)
                {
                    // TODO refactor these to be more object-oriented
                    ((XNALabel)control).TextAnchor = (LabelTextAnchorInfo)Enum.Parse(typeof(LabelTextAnchorInfo), kvp.Value);
                }
                else if (kvp.Key == "$AnchorPoint" && control is XNALabel)
                {
                    string[] parts = kvp.Value.Split(',');
                    if (parts.Length != 2)
                        throw new FormatException("Invalid format for AnchorPoint: " + kvp.Value);
                    ((XNALabel)control).AnchorPoint = new Vector2(Parser.Instance.GetExprValue(parts[0], control), Parser.Instance.GetExprValue(parts[1], control));
                }
                else if (kvp.Key == "$OverscrollMargin" && control is XNAScrollPanel scrollPanel)
                {
                    string[] parts = kvp.Value.Split(',');
                    (int X, int Y) values = parts
                        .Select(s => Parser.Instance.GetExprValue(s, control))
                        .ToArray().AsTuple2();
                    scrollPanel.OverscrollMargin = new(values.X, values.Y);
                }
                else if (kvp.Key == "$OverscrollMarginX" && control is XNAScrollPanel scrollPanel1)
                {
                    scrollPanel1.OverscrollMargin = scrollPanel1.OverscrollMargin with
                    {
                        X = Parser.Instance.GetExprValue(kvp.Value, control)
                    };
                }
                else if (kvp.Key == "$OverscrollMarginY" && control is XNAScrollPanel scrollPanel2)
                {
                    scrollPanel2.OverscrollMargin = scrollPanel2.OverscrollMargin with
                    {
                        Y = Parser.Instance.GetExprValue(kvp.Value, control)
                    };
                }
                else if (kvp.Key == "$LeftClickAction")
                {
                    if (kvp.Value == "Disable")
                        control.LeftClick += (s, e) => Disable();
                }
                else
                {
                    control.ParseINIAttribute(ConfigIni, kvp.Key, kvp.Value);
                }
            }

            if (control is IFileSetting fileSetting)
                fileSetting.ParseFiles(section);
        }

        /// <summary>
        /// Reads a second set of attributes for a control's child controls.
        /// Enables linking controls to controls that are defined after them.
        /// </summary>
        private void ReadLateAttributesForControl(XNAControl control)
        {
            var section = ConfigIni.GetSection(control.Name);
            if (section == null)
                return;

            var children = Children.ToList();
            foreach (var child in children)
            {
                // This logic should also be enabled for other types in the future,
                // but it requires changes in XNAUI
                if (!(child is XNATextBox))
                    continue;

                var childSection = ConfigIni.GetSection(child.Name);
                if (childSection == null)
                    continue;

                string nextControl = childSection.GetStringValue("NextControl", null);
                if (!string.IsNullOrWhiteSpace(nextControl))
                {
                    var otherChild = children.Find(c => c.Name == nextControl);
                    if (otherChild != null)
                        ((XNATextBox)child).NextControl = otherChild;
                }

                string previousControl = childSection.GetStringValue("PreviousControl", null);
                if (!string.IsNullOrWhiteSpace(previousControl))
                {
                    var otherChild = children.Find(c => c.Name == previousControl);
                    if (otherChild != null)
                        ((XNATextBox)child).PreviousControl = otherChild;
                }
            }
        }

        /// <summary>
        /// Reads the attributes of a newly created child control and initializes it,
        /// along with its sub-controls if it is a composite control.
        /// </summary>
        private void InitializeChildControl(XNAControl child)
        {
            SetUpChildControl(child);
            ReadINIForControl(child);
            child.Initialize();

            if (child is ICompositeControl composite)
            {
                foreach (var sc in composite.SubControls)
                {
                    ReadINIForControl(sc);
                    sc.Initialize();
                }
            }
        }

        private XNAControl CreateChildControl(XNAControl parent, string keyValue)
        {
            string[] parts = keyValue.Split(new char[] { ':' }, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length != 2)
                throw new INIConfigException("Invalid child control definition " + keyValue);

            string childName = parts[0];
            if (string.IsNullOrEmpty(childName))
                throw new INIConfigException("Empty name in child control definition for " + parent.Name);

            XNAControl childControl = ClientGUICreator.GetXnaControl(parts[1]);

            if (Array.Exists(childName.ToCharArray(), c => !char.IsLetterOrDigit(c) && c != '_'))
                Logger.Log($"WARNING: Expressions can only use names of controls that consist of letters, digits and underscores. Offending name: {childName} in {ConfigIni.FilePath}");

            childControl.Name = childName;
            parent.AddChildWithoutInitialize(childControl);
            return childControl;
        }
    }
}
