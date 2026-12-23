#nullable enable
using System;
using System.Collections.Generic;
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
/// <para>
/// <see cref="INItializableWindow"/> uses the reader with <see cref="ReadSection"/>: a <c>$CC</c> key always
/// creates a new child, even if one with the same name exists already.
/// </para>
/// <para>
/// Classic windows (<see cref="XNAWindow"/>), options panels and panels that read their own INI file through
/// <see cref="INILayout"/> have already read the plain keys of their controls when they use the reader, so they
/// use <see cref="ReadDynamicAttributes"/> in adopt-existing mode.
/// There a <c>$CC</c> key adopts a direct child of that name that the code has built, instead of creating
/// a second control.
/// </para>
/// <para>
/// Expressions find controls by name anywhere in the root's tree, or anywhere in the options window if the root
/// is an options panel: the reader makes the root, or that window, the primary control of <see cref="Parser"/>
/// before it evaluates an expression. Each public method restores the previous primary control when it returns,
/// so a window that is initialized while another window's section is read does not change where the names in the
/// rest of that section are found.
/// </para>
/// <para>
/// In adopt-existing mode, an error in a key is rethrown as an <see cref="INIConfigException"/> that names the
/// section, the key, the root and the INI file, because classic windows read keys that older INI files may
/// contain without effect. Without adopt-existing mode, errors keep the types and messages that
/// INItializableWindow has always given them.
/// </para>
/// </remarks>
internal sealed class INIAttributeReader
{
    private readonly XNAControl root;
    private readonly IniFile iniFile;
    private readonly Action disableRoot;
    private readonly bool adoptExisting;
    private readonly ISet<XNAControl>? controlsWithDisableAction;

    /// <summary>
    /// The controls that this reader has created or adopted. The reader reads each of them only once.
    /// </summary>
    private readonly HashSet<XNAControl> handledControls = new();

    private readonly List<XNAControl> createdControls = new();

    /// <summary>
    /// For each control that <see cref="ReadOwnPositionAndSize"/> has read, its position and size from before that,
    /// updated with each key that <see cref="ReadOwnKeyAgain"/> has applied since.
    /// </summary>
    private readonly Dictionary<XNAControl, Rectangle> rectanglesForReadingAgain = new();

    /// <summary>
    /// Creates a reader that always creates the controls of <c>$CC</c> keys, as INItializableWindow needs.
    /// </summary>
    /// <param name="root">
    /// The window whose layout is read. It is the parser's primary control, the parent of the
    /// <c>[$ExtraControls]</c> controls, and its direct children get the late attributes.
    /// </param>
    /// <param name="iniFile">The INI file to read the layout from.</param>
    /// <param name="disableRoot">The action of <c>$LeftClickAction=Disable</c>.</param>
    public INIAttributeReader(XNAControl root, IniFile iniFile, Action disableRoot)
        : this(root, iniFile, disableRoot, adoptExisting: false, controlsWithDisableAction: null)
    {
    }

    /// <summary>
    /// Creates a reader that can adopt the controls that the code has built, as classic windows,
    /// options panels and <see cref="INILayout"/> need.
    /// </summary>
    /// <param name="root">
    /// The window or panel whose layout is read. It is the parser's primary control, unless it is an options
    /// panel: then the options window is.
    /// </param>
    /// <param name="iniFile">The INI file to read the layout from.</param>
    /// <param name="disableRoot">The action of <c>$LeftClickAction=Disable</c>.</param>
    /// <param name="adoptExisting">
    /// If true, a <c>$CC</c> key adopts a direct child of the section's control that has the declared name
    /// and that this reader has not created or adopted yet, instead of creating a new child, and the late
    /// attributes cover the whole tree of the given control.
    /// </param>
    /// <param name="controlsWithDisableAction">
    /// If not null, the controls that have the <c>$LeftClickAction=Disable</c> handler already. The reader adds
    /// a handler only to a control that is not in the set, and adds the control to it. A window that reads its
    /// INI file more than once keeps the set, so that its controls never get the handler twice.
    /// </param>
    public INIAttributeReader(XNAControl root, IniFile iniFile, Action disableRoot,
        bool adoptExisting, ISet<XNAControl>? controlsWithDisableAction)
    {
        this.root = root;
        this.iniFile = iniFile;
        this.disableRoot = disableRoot;
        this.adoptExisting = adoptExisting;
        this.controlsWithDisableAction = controlsWithDisableAction;
    }

