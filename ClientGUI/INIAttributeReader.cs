#nullable enable
using System;
using System.Linq;

using ClientCore;
using ClientCore.Extensions;
using ClientCore.I18N;

using ClientGUI.Settings;

using Microsoft.Xna.Framework;

using Rampastring.Tools;
using Rampastring.XNAUI.XNAControls;

namespace ClientGUI;

/// <summary>
/// Reads the INI layout of a window: the <c>$CC</c> child declarations, the dynamic <c>$</c> keys
/// and the plain keys of a control's section, the late NextControl/PreviousControl attributes and
/// the <c>[$ExtraControls]</c> section.
/// </summary>
/// <remarks>
/// This is the reader that <see cref="INItializableWindow"/> uses. Before it reads a section, it makes
/// the root control the primary control of <see cref="Parser"/>, so expressions find controls by name
/// anywhere in the root's tree. A nested <see cref="INItializableWindow"/> that a <c>$CC</c> key creates
/// makes itself the primary control when it is initialized, so the keys after that <c>$CC</c> key in
/// the same section find controls in the nested window instead, until the next section is read.
/// A <c>$CC</c> key always creates a new child, even if one with the same name exists already.
/// </remarks>
internal sealed class INIAttributeReader
{
    private readonly XNAControl root;
    private readonly IniFile iniFile;
    private readonly Action disableRoot;

    /// <param name="root">
    /// The window whose layout is read. It is the parser's primary control, the parent of the
    /// <c>[$ExtraControls]</c> controls, and its direct children get the late attributes.
    /// </param>
    /// <param name="iniFile">The INI file to read the layout from.</param>
    /// <param name="disableRoot">The action of <c>$LeftClickAction=Disable</c>.</param>
    public INIAttributeReader(XNAControl root, IniFile iniFile, Action disableRoot)
    {
        this.root = root;
        this.iniFile = iniFile;
        this.disableRoot = disableRoot;
    }

    /// <summary>
    /// Applies the keys of the control's section in order. A <c>$CC</c> key creates a child, reads
    /// its section and initializes it before the next key is read.
    /// </summary>
    public void ReadSection(XNAControl control)
    {
        IniSection? section = iniFile.GetSection(control.Name);

        if (section == null)
            return;

        Parser.Instance.SetPrimaryControl(root);

        foreach (var kvp in section.Keys)
        {
            if (kvp.Key.StartsWith("$CC", StringComparison.Ordinal))
                ReadChildDeclaration(control, kvp.Value);
            else if (!TryReadDynamicAttribute(control, kvp.Key, kvp.Value))
                control.ParseINIAttribute(iniFile, kvp.Key, kvp.Value);
        }
    }

    /// <summary>
    /// Reads a second set of attributes for the root's child controls.
    /// Enables linking controls to controls that are defined after them.
    /// </summary>
    /// <remarks>
    /// It does nothing if <paramref name="control"/> has no section. Otherwise it handles the
    /// <see cref="XNATextBox"/> children of the root, whichever control is given.
    /// </remarks>
    public void ReadLateAttributes(XNAControl control)
    {
        IniSection? section = iniFile.GetSection(control.Name);

        if (section == null)
            return;

        var children = root.Children.ToList();
        foreach (var child in children)
        {
            // This logic should also be enabled for other types in the future,
            // but it requires changes in XNAUI
            if (!(child is XNATextBox))
                continue;

            IniSection? childSection = iniFile.GetSection(child.Name);

            if (childSection == null)
                continue;

            string? nextControl = childSection.GetStringValue("NextControl", null);
            if (!string.IsNullOrWhiteSpace(nextControl))
            {
                var otherChild = children.Find(c => c.Name == nextControl);
                if (otherChild != null)
                    ((XNATextBox)child).NextControl = otherChild;
            }

            string? previousControl = childSection.GetStringValue("PreviousControl", null);
            if (!string.IsNullOrWhiteSpace(previousControl))
            {
                var otherChild = children.Find(c => c.Name == previousControl);
                if (otherChild != null)
                    ((XNATextBox)child).PreviousControl = otherChild;
            }
        }
    }

    /// <summary>
    /// Creates the controls of the <c>[$ExtraControls]</c> section as children of the root, unless the
    /// root already has a direct child with that name, and reads their sections. They are not initialized.
    /// </summary>
    public void ReadExtraControls()
    {
        IniSection? section = iniFile.GetSection("$ExtraControls");

        if (section == null)
            return;

        foreach (var kvp in section.Keys)
        {
            if (!kvp.Key.StartsWith("$CC", StringComparison.Ordinal))
                continue;

            string[] parts = kvp.Value.Split(':');
            if (parts.Length != 2)
                throw new ClientConfigurationException("Invalid $ExtraControl specified in " + root.Name + ": " + kvp.Value);

            if (!root.Children.Any(child => child.Name == parts[0]))
            {
                var control = CreateChildControl(root, kvp.Value);
                control.Name = parts[0];
                control.DrawOrder = -root.Children.Count;
                ReadSectionOfCreatedControl(control);
            }
        }
    }

