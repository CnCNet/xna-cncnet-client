#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

using ClientCore;

using ClientGUI.Extensions;

using Rampastring.Tools;
using Rampastring.XNAUI.XNAControls;

namespace ClientGUI;

/// <summary>
/// Reads INI layouts for the controls that no window reads them for: panels that are added to the
/// window manager on their own, such as the top bar and the notification boxes, and controls that
/// code adds to a window after the window has read its INI file.
/// </summary>
public static class INILayout
{
    /// <summary>
    /// For each control that <see cref="Apply"/> has read, the controls that have the handler of
    /// <c>$LeftClickAction=Disable</c>, so that reading the file again does not add a second one.
    /// </summary>
    private static readonly ConditionalWeakTable<XNAControl, HashSet<XNAControl>> controlsWithDisableAction = new();

    /// <summary>
    /// Reads the layout of a control from its own INI file: the file named after the control,
    /// <c>&lt;Name&gt;.ini</c>, in the theme folder or else in the base resource folder. Unlike a window,
    /// the control does not fall back to GenericWindow.ini: without its own file, nothing changes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The file is read in the two passes in which a classic window (<see cref="XNAWindow"/>) reads its own file:
    /// first the plain keys of the control's section, then its <c>$X</c>, <c>$Y</c>, <c>$Width</c> and <c>$Height</c>,
    /// so that the descendants are laid out inside its final size, then the plain keys of the sections of its descendants,
    /// children before their parents; then the dynamic keys that start with <c>$</c>, parents before their children,
    /// followed by NextControl and PreviousControl of text boxes. A <c>$CC</c> key adopts the child of that name
    /// that the code has built, or creates the child. Both passes skip the windows inside the control at any depth,
    /// with their descendants, because they read their own INI files; the first pass of a classic window skips only
    /// the windows among its direct children. An error in a dynamic key names the section, the key, the control
    /// and the file.
    /// There is no <c>[ExtraControls]</c> section and no <c>[GenericWindow]</c> fallback.
    /// </para>
    /// <para>
    /// Call it once the control has built its children, at the end of its Initialize(). A class that is created
    /// many times can call it for each instance. Calling it again for the same control creates no second
    /// <c>$CC</c> control and no second <c>$LeftClickAction</c> handler, but applies the plain keys again.
    /// </para>
    /// </remarks>
    /// <param name="control">The control. Its name names the INI file and the control's section.</param>
    /// <returns>True if the control has its own INI file and it was read.</returns>
    public static bool Apply(XNAControl control)
    {
        string? iniFilePath = FindOwnIniFile(control.Name);

        if (iniFilePath == null)
            return false;

        var iniFile = new CCIniFile(iniFilePath);

        var reader = new INIAttributeReader(control, iniFile, control.Disable,
            adoptExisting: true, controlsWithDisableAction.GetOrCreateValue(control));

        ReadPlainKeysOfSection(control, iniFile);

        // The children are laid out inside the control, so the control takes its own position and size first.
        reader.ReadOwnPositionAndSize(control);
        ReadPlainAttributesOfChildren(control, iniFile);

        reader.ReadDynamicAttributes(control);
        reader.ReadLateAttributes(control);

        return true;
    }

    /// <summary>
    /// Reads the INI file of the window that contains a control, for a control that code has added after
    /// the window read that file, such as a control that is built when a panel is first shown.
    /// </summary>
    /// <remarks>
    /// The window is the nearest ancestor that is an <see cref="XNAWindow"/> or an <see cref="INItializableWindow"/>,
    /// and the method calls its ReadINIForControl. A classic window reads the sections of the control and of its
    /// descendants in both passes, the second one only if it read its own INI file. An INItializableWindow applies the
    /// section of the control only. If the control is in no such window, or the window has read no INI file,
    /// nothing changes.
    /// </remarks>
    /// <param name="control">The control. It must be in the tree of the window already.</param>
    public static void ReadFromContainingWindow(XNAControl control)
    {
        switch (control.FindParentWindow())
        {
            case XNAWindow window:
                window.ReadINIForControl(control);
                break;
            case INItializableWindow window:
                window.ReadINIForControl(control);
                break;
        }
    }

    /// <summary>
    /// Finds the INI file named after a control in the theme folder, or else in the base resource folder.
    /// Classic windows (<see cref="XNAWindow"/>) look for their own INI file with it too.
    /// </summary>
    /// <returns>The path of the file, or null if there is none or the control has no name.</returns>
    internal static string? FindOwnIniFile(string? controlName)
    {
        if (string.IsNullOrEmpty(controlName))
            return null;

        string iniFileName = FormattableString.Invariant($"{controlName}.ini");

        foreach (string directory in new[] { ProgramConstants.GetResourcePath(), ProgramConstants.GetBaseResourcePath() })
        {
            if (SafePath.GetFile(directory, iniFileName).Exists)
                return SafePath.CombineFilePath(directory, iniFileName);
        }

        return null;
    }

    /// <summary>
    /// Applies the plain keys of the sections of the control's descendants, children before their parents,
    /// as a classic window does. Windows at any depth are skipped with their descendants.
    /// </summary>
    private static void ReadPlainAttributesOfChildren(XNAControl parent, IniFile iniFile)
    {
        foreach (XNAControl child in parent.Children.ToList())
        {
            if (INIAttributeReader.IsWindow(child))
                continue;

            if (!ContainsWindow(child))
            {
                // GetAttributes is virtual: file settings, for example, read their file lists in it.
                child.GetAttributes(iniFile);
                continue;
            }

            // What GetAttributes does, without the windows deeper in the tree, which it would read too.
            child.IsChangingSize = true;
            ReadPlainAttributesOfChildren(child, iniFile);
            ReadPlainKeysOfSection(child, iniFile);
            child.IsChangingSize = false;
        }
    }

    private static bool ContainsWindow(XNAControl control)
        => control.Children.Any(child => INIAttributeReader.IsWindow(child) || ContainsWindow(child));

    private static void ReadPlainKeysOfSection(XNAControl control, IniFile iniFile)
    {
        List<string>? keys = iniFile.GetSectionKeys(control.Name);

        if (keys == null)
            return;

        foreach (string key in keys)
            control.ParseINIAttribute(iniFile, key, iniFile.GetStringValue(control.Name, key, string.Empty));
    }
}