    /// <summary>
    /// The controls that this reader has created, in the order of creation, with the sub-controls
    /// of composite controls. Adopted controls are not in the list.
    /// </summary>
    public IReadOnlyList<XNAControl> CreatedControls => createdControls;

    /// <summary>
    /// Applies the keys of the control's section in order. A <c>$CC</c> key creates a child, reads
    /// its section and initializes it before the next key is read.
    /// </summary>
    public void ReadSection(XNAControl control) => KeepPrimaryControl(() => ReadSectionKeys(control));

    /// <summary>
    /// Applies the dynamic keys, those that start with <c>$</c>, of the control's section and of the sections
    /// of its descendants. The plain keys are left out, because the classic INI reading has applied them already.
    /// </summary>
    /// <remarks>
    /// The control's keys are applied in section order. A <c>$CC</c> key adopts or creates a child there
    /// (see <see cref="INIAttributeReader(XNAControl, IniFile, Action, bool, ISet{XNAControl})"/>): an adopted
    /// child's dynamic keys and those of its descendants are applied at once, and a created child gets its whole
    /// section, as in <see cref="ReadSection"/>. Then the children that are not created or adopted yet follow in
    /// their order, parent first. A child that is a window is skipped, with its descendants, because it reads its
    /// own INI file. If this reader has already read the control's position and size with
    /// <see cref="ReadOwnPositionAndSize"/>, it evaluates these keys again from the values before that, so that a
    /// key such as <c>$Width=getWidth($Self) + 100</c> applies once. The control keeps each value until its key is
    /// read again, so that the children of the <c>$CC</c> keys above it are laid out inside the final size too.
    /// </remarks>
    public void ReadDynamicAttributes(XNAControl control) => KeepPrimaryControl(() => ReadDynamicAttributesOfTree(control));

    /// <summary>
    /// Applies the <c>$X</c>, <c>$Y</c>, <c>$Width</c> and <c>$Height</c> keys of the control's own section, in
    /// section order, so that the control has its position and size before the plain keys of its descendants,
    /// such as DistanceFromRightBorder or FillHeight, lay them out inside it.
    /// </summary>
    /// <remarks>
    /// The keys of the descendants are not read. A key that cannot be evaluated yet, such as one that names
    /// a control that a <c>$CC</c> key creates later, is skipped here: <see cref="ReadDynamicAttributes"/>
    /// of the same reader evaluates all the keys again, from the position and size that the control had before
    /// this method, and reports such an error with its location.
    /// </remarks>
    public void ReadOwnPositionAndSize(XNAControl control) => KeepPrimaryControl(() =>
    {
        IniSection? section = iniFile.GetSection(control.Name);

        if (section == null)
            return;

        rectanglesForReadingAgain[control] = control.ClientRectangle;

        foreach (var kvp in section.Keys)
        {
            if (!IsPositionOrSizeKey(kvp.Key))
                continue;

            try
            {
                TryReadDynamicAttribute(control, kvp.Key, kvp.Value);
            }
            catch (Exception)
            {
                // Left for ReadDynamicAttributes, which reads the key again and reports the error.
            }
        }
    });

    /// <summary>
    /// Reads a second set of attributes for text boxes: NextControl and PreviousControl.
    /// Enables linking controls to controls that are defined after them.
    /// </summary>
    /// <remarks>
    /// Without adopt-existing mode it does nothing if <paramref name="control"/> has no section, and otherwise
    /// it handles the <see cref="XNATextBox"/> children of the root, whichever control is given, and finds the
    /// linked controls among them. In adopt-existing mode it handles every text box in the tree of
    /// <paramref name="control"/> and finds the linked controls in the tree of the root, without the
    /// descendants of nested windows.
    /// </remarks>
    public void ReadLateAttributes(XNAControl control) => KeepPrimaryControl(() =>
    {
        if (adoptExisting)
            ReadLateAttributesOfTree(control);
        else
            ReadLateAttributesOfRootChildren(control);
    });

    /// <summary>
    /// Creates the controls of the <c>[$ExtraControls]</c> section as children of the root, unless the
    /// root already has a direct child with that name, and reads their sections. They are not initialized.
    /// </summary>
    public void ReadExtraControls() => KeepPrimaryControl(CreateExtraControls);

