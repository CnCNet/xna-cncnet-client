using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

using ClientCore;

using Rampastring.Tools;

namespace MigrationTool;

/// <summary>
/// Updates the INI files of windows whose controls have been moved from the client's code to INI files.
/// </summary>
/// <remarks>
/// The default layouts are embedded from <c>Layouts/{version}/{window name}.ini</c>. A layout defines the
/// controls that the code used to create, with the values that the code used to give them. In addition:
/// <list type="bullet">
/// <item><c>$OldTranslationKey</c> names the translation key that the code used for the text of a control,
/// <c>$OldToolTipTranslationKey</c> the one for its tool tip.</item>
/// <item><c>$DefaultHeight</c> is the height of a label with the text that the code used, for clients that have
/// changed the text but not the locations of the controls below it.</item>
/// <item><c>$NewIniFile=yes</c> marks a window that has not been reading any INI file.</item>
/// <item>A section named <c>[section?setting=value]</c> only applies to clients with this value in
/// ClientDefinitions.ini, and <c>[section?setting!=value]</c> to all others. Its keys replace the ones
/// of <c>[section]</c>. <c>[section?FileExists=path]</c> applies to clients with this file in the Resources folder.</item>
/// <item>A layout with an empty section belongs to a window that has no controls of its own, only extra controls.</item>
/// </list>
/// </remarks>
internal sealed class WindowLayoutMigration
{
    private const string GenericWindow = nameof(GenericWindow);
    private const string GenericWindowIni = $"{GenericWindow}.ini";
    private const string OldExtraControls = "ExtraControls";
    private const string NewExtraControls = $"${OldExtraControls}";
    private const string ControlKeyPrefix = "$CC";
    private const string BaseSection = "$BaseSection";
    private const string DefaultHeight = "$DefaultHeight";
    private const string NewIniFile = "$NewIniFile";
    private const string FileExists = nameof(FileExists);
    private const string ThemeDir = @"$THEME_DIR$\";

    /// <summary>
    /// Keys of the default layouts that name an old translation key, with the attributes that they belong to.
    /// </summary>
    private static readonly (string LayoutKey, string Attribute)[] oldTranslationKeys =
    [
        ("$OldTranslationKey", "Text"),
        ("$OldToolTipTranslationKey", "ToolTip"),
    ];

    /// <summary>
    /// Keys that change the location or the size, so their order matters.
    /// </summary>
    private static readonly string[] geometryKeys = ["Location", "X", "Y", "Size", "Width", "Height", "IdleTexture"];

    /// <summary>
    /// Expression keys of the default layouts, with the keys that replace them.
    /// </summary>
    private static readonly Dictionary<string, string[]> expressionKeys = new()
    {
        ["$X"] = ["Location", "X", "DistanceFromRightBorder"],
        ["$Y"] = ["Location", "Y", "DistanceFromBottomBorder"],
        ["$Width"] = ["Size", "Width", "FillWidth"],
        ["$Height"] = ["Size", "Height", "FillHeight"],
    };

    private static readonly Regex referenceRegex = new(@"get(?<property>X|Y|Width|Height|Right|Bottom)\((?<control>[\w$]+)\)");

    private readonly DirectoryInfo resourcesDir;
    private readonly string windowName;
    private readonly IniFile layout;

    /// <summary>
    /// All values that the client has been reading from the window's INI files, including inherited ones.
    /// </summary>
    private readonly Dictionary<string, IniFile> oldInis;

    /// <summary>
    /// Attributes that have been changed in an INI file, so that a translation of the default text doesn't fit.
    /// </summary>
    private readonly HashSet<(string ControlName, string Attribute)> changedAttributes = [];

    private bool controlsAdded;

    private WindowLayoutMigration(DirectoryInfo resourcesDir, string windowName, IniFile layout)
    {
        this.resourcesDir = resourcesDir;
        this.windowName = windowName;
        this.layout = layout;
        oldInis = FindFiles(resourcesDir, $"{windowName}.ini").ToDictionary(file => file.FullName, ReadWithBaseInis);
    }