    /// <summary>
    /// Handles a <c>$CC</c> key: creates the declared child, reads its section and initializes it.
    /// For a composite control it then does the same for each sub-control.
    /// </summary>
    private void ReadChildDeclaration(XNAControl parent, string declaration)
    {
        var child = CreateChildControl(parent, declaration);

        ReadSectionOfCreatedControl(child);
        child.Initialize();

        if (child is ICompositeControl composite)
        {
            foreach (var sc in composite.SubControls)
            {
                ReadSectionOfCreatedControl(sc);
                sc.Initialize();
            }
        }
    }

    /// <summary>
    /// Reads the whole section of a control that this reader has created. A file setting then reads its
    /// lists of files, which it otherwise reads in a GetAttributes override that the reader does not call.
    /// </summary>
    private void ReadSectionOfCreatedControl(XNAControl control)
    {
        ReadSection(control);

        if (control is IFileSetting fileSetting)
            fileSetting.ReadFileLists(iniFile);
    }

    /// <summary>
    /// Applies one of the dynamic <c>$</c> keys.
    /// </summary>
    /// <returns>False if the key is not a dynamic key for this type of control.</returns>
    private bool TryReadDynamicAttribute(XNAControl control, string key, string value)
    {
        if (key == "$X")
        {
            control.X = Parser.Instance.GetExprValue(Localize(control, key, value), control);
        }
        else if (key == "$Y")
        {
            control.Y = Parser.Instance.GetExprValue(Localize(control, key, value), control);
        }
        else if (key == "$Width")
        {
            control.Width = Parser.Instance.GetExprValue(Localize(control, key, value), control);
        }
        else if (key == "$Height")
        {
            control.Height = Parser.Instance.GetExprValue(Localize(control, key, value), control);
        }
        else if (key == "$TextAnchor" && control is XNALabel)
        {
            // TODO refactor these to be more object-oriented
            ((XNALabel)control).TextAnchor = (LabelTextAnchorInfo)Enum.Parse(typeof(LabelTextAnchorInfo), value);
        }
        else if (key == "$AnchorPoint" && control is XNALabel)
        {
            string[] parts = value.Split(',');
            if (parts.Length != 2)
                throw new FormatException("Invalid format for AnchorPoint: " + value);

            ((XNALabel)control).AnchorPoint = new Vector2(Parser.Instance.GetExprValue(parts[0], control), Parser.Instance.GetExprValue(parts[1], control));
        }
        else if (key == "$OverscrollMargin" && control is XNAScrollPanel scrollPanel)
        {
            string[] parts = value.Split(',');
            (int X, int Y) values = parts
                .Select(s => Parser.Instance.GetExprValue(s, control))
                .ToArray().AsTuple2();
            scrollPanel.OverscrollMargin = new(values.X, values.Y);
        }
        else if (key == "$OverscrollMarginX" && control is XNAScrollPanel scrollPanel1)
        {
            scrollPanel1.OverscrollMargin = scrollPanel1.OverscrollMargin with
            {
                X = Parser.Instance.GetExprValue(value, control)
            };
        }
        else if (key == "$OverscrollMarginY" && control is XNAScrollPanel scrollPanel2)
        {
            scrollPanel2.OverscrollMargin = scrollPanel2.OverscrollMargin with
            {
                Y = Parser.Instance.GetExprValue(value, control)
            };
        }
        else if (key == "$LeftClickAction")
        {
            if (value == "Disable")
                control.LeftClick += (s, e) => disableRoot();
        }
        else
        {
            return false;
        }

        return true;
    }

    private static string Localize(XNAControl control, string attributeName, string defaultValue)
        => Translation.Instance.LookUp(control, attributeName, defaultValue, TranslationNotificationLevel.Verbose);

    private static XNAControl CreateChildControl(XNAControl parent, string keyValue)
    {
        string[] parts = keyValue.Split(new char[] { ':' }, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length != 2)
            throw new INIConfigException("Invalid child control definition " + keyValue);

        string childName = parts[0];
        if (string.IsNullOrEmpty(childName))
            throw new INIConfigException("Empty name in child control definition for " + parent.Name);

        XNAControl childControl = ClientGUICreator.GetXnaControl(parts[1]);

        if (Array.Exists(childName.ToCharArray(), c => !char.IsLetterOrDigit(c) && c != '_'))
            throw new INIConfigException("Names of INItializableWindow child controls must consist of letters, digits and underscores only. Offending name: " + parts[0]);

        childControl.Name = childName;
        parent.AddChildWithoutInitialize(childControl);

        return childControl;
    }
}