    /// <summary>
    /// Checks whether the control reads its own INI file, so that the reading of another control's tree stops at it.
    /// </summary>
    internal static bool IsWindow(XNAControl control) => control is XNAWindowBase || control is INItializableWindow;

    /// <summary>
    /// Runs a read and then gives the parser back the primary control that it had before.
    /// </summary>
    private static void KeepPrimaryControl(Action read)
    {
        XNAControl? previousPrimaryControl = Parser.Instance?.PrimaryControl;

        try
        {
            read();
        }
        finally
        {
            Parser.Instance?.SetPrimaryControl(previousPrimaryControl);
        }
    }

    private static bool IsPositionOrSizeKey(string key) => key is "$X" or "$Y" or "$Width" or "$Height";

    /// <summary>
    /// Applies a <c>$X</c>, <c>$Y</c>, <c>$Width</c> or <c>$Height</c> key of a control for which
    /// <see cref="ReadOwnPositionAndSize"/> has applied these keys already. The key is evaluated as if that had not
    /// happened, and only the value of this key changes, so that the control keeps its final size in between.
    /// </summary>
    private void ReadOwnKeyAgain(XNAControl control, string key, string value)
    {
        Rectangle rectangle = control.ClientRectangle;

        control.ClientRectangle = rectanglesForReadingAgain[control];
        TryReadDynamicAttribute(control, key, value);
        Rectangle newRectangle = control.ClientRectangle;

        rectanglesForReadingAgain[control] = newRectangle;

        control.ClientRectangle = key switch
        {
            "$X" => rectangle with { X = newRectangle.X },
            "$Y" => rectangle with { Y = newRectangle.Y },
            "$Width" => rectangle with { Width = newRectangle.Width },
            _ => rectangle with { Height = newRectangle.Height },
        };
    }