    /// <summary>
    /// Migrates all windows that have a default layout for the specified client version.
    /// </summary>
    public static void ApplyAll(ClientVersion version, DirectoryInfo resourcesDir)
    {
        string resourcePrefix = $"{nameof(MigrationTool)}.Layouts.{version.Name}.";
        Assembly assembly = Assembly.GetExecutingAssembly();
        List<string> resourceNames = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(resourcePrefix, StringComparison.Ordinal))
            .ToList();

        if (resourceNames.Count == 0)
            return;

        foreach (FileInfo file in FindFiles(resourcesDir, GenericWindowIni))
        {
            var genericWindowIni = new IniFile(file.FullName, applyBaseIni: false);

            // The remaining windows with controls in the code still read the old section
            if (AddNewExtraControls(genericWindowIni, resourcesDir))
                genericWindowIni.WriteIniFile();
        }

        var clientDefinitionsIni = new IniFile(GetFile(resourcesDir, "ClientDefinitions.ini").FullName);
        List<WindowLayoutMigration> migrations = [];

        foreach (string resourceName in resourceNames)
        {
            using Stream stream = assembly.GetManifestResourceStream(resourceName)!;
            string windowName = Path.GetFileNameWithoutExtension(resourceName.Substring(resourcePrefix.Length));

            var layout = new IniFile(stream);
            ApplyConditionalSections(layout, clientDefinitionsIni, resourcesDir);

            migrations.Add(new WindowLayoutMigration(resourcesDir, windowName, layout));
        }

        // The INI files of windows can be based on each other, so all of them have to be read before any is changed
        foreach (WindowLayoutMigration migration in migrations)
            migration.Apply();
    }

    /// <summary>
    /// Merges the sections of a layout that depend on a setting or a file of the client into the sections that they belong to.
    /// </summary>
    private static void ApplyConditionalSections(IniFile layout, IniFile clientDefinitionsIni, DirectoryInfo resourcesDir)
    {
        foreach (string conditionalSection in layout.GetSections().Where(name => name.Contains('?')))
        {
            string[] parts = conditionalSection.Split('?', '=');
            string section = parts[0];
            string setting = parts[1].TrimEnd('!');
            string value = parts[2];
            bool isNegated = conditionalSection.Contains("!=");
            bool hasValue;

            if (setting == FileExists)
                hasValue = GetFile(resourcesDir, value).Exists;
            else if (bool.TryParse(value, out bool booleanValue))
                hasValue = clientDefinitionsIni.GetBooleanValue("Settings", setting, false) == booleanValue;
            else
                hasValue = clientDefinitionsIni.GetStringValue("Settings", setting, string.Empty).Equals(value, StringComparison.OrdinalIgnoreCase);

            bool applies = hasValue != isNegated;

            if (applies && !layout.SectionExists(section))
            {
                layout.GetSection(conditionalSection).SectionName = section;
                continue;
            }

            if (applies)
            {
                foreach (KeyValuePair<string, string> kvp in GetKeys(layout, conditionalSection))
                {
                    List<KeyValuePair<string, string>> keys = GetKeys(layout, section);
                    keys.RemoveAll(key => IsReplacedBy(key.Key, kvp.Key) || IsReplacedBy(kvp.Key, key.Key));

                    // Controls are created in the order of their keys
                    int index = IsControlKey(kvp.Key)
                        ? keys.FindIndex(key => IsControlKey(key.Key) && string.CompareOrdinal(key.Key, kvp.Key) > 0)
                        : -1;

                    if (index > -1)
                        keys.Insert(index, kvp);
                    else
                        layout.SetStringValue(section, kvp.Key, kvp.Value);
                }
            }

            layout.RemoveSection(conditionalSection);
        }
    }

    /// <summary>
    /// Checks whether an expression key sets the same property as another key that comes after it.
    /// </summary>
    private static bool IsReplacedBy(string expressionKey, string key)
        => expressionKeys.TryGetValue(expressionKey, out string[]? replacements) && replacements.Contains(key);

    private void Apply()
    {
        foreach (FileInfo file in FindFiles(resourcesDir, $"{windowName}.ini"))
        {
            var windowIni = new IniFile(file.FullName, applyBaseIni: false);

            AddNewExtraControlsToBaseInis(windowIni);
            UpdateWindowIni(windowIni, oldInis[file.FullName], ReadWithBaseInis(file));
        }

        if (!GetFile(resourcesDir, $"{windowName}.ini").Exists)
            CreateWindowInis();

        if (controlsAdded)
            UpdateTranslations();
    }

    /// <summary>
    /// Creates the window's INI file in the Resources folder. A window without an INI file has been using
    /// GenericWindow.ini of the theme, or of the Resources folder if the theme has none.
    /// </summary>
    private void CreateWindowInis()
    {
        if (layout.GetBooleanValue(windowName, NewIniFile, false))
        {
            UpdateWindowIni(new IniFile { FilePath = GetFile(resourcesDir, $"{windowName}.ini").FullName }, new IniFile(), new IniFile());
            return;
        }

        var genericWindowIni = ReadWithBaseInis(GetFile(resourcesDir, GenericWindowIni));

        CreateWindowIni(resourcesDir, $"{ThemeDir}{GenericWindowIni}", genericWindowIni);

        foreach (DirectoryInfo themeDir in FindFiles(resourcesDir, GenericWindowIni).Select(file => file.Directory!))
        {
            if (GetFile(themeDir, $"{windowName}.ini").Exists)
                continue;

            var themeGenericWindowIni = ReadWithBaseInis(GetFile(themeDir, GenericWindowIni));

            if (!HasSameValues(genericWindowIni, themeGenericWindowIni))
                CreateWindowIni(themeDir, GenericWindowIni, themeGenericWindowIni);
        }
    }

    private void CreateWindowIni(DirectoryInfo directory, string basedOn, IniFile genericWindowIni)
    {
        var windowIni = new IniFile { FilePath = GetFile(directory, $"{windowName}.ini").FullName };
        windowIni.SetStringValue("INISystem", "BasedOn", basedOn);

        UpdateWindowIni(windowIni, genericWindowIni, genericWindowIni);
    }

    /// <summary>
    /// Checks whether both files leave the window in the same state, apart from keys that it inherits in any case.
    /// </summary>
    private bool HasSameValues(IniFile first, IniFile second)
    {
        if (first.SectionExists(windowName) != second.SectionExists(windowName))
            return false;

        if (!GetWindowKeys(first).Where(IsGeometryKey).SequenceEqual(GetWindowKeys(second).Where(IsGeometryKey)))
            return false;

        return layout.GetSections()
            .Where(name => name != windowName)
            .All(name => GetKeys(first, name).SequenceEqual(GetKeys(second, name)));
    }

    /// <summary>
    /// Adds the default layout to an INI file of the window.
    /// </summary>
    /// <param name="windowIni">The INI file to update.</param>
    /// <param name="oldIni">All values that the client has been reading for the window, including inherited ones.</param>
    /// <param name="currentIni">The values that the client would read now that other files might have been updated.</param>
    private void UpdateWindowIni(IniFile windowIni, IniFile oldIni, IniFile currentIni)
    {
        if (DefinesControls(windowIni))
        {
            Logger.Log($"Skip updating {windowIni.FilePath}, reason: [{windowName}] already defines controls");
            return;
        }

        bool hasOldExtraControls = windowIni.SectionExists(OldExtraControls);

        AddNewExtraControls(windowIni, resourcesDir);

        if (hasOldExtraControls)
            windowIni.RemoveSection(OldExtraControls);

        // Without controls in the layout, the file only has to name the section of the window
        if (!DefinesControls(layout) && (oldIni.SectionExists(windowName) || !oldIni.SectionExists(GenericWindow)))
        {
            if (hasOldExtraControls)
                windowIni.WriteIniFile();

            return;
        }

        MoveExtraControlsOfPanels(windowIni);
        MoveExtraControlsOfPanels(oldIni);

        if (DefinesControls(currentIni))
        {
            Logger.Log($"Update {windowIni.FilePath}: The controls are defined in the file that it is based on");
            windowIni.WriteIniFile();
            return;
        }

        var updatedIni = new IniFile { FilePath = windowIni.FilePath };
        AddKeys(updatedIni, "INISystem", GetKeys(windowIni, "INISystem"));

        if (!oldIni.SectionExists(windowName) && oldIni.SectionExists(GenericWindow))
            updatedIni.SetStringValue(windowName, BaseSection, GenericWindow);

        // The client used to ignore expression keys
        List<KeyValuePair<string, string>> inheritedKeys = GetWindowKeys(oldIni).Where(kvp => !expressionKeys.ContainsKey(kvp.Key)).ToList();
        List<KeyValuePair<string, string>> ownKeys = GetKeys(windowIni, windowName).Where(kvp => !expressionKeys.ContainsKey(kvp.Key)).ToList();
        AddKeys(updatedIni, windowName, MergeKeys(windowName, ownKeys, inheritedKeys, oldIni));

        foreach (string controlName in layout.GetSections().Where(name => name != windowName))
        {
            List<KeyValuePair<string, string>> oldKeys = GetKeys(oldIni, controlName)
                .Where(kvp => kvp.Key != BaseSection && !expressionKeys.ContainsKey(kvp.Key))
                .ToList();

            foreach (KeyValuePair<string, string> oldKey in oldKeys)
                changedAttributes.Add((controlName, oldKey.Key));

            AddKeys(updatedIni, controlName, MergeKeys(controlName, AddDefaultTextures(controlName, oldKeys), oldKeys, oldIni)
                .Select(kvp => oldKeys.Contains(kvp) && !windowIni.KeyExists(controlName, kvp.Key) ? ConvertInheritedKey(kvp) : kvp));

            // The client now gives a button without a size the size of its texture, so this doesn't hide it anymore
            if (GetControlType(controlName) == "XNAClientButton" && HasNoSize(oldKeys) && updatedIni.GetBooleanValue(controlName, "Visible", true))
                updatedIni.SetStringValue(controlName, "Visible", "false");
        }

        foreach (string section in windowIni.GetSections().Where(name => !updatedIni.SectionExists(name)))
            AddKeys(updatedIni, section, GetKeys(windowIni, section));

        Logger.Log($"Update {updatedIni.FilePath}: Add the controls of {windowName}");
        updatedIni.WriteIniFile();
        controlsAdded = true;
    }

    /// <summary>
    /// Applies the old keys of a control on top of its default layout. The client used to read the old keys after
    /// the control had been set up, so keys that change the location or the size have to stay in order at the end.
    /// In a control that contains other controls, they come before these, so that the other controls can use them.
    /// </summary>
    /// <param name="section">The section of the control.</param>
    /// <param name="oldKeys">The old keys to add.</param>
    /// <param name="replacingKeys">The old keys, including the ones that the section inherits, that replace default values.</param>
    /// <param name="oldIni">All values that the client has been reading for the window.</param>
    private List<KeyValuePair<string, string>> MergeKeys(string section, List<KeyValuePair<string, string>> oldKeys,
        List<KeyValuePair<string, string>> replacingKeys, IniFile oldIni)
    {
        bool hasAnchorPoint = HasAnchorPoint(replacingKeys);
        bool hasTextureSize = HasTextureSize(replacingKeys);

        List<KeyValuePair<string, string>> keys = GetKeys(layout, section)
            .Where(kvp => kvp.Key is not (DefaultHeight or NewIniFile) && !oldTranslationKeys.Any(key => key.LayoutKey == kvp.Key))
            .Where(kvp => !hasAnchorPoint || kvp.Key is not ("Location" or "$X" or "$Y"))
            .Where(kvp => !hasTextureSize || kvp.Key is not ("$Width" or "$Height"))
            .Where(kvp => !replacingKeys.Any(oldKey => IsReplacedBy(kvp.Key, oldKey.Key)
                || (oldKey.Key == kvp.Key && (IsGeometryKey(oldKey) || !oldKeys.Contains(oldKey)))))
            .Select(kvp => new KeyValuePair<string, string>(kvp.Key, ReplaceReferences(section, kvp.Value, oldIni)))
            .ToList();

        foreach (KeyValuePair<string, string> oldKey in oldKeys)
        {
            int index = keys.FindIndex(kvp => kvp.Key == oldKey.Key);
            int firstControlIndex = keys.FindIndex(kvp => IsControlKey(kvp.Key));

            if (index > -1)
                keys[index] = oldKey;
            else if (firstControlIndex > -1 && !IsControlKey(oldKey.Key))
                keys.Insert(firstControlIndex, oldKey);
            else
                keys.Add(oldKey);
        }

        return keys;
    }

    /// <summary>
    /// Converts keys that depend on other keys of the control to expressions. The client reads keys that a section
    /// inherits before the default values that the section adds, so the expressions have to replace their results.
    /// </summary>
    private static KeyValuePair<string, string> ConvertInheritedKey(KeyValuePair<string, string> kvp)
    {
        string distance = kvp.Value.StartsWith("-", StringComparison.Ordinal) ? $"+ {kvp.Value.Substring(1)}" : $"- {kvp.Value}";

        return kvp.Key switch
        {
            "DistanceFromRightBorder" => new("$X", $"getWidth($ParentControl) - getWidth($Self) {distance}"),
            "DistanceFromBottomBorder" => new("$Y", $"getHeight($ParentControl) - getHeight($Self) {distance}"),
            "FillWidth" => new("$Width", $"getWidth($ParentControl) - getX($Self) {distance}"),
            "FillHeight" => new("$Height", $"getHeight($ParentControl) - getY($Self) {distance}"),
            _ => kvp
        };
    }

    /// <summary>
    /// Adds the default textures of a button if its size has been changed without changing the textures.
    /// The client now picks them by the width of the button in the INI file.
    /// </summary>
    private List<KeyValuePair<string, string>> AddDefaultTextures(string controlName, List<KeyValuePair<string, string>> oldKeys)
    {
        if (GetControlType(controlName) != "XNAClientButton" || layout.KeyExists(controlName, "IdleTexture")
            || !oldKeys.Any(kvp => kvp.Key is "Size" or "Width") || oldKeys.Any(kvp => kvp.Key == "IdleTexture"))
        {
            return oldKeys;
        }

        string defaultWidth = layout.GetStringValue(controlName, "$Width", layout.GetStringValue(controlName, "Size", string.Empty)).Split(',')[0];

        // A layout that a window switches to only changes buttons that already have their textures
        if (defaultWidth == string.Empty)
            return oldKeys;

        List<KeyValuePair<string, string>> keys = [new("IdleTexture", $"{defaultWidth}pxbtn.png")];

        if (!oldKeys.Any(kvp => kvp.Key == "HoverTexture"))
            keys.Add(new KeyValuePair<string, string>("HoverTexture", $"{defaultWidth}pxbtn_c.png"));

        return [.. keys, .. oldKeys];
    }

    /// <summary>
    /// Replaces references to controls that have been moved or resized in an INI file with their default values.
    /// The client used to calculate the default layout before it read the INI file.
    /// </summary>
    private string ReplaceReferences(string section, string value, IniFile oldIni)
        => referenceRegex.Replace(value, match =>
        {
            string controlName = match.Groups["control"].Value;

            if (controlName == "$ParentControl")
                controlName = GetParentName(section);

            return match.Groups["property"].Value switch
            {
                "Right" => ReplaceSum("X", "Width"),
                "Bottom" => ReplaceSum("Y", "Height"),
                string property => GetDefault(property) ?? match.Value
            };

            string? GetDefault(string property)
            {
                string? value = GetDefaultValue(controlName, property, oldIni)?.Replace("$Self", controlName);

                // The parent of the other control isn't always the parent of this one
                return controlName == windowName || GetParentName(controlName) == GetParentName(section)
                    ? value
                    : value?.Replace("$ParentControl", GetParentName(controlName));
            }

            string ReplaceSum(string location, string size)
            {
                string? defaultLocation = GetDefault(location);
                string? defaultSize = GetDefault(size);

                if (defaultLocation == null && defaultSize == null)
                    return match.Value;

                return $"({defaultLocation ?? $"get{location}({controlName})"} + {defaultSize ?? $"get{size}({controlName})"})";
            }
        });

    /// <summary>
    /// Gets the default value of a property that has been changed in an INI file.
    /// </summary>
    /// <returns>The default value, or <see langword="null"/> if the property wasn't changed or has no default value.</returns>
    private string? GetDefaultValue(string controlName, string property, IniFile oldIni)
    {
        List<KeyValuePair<string, string>> oldKeys = controlName == windowName ? GetWindowKeys(oldIni) : GetKeys(oldIni, controlName);

        if (property == "Height" && layout.KeyExists(controlName, DefaultHeight) && oldKeys.Any(kvp => kvp.Key == "Text"))
            return layout.GetStringValue(controlName, DefaultHeight, string.Empty);

        bool isChanged = property is "X" or "Y" ? HasAnchorPoint(oldKeys) : oldKeys.Any(kvp => kvp.Key == "IdleTexture");

        if (!isChanged && !oldKeys.Any(kvp => IsReplacedBy($"${property}", kvp.Key)))
            return null;

        string expression = layout.GetStringValue(controlName, $"${property}", string.Empty);

        if (int.TryParse(expression, out _))
            return expression;

        if (expression != string.Empty)
            return expression.Contains("OnParent") ? null : $"({ReplaceReferences(controlName, expression, oldIni)})";

        string pairKey = property is "X" or "Y" ? "Location" : "Size";
        string[] pair = layout.GetStringValue(controlName, pairKey, string.Empty).Split(',');

        return pair.Length == 2 ? pair[property is "X" or "Width" ? 0 : 1].Trim() : null;
    }

    /// <summary>
    /// Copies translations of texts that the client used to look up by a key of its code to the keys that belong
    /// to the INI files. The files are edited as text to keep their comments.
    /// </summary>
    private void UpdateTranslations()
    {
        DirectoryInfo translationsDir = SafePath.GetDirectory(resourcesDir.FullName, "Translations");

        if (!translationsDir.Exists)
            return;

        foreach (FileInfo file in FindFiles(translationsDir, "*.ini"))
        {
            using var reader = new StreamReader(file.FullName, new UTF8Encoding(false));
            string oldText = reader.ReadToEnd();
            Encoding encoding = reader.CurrentEncoding;
            reader.Close();

            string text = oldText;

            foreach (string controlName in layout.GetSections())
            {
                foreach ((string layoutKey, string attribute) in oldTranslationKeys)
                {
                    string oldKey = layout.GetStringValue(controlName, layoutKey, string.Empty);

                    if (oldKey != string.Empty && !changedAttributes.Contains((controlName, attribute)))
                        text = CopyTranslation(text, oldKey, $"INI:Controls:{GetParentName(controlName)}:{controlName}:{attribute}", file);
                }

                foreach (string attribute in new[] { "Location", "Size" })
                {
                    if (layout.KeyExists(controlName, attribute) && !changedAttributes.Contains((controlName, attribute)))
                        text = CommentOutTranslation(text, $"INI:Controls:{GetParentName(controlName)}:{controlName}:{attribute}", file);
                }
            }

            if (text != oldText)
                File.WriteAllText(file.FullName, text, encoding);
        }
    }

    private static string CopyTranslation(string text, string oldKey, string newKey, FileInfo file)
    {
        Match oldLine = Regex.Match(text, $@"^{Regex.Escape(oldKey)}(?<value>[ \t]*=.*)", RegexOptions.Multiline);

        if (!oldLine.Success)
            return text;

        Logger.Log($"Update {file.FullName}: Copy {oldKey} to {newKey}");

        string newLine = newKey + oldLine.Groups["value"].Value;
        Match existingLine = Regex.Match(text, $@"^{Regex.Escape(newKey)}[ \t]*=.*", RegexOptions.Multiline);

        // The client didn't use an existing line, because no INI file set the text of the control
        if (existingLine.Success)
            return text.Remove(existingLine.Index, existingLine.Length).Insert(existingLine.Index, newLine);

        return text.Insert(oldLine.Index + oldLine.Length, $"\n{newLine}");
    }

    /// <summary>
    /// Comments out a translated value that the client has been ignoring, because no INI file set the attribute.
    /// </summary>
    private static string CommentOutTranslation(string text, string key, FileInfo file)
    {
        Match line = Regex.Match(text, $@"^{Regex.Escape(key)}[ \t]*=", RegexOptions.Multiline);

        if (!line.Success)
            return text;

        Logger.Log($"Update {file.FullName}: Comment out {key}, because it has not been used");

        return text.Insert(line.Index, ";");
    }

    private bool DefinesControls(IniFile iniFile) => GetKeys(iniFile, windowName).Any(kvp => IsControlKey(kvp.Key));

    private static bool IsControlKey(string key) => key.StartsWith(ControlKeyPrefix, StringComparison.Ordinal);

    private static bool IsGeometryKey(KeyValuePair<string, string> kvp)
        => geometryKeys.Contains(kvp.Key) || expressionKeys.Values.Any(replacements => replacements.Contains(kvp.Key));

    /// <summary>
    /// Checks whether the keys place a label by an anchor point, which replaces any other location.
    /// </summary>
    private static bool HasAnchorPoint(List<KeyValuePair<string, string>> keys)
    {
        int textAnchorIndex = keys.FindIndex(kvp => kvp.Key == "TextAnchor" && kvp.Value != "NONE");

        return textAnchorIndex > -1 && keys.FindIndex(kvp => kvp.Key == "AnchorPoint") > textAnchorIndex;
    }

    /// <summary>
    /// Checks whether the keys give a button the size of its texture before any of them uses the size.
    /// </summary>
    private static bool HasTextureSize(List<KeyValuePair<string, string>> keys)
    {
        int textureIndex = keys.FindIndex(kvp => kvp.Key == "IdleTexture");

        return textureIndex > -1 && !keys.Take(textureIndex).Any(kvp => kvp.Key is "DistanceFromRightBorder" or "DistanceFromBottomBorder");
    }

    /// <summary>
    /// Checks whether the keys reduce the size of a control to zero.
    /// </summary>
    private static bool HasNoSize(List<KeyValuePair<string, string>> keys)
    {
        KeyValuePair<string, string> lastSizeKey = keys.LastOrDefault(kvp => kvp.Key is "Size" or "Width" or "Height" or "FillWidth" or "FillHeight" or "IdleTexture");

        return lastSizeKey.Key == "Size" && lastSizeKey.Value.Split(',').All(value => value.Trim() == "0");
    }

    /// <summary>
    /// Gets the keys that the client has been reading for the window itself.
    /// </summary>
    private List<KeyValuePair<string, string>> GetWindowKeys(IniFile oldIni)
        => GetKeys(oldIni, oldIni.SectionExists(windowName) ? windowName : GenericWindow);

    private string GetControlType(string controlName) => GetControlDefinition(controlName).Type;

    private string GetParentName(string controlName) => GetControlDefinition(controlName).Parent;

    private (string Parent, string Type) GetControlDefinition(string controlName)
    {
        foreach (string section in layout.GetSections())
        {
            foreach (KeyValuePair<string, string> kvp in GetKeys(layout, section))
            {
                string[] parts = kvp.Value.Split(':');

                if (IsControlKey(kvp.Key) && parts[0] == controlName)
                    return (section, parts[1]);
            }
        }

        return (string.Empty, string.Empty);
    }

    /// <summary>
    /// Copies [ExtraControls] to the section that is read by windows that define their controls in an INI file.
    /// The keys only replace controls of a file that this one is based on if they have been doing so before.
    /// </summary>
    /// <returns><see langword="true"/> if the file was changed.</returns>
    private static bool AddNewExtraControls(IniFile iniFile, DirectoryInfo resourcesDir)
    {
        if (!iniFile.SectionExists(OldExtraControls) || iniFile.SectionExists(NewExtraControls))
            return false;

        Logger.Log($"Update {iniFile.FilePath}: Copy [{OldExtraControls}] to [{NewExtraControls}]");

        List<IniFile> baseInis = ReadBaseInis(iniFile, resourcesDir);

        foreach (KeyValuePair<string, string> kvp in GetKeys(iniFile, OldExtraControls))
        {
            string name = IsControlKey(kvp.Key) ? kvp.Key.Substring(ControlKeyPrefix.Length) : kvp.Key;
            string key = $"{ControlKeyPrefix}{name}";

            if (baseInis.Any(baseIni => baseIni.KeyExists(NewExtraControls, key)) && !baseInis.Any(baseIni => baseIni.KeyExists(OldExtraControls, kvp.Key)))
                key = $"{ControlKeyPrefix}Extra{name}";

            iniFile.SetStringValue(NewExtraControls, key, kvp.Value);
        }

        return true;
    }

    /// <summary>
    /// Copies the extra controls in files that an INI file of the window is based on. The old section stays there,
    /// because other windows might still read it.
    /// </summary>
    private void AddNewExtraControlsToBaseInis(IniFile iniFile)
    {
        string[] basedOns = iniFile.GetStringValue("INISystem", "BasedOn", string.Empty).Split([','], StringSplitOptions.RemoveEmptyEntries);

        foreach (string basedOn in basedOns)
        {
            // Every theme can have its own copy of a file in $THEME_DIR$
            List<FileInfo> files = basedOn.Contains("$THEME_DIR$")
                ? FindFiles(resourcesDir, basedOn.Split('\\', '/').Last())
                : [GetFile(new FileInfo(iniFile.FilePath).Directory!, basedOn)];

            foreach (FileInfo file in files.Where(file => file.Exists))
            {
                var baseIni = new IniFile(file.FullName, applyBaseIni: false);

                if (AddNewExtraControls(baseIni, resourcesDir))
                    baseIni.WriteIniFile();

                AddNewExtraControlsToBaseInis(baseIni);
            }
        }
    }

    /// <summary>
    /// Moves the controls of sections like [GameOptionsPanelExtraControls] to the section of the panel.
    /// The client used to draw them behind the other controls and to ignore them if their name was already in use.
    /// </summary>
    private void MoveExtraControlsOfPanels(IniFile iniFile)
    {
        foreach (string panelName in layout.GetSections())
        {
            string extraControls = $"{panelName}{OldExtraControls}";

            if (!iniFile.SectionExists(extraControls))
                continue;

            int drawOrder = -GetKeys(layout, panelName).Count(kvp => IsControlKey(kvp.Key));

            foreach (KeyValuePair<string, string> kvp in GetKeys(iniFile, extraControls))
            {
                string controlName = kvp.Value.Split(':')[0];

                if (GetParentName(controlName) == panelName)
                    continue;

                iniFile.SetStringValue(panelName, $"{ControlKeyPrefix}Extra{kvp.Key}", kvp.Value);

                if (!iniFile.KeyExists(controlName, "DrawOrder"))
                    iniFile.SetIntValue(controlName, "DrawOrder", drawOrder);

                drawOrder--;
            }

            iniFile.RemoveSection(extraControls);
        }
    }

    /// <summary>
    /// Finds files in a directory and its subdirectories. Files of parent directories come first.
    /// </summary>
    private static List<FileInfo> FindFiles(DirectoryInfo directory, string searchPattern)
        => directory.GetFiles(searchPattern, SearchOption.AllDirectories).OrderBy(file => file.DirectoryName!.Length).ToList();

    private static FileInfo GetFile(DirectoryInfo directory, string fileName) => SafePath.GetFile(directory.FullName, fileName);

    /// <summary>
    /// Reads an INI file of the Resources folder or of a theme the way the client reads it.
    /// </summary>
    private IniFile ReadWithBaseInis(FileInfo file) => ReadWithBaseInis(file, resourcesDir);

    private static IniFile ReadWithBaseInis(FileInfo file, DirectoryInfo resourcesDir) => new CCIniFile(file.FullName, file.DirectoryName!, resourcesDir.FullName);

    /// <summary>
    /// Reads the files that an INI file is based on.
    /// </summary>
    private static List<IniFile> ReadBaseInis(IniFile iniFile, DirectoryInfo resourcesDir)
    {
        DirectoryInfo directory = new FileInfo(iniFile.FilePath).Directory!;

        return iniFile.GetStringValue("INISystem", "BasedOn", string.Empty)
            .Split([','], StringSplitOptions.RemoveEmptyEntries)
            .Select(path => path.StartsWith(ThemeDir, StringComparison.Ordinal)
                ? GetFile(resourcesDir, path.Substring(ThemeDir.Length))
                : GetFile(directory, path))
            .Where(file => file.Exists)
            .Select(file => ReadWithBaseInis(file, resourcesDir))
            .ToList();
    }

    private static List<KeyValuePair<string, string>> GetKeys(IniFile iniFile, string section)
        => iniFile.GetSection(section)?.Keys ?? [];

    private static void AddKeys(IniFile iniFile, string section, IEnumerable<KeyValuePair<string, string>> keys)
    {
        foreach (KeyValuePair<string, string> kvp in keys)
            iniFile.SetStringValue(section, kvp.Key, kvp.Value);
    }
}