    private void CreateExtraControls()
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
                createdControls.Add(control);
                control.Name = parts[0];
                control.DrawOrder = -root.Children.Count;
                ReadSectionOfCreatedControl(control);
            }
        }
    }

    private void ReadSectionKeys(XNAControl control)
    {
        IniSection? section = iniFile.GetSection(control.Name);

        if (section == null)
            return;

        foreach (var kvp in section.Keys)
        {
            if (kvp.Key.StartsWith("$CC", StringComparison.Ordinal))
            {
                ReadChildDeclaration(control, kvp.Key, kvp.Value);
                continue;
            }

            try
            {
                if (!TryReadDynamicAttribute(control, kvp.Key, kvp.Value))
                    control.ParseINIAttribute(iniFile, kvp.Key, kvp.Value);
            }
            catch (Exception ex) when (adoptExisting)
            {
                throw CreateKeyException(control, kvp.Key, kvp.Value, ex);
            }
        }
    }

    /// <summary>
    /// Reads the whole section of a control that this reader has created. A file setting then reads its
    /// lists of files, which it otherwise reads in a GetAttributes override that the reader does not call.
    /// </summary>
    private void ReadSectionOfCreatedControl(XNAControl control)
    {
        ReadSectionKeys(control);

        if (control is IFileSetting fileSetting)
            fileSetting.ReadFileLists(iniFile);
    }

    private void ReadDynamicAttributesOfTree(XNAControl control)
    {
        ReadDynamicKeys(control);

        foreach (XNAControl child in control.Children.ToList())
        {
            if (!handledControls.Contains(child) && !IsWindow(child))
                ReadDynamicAttributesOfTree(child);
        }
    }

    /// <summary>
    /// Applies the keys of the control's section that start with <c>$</c>, in section order.
    /// </summary>
    private void ReadDynamicKeys(XNAControl control)
    {
        IniSection? section = iniFile.GetSection(control.Name);

        if (section == null)
            return;

        foreach (var kvp in section.Keys)
        {
            if (kvp.Key.StartsWith("$CC", StringComparison.Ordinal))
            {
                ReadChildDeclaration(control, kvp.Key, kvp.Value);
                continue;
            }

            if (!kvp.Key.StartsWith("$", StringComparison.Ordinal))
                continue;

            try
            {
                if (IsPositionOrSizeKey(kvp.Key) && rectanglesForReadingAgain.ContainsKey(control))
                    ReadOwnKeyAgain(control, kvp.Key, kvp.Value);
                else
                    TryReadDynamicAttribute(control, kvp.Key, kvp.Value);
            }
            catch (Exception ex) when (adoptExisting)
            {
                throw CreateKeyException(control, kvp.Key, kvp.Value, ex);
            }
        }
    }

    /// <summary>
    /// Handles a <c>$CC</c> key. In adopt-existing mode, it adopts an existing child if there is one.
    /// Otherwise it creates the declared child, reads its section and initializes it. For a composite
    /// control it then does the same for each sub-control.
    /// </summary>
    private void ReadChildDeclaration(XNAControl parent, string key, string declaration)
    {
        XNAControl? existingChild;
        XNAControl child;

        try
        {
            existingChild = adoptExisting ? FindChildToAdopt(parent, declaration) : null;
            child = existingChild ?? CreateChildControl(parent, declaration);
        }
        catch (Exception ex) when (adoptExisting)
        {
            throw CreateKeyException(parent, key, declaration, ex);
        }

        if (existingChild != null)
        {
            AdoptChild(existingChild);
            return;
        }

        handledControls.Add(child);
        createdControls.Add(child);

        ReadSectionOfCreatedControl(child);
        child.Initialize();

        if (child is ICompositeControl composite)
        {
            foreach (var sc in composite.SubControls)
            {
                handledControls.Add(sc);
                createdControls.Add(sc);
                ReadSectionOfCreatedControl(sc);
                sc.Initialize();
            }
        }
    }

    /// <summary>
    /// Finds the direct child of <paramref name="parent"/> that a <c>$CC</c> key declares and that this
    /// reader has not created or adopted yet.
    /// </summary>
    /// <returns>The child, or null if there is none.</returns>
    /// <exception cref="INIConfigException">The child is not of the declared type or a type derived from it.</exception>
    private XNAControl? FindChildToAdopt(XNAControl parent, string declaration)
    {
        string[] parts = SplitChildDeclaration(declaration);
        string childName = parts[0];
        string declaredTypeName = parts[1];

        XNAControl? child = parent.Children.FirstOrDefault(c => c.Name == childName && !handledControls.Contains(c));

        if (child == null)
            return null;

        if (!IsOfTypeOrDerivedType(child, declaredTypeName))
        {
            throw new INIConfigException("Cannot adopt control " + childName + " in " + root.Name + ": it is declared as " +
                declaredTypeName + ", but the existing control is a " + child.GetType().Name + ".");
        }

        return child;
    }

    /// <summary>
    /// Checks whether the type of the control, or one of its base types, has the given name. Unlike
    /// creation, this does not need the type to be registered with <see cref="ClientGUICreator"/>, which
    /// many types of the controls that the code builds, such as GameListBox, are not.
    /// </summary>
    private static bool IsOfTypeOrDerivedType(XNAControl control, string typeName)
    {
        for (Type? type = control.GetType(); type != null; type = type.BaseType)
        {
            if (type.Name == typeName)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Applies the dynamic keys of an existing child, and of its descendants unless it is a window,
    /// and makes sure that the reader does not read them again.
    /// </summary>
    private void AdoptChild(XNAControl child)
    {
        handledControls.Add(child);

        if (IsWindow(child))
            ReadDynamicKeys(child);
        else
            ReadDynamicAttributesOfTree(child);
    }

    private void ReadLateAttributesOfRootChildren(XNAControl control)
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

    private void ReadLateAttributesOfTree(XNAControl control)
    {
        var rootControls = GetControlsOutsideNestedWindows(root).ToList();

        foreach (XNATextBox textBox in GetControlsOutsideNestedWindows(control).OfType<XNATextBox>())
        {
            IniSection? section = iniFile.GetSection(textBox.Name);

            if (section == null)
                continue;

            string? nextControl = section.GetStringValue("NextControl", null);
            if (!string.IsNullOrWhiteSpace(nextControl))
            {
                var otherControl = rootControls.Find(c => c.Name == nextControl);
                if (otherControl != null)
                    textBox.NextControl = otherControl;
            }

            string? previousControl = section.GetStringValue("PreviousControl", null);
            if (!string.IsNullOrWhiteSpace(previousControl))
            {
                var otherControl = rootControls.Find(c => c.Name == previousControl);
                if (otherControl != null)
                    textBox.PreviousControl = otherControl;
            }
        }
    }

    /// <summary>
    /// Lists the control and its descendants, parents before their children, without the windows
    /// among the descendants and their descendants.
    /// </summary>
    private static IEnumerable<XNAControl> GetControlsOutsideNestedWindows(XNAControl control)
    {
        yield return control;

        foreach (XNAControl child in control.Children)
        {
            if (IsWindow(child))
                continue;

            foreach (XNAControl descendant in GetControlsOutsideNestedWindows(child))
                yield return descendant;
        }
    }

    /// <summary>
    /// Applies one of the dynamic <c>$</c> keys.
    /// </summary>
    /// <returns>False if the key is not a dynamic key for this type of control.</returns>
    private bool TryReadDynamicAttribute(XNAControl control, string key, string value)
    {
        if (key == "$X")
        {
            control.X = Evaluate(Localize(control, key, value), control);
        }
        else if (key == "$Y")
        {
            control.Y = Evaluate(Localize(control, key, value), control);
        }
        else if (key == "$Width")
        {
            control.Width = Evaluate(Localize(control, key, value), control);
        }
        else if (key == "$Height")
        {
            control.Height = Evaluate(Localize(control, key, value), control);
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

            ((XNALabel)control).AnchorPoint = new Vector2(Evaluate(parts[0], control), Evaluate(parts[1], control));
        }
        else if (key == "$OverscrollMargin" && control is XNAScrollPanel scrollPanel)
        {
            string[] parts = value.Split(',');
            (int X, int Y) values = parts
                .Select(s => Evaluate(s, control))
                .ToArray().AsTuple2();
            scrollPanel.OverscrollMargin = new(values.X, values.Y);
        }
        else if (key == "$OverscrollMarginX" && control is XNAScrollPanel scrollPanel1)
        {
            scrollPanel1.OverscrollMargin = scrollPanel1.OverscrollMargin with
            {
                X = Evaluate(value, control)
            };
        }
        else if (key == "$OverscrollMarginY" && control is XNAScrollPanel scrollPanel2)
        {
            scrollPanel2.OverscrollMargin = scrollPanel2.OverscrollMargin with
            {
                Y = Evaluate(value, control)
            };
        }
        else if (key == "$LeftClickAction")
        {
            if (value == "Disable" && (controlsWithDisableAction == null || controlsWithDisableAction.Add(control)))
                control.LeftClick += (s, e) => disableRoot();
        }
        else
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Evaluates an expression for a control, finding the controls that it names in the tree of the root,
    /// or in the whole options window if the root is one of its panels.
    /// </summary>
    private int Evaluate(string expression, XNAControl control)
    {
        // A classic window may be the first to need the parser. The constructor makes the new parser Parser.Instance.
        Parser parser = Parser.Instance ?? new Parser(root.WindowManager);
        parser.SetPrimaryControl((root as XNAOptionsPanel)?.Parent ?? root);

        return parser.GetExprValue(expression, control);
    }

    /// <summary>
    /// Creates the exception for an error in a key, which names where the key is.
    /// </summary>
    private INIConfigException CreateKeyException(XNAControl control, string key, string value, Exception innerException)
    {
        string message = "Error in section [" + control.Name + "], key " + key + "=" + value + ", of the INI file of " + root.Name +
            " (" + iniFile.FilePath + " or a file that it is based on): " + innerException.Message;

        return new INIConfigException(message, innerException);
    }

    private static string Localize(XNAControl control, string attributeName, string defaultValue)
        => Translation.Instance.LookUp(control, attributeName, defaultValue, TranslationNotificationLevel.Verbose);

    private static string[] SplitChildDeclaration(string keyValue)
    {
        string[] parts = keyValue.Split(new char[] { ':' }, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length != 2)
            throw new INIConfigException("Invalid child control definition " + keyValue);

        return parts;
    }

    private static XNAControl CreateChildControl(XNAControl parent, string keyValue)
    {
        string[] parts = SplitChildDeclaration(keyValue);

        string childName = parts[0];
        if (string.IsNullOrEmpty(childName))
            throw new INIConfigException("Empty name in child control definition for " + parent.Name);

        XNAControl childControl = ClientGUICreator.GetXnaControl(parts[1]);

        if (Array.Exists(childName.ToCharArray(), c => !char.IsLetterOrDigit(c) && c != '_'))
            throw new INIConfigException("Names of child controls declared with $CC must consist of letters, digits and underscores only. Offending name: " + parts[0]);

        childControl.Name = childName;
        parent.AddChildWithoutInitialize(childControl);

        return childControl;
    }
}
