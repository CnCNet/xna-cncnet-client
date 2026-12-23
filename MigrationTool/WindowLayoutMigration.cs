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
/// <item><c>$DefaultWidth</c> and <c>$DefaultHeight</c> are the size that the text or the code gave to a control, for
/// clients that have changed the control but not the locations of the ones next to it.</item>
/// <item><c>$KeepReferences=yes</c> marks a control that the code created after it had read the INI file, so it follows
/// other controls that a client has moved, and keys of its own had no effect.</item>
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
    private const string DefaultWidth = "$DefaultWidth";
    private const string DefaultHeight = "$DefaultHeight";
    private const string CenterOnParent = "horizontalCenterOnParent()";
    private const string KeepReferences = "$KeepReferences";
    private const string NewIniFile = "$NewIniFile";
    private const string FileExists = nameof(FileExists);
    private const string IniSystem = "INISystem";
    private const string BasedOn = nameof(BasedOn);
    private const string ThemeDir = "$THEME_DIR$";
    private const string ValuePattern = @"[ \t]*=(?:[ \t]*\$\$\$TextBlockBegin\$\$\$[\s\S]*?\$\$\$TextBlockEnd\$\$\$)?.*";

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

    /// <summary>
    /// Keys that set a property by the current value of another property.
    /// </summary>
    private static readonly (string Key, string Property, string Dependency)[] relativeKeys =
    [
        ("DistanceFromRightBorder", "X", "Width"),
        ("DistanceFromBottomBorder", "Y", "Height"),
        ("FillWidth", "Width", "X"),
        ("FillHeight", "Height", "Y"),
    ];

    /// <summary>
    /// The types of buttons that get the size of their texture if they have no size.
    /// </summary>
    private static readonly string[] buttonTypes = ["XNAButton", "XNAClientButton", "XNAClientToggleButton", "SortDirectionButton"];

    private static readonly StringComparer pathComparer = Path.DirectorySeparatorChar == '\\' ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly Regex referenceRegex = new(@"get(?<property>X|Y|Width|Height|Right|Bottom)\((?<control>[\w$]+)\)");

    private readonly DirectoryInfo resourcesDir;
    private readonly string windowName;
    private readonly IniFile layout;

    /// <summary>
    /// The window's INI file in the Resources folder, which might not exist.
    /// </summary>
    private readonly FileInfo baseFile;

    /// <summary>
    /// The window's INI files in the folders of the themes, which might not exist.
    /// </summary>
    private readonly List<FileInfo> themeFiles;

    /// <summary>
    /// Whether the client can use the Resources folder without a theme.
    /// </summary>
    private readonly bool isResourcesDirUsed;

    /// <summary>
    /// The old values of the window's INI file in the Resources folder, without inherited ones.
    /// </summary>
    private readonly IniFile oldBaseIni;

    /// <summary>
    /// All values that the client has been reading for the window, including inherited ones, by the path of the INI file.
    /// A theme without an INI file for the window can have other values than the Resources folder.
    /// </summary>
    private readonly Dictionary<string, IniFile> oldInis;

    /// <summary>
    /// Attributes of controls that have been changed in the updated INI files, by the path of the file.
    /// </summary>
    private readonly Dictionary<string, HashSet<(string ControlName, string Attribute)>> changedAttributes = new(pathComparer);

    private WindowLayoutMigration(DirectoryInfo resourcesDir, List<string> themeDirs, string windowName, IniFile layout)
    {
        this.resourcesDir = resourcesDir;
        this.windowName = windowName;
        this.layout = layout;
        baseFile = GetFile(resourcesDir, $"{windowName}.ini");
        themeFiles = themeDirs.Where(directory => !pathComparer.Equals(directory, baseFile.DirectoryName)).Select(directory => SafePath.GetFile(directory, baseFile.Name)).ToList();
        isResourcesDirUsed = themeFiles.Count == 0 || themeFiles.Count < themeDirs.Count;
        oldBaseIni = new IniFile(baseFile.FullName, applyBaseIni: false);
        oldInis = FindFiles(resourcesDir, baseFile.Name).ToDictionary(file => file.FullName, ReadWithBaseInis, pathComparer);

        // A window without an INI file has been using GenericWindow.ini
        if (!baseFile.Exists)
            oldBaseIni.SetStringValue(IniSystem, BasedOn, $@"{ThemeDir}\{GenericWindowIni}");

        foreach (FileInfo file in themeFiles.Append(baseFile).Where(file => !file.Exists))
        {
            FileInfo genericWindowFile = GetFile(file.Directory!, GenericWindowIni);

            if (!genericWindowFile.Exists)
                genericWindowFile = GetFile(resourcesDir, GenericWindowIni);

            oldInis[file.FullName] = ReadWithBaseInis(baseFile.Exists ? baseFile : genericWindowFile, file.Directory!);
        }

        foreach (IniFile oldIni in oldInis.Values)
            MoveExtraControlsOfPanels(oldIni);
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

        List<string> windowNames = resourceNames
            .Select(name => Path.GetFileNameWithoutExtension(name.Substring(resourcePrefix.Length)))
            .ToList();

        RenameExtraControls(windowNames.Append(GenericWindow).SelectMany(name => FindFiles(resourcesDir, $"{name}.ini")), resourcesDir);

        var clientDefinitionsIni = new IniFile(GetFile(resourcesDir, "ClientDefinitions.ini").FullName);
        List<string> themeDirs = FindThemeDirectories(clientDefinitionsIni, resourcesDir);
        List<WindowLayoutMigration> migrations = [];

        for (int i = 0; i < resourceNames.Count; i++)
        {
            using Stream stream = assembly.GetManifestResourceStream(resourceNames[i])!;

            var layout = new IniFile(stream);
            ApplyConditionalSections(layout, clientDefinitionsIni, resourcesDir);

            migrations.Add(new WindowLayoutMigration(resourcesDir, themeDirs, windowNames[i], layout));
        }

        // The INI files of windows can be based on each other, so all of them have to be read before any is changed,
        // and a file has to be updated after the ones that it is based on
        var files = migrations
            .SelectMany(migration => FindFiles(resourcesDir, migration.baseFile.Name).Select(file => (Migration: migration, File: file)))
            .OrderBy(item => GetBaseFileDepth(item.File, resourcesDir))
            .ToList();

        foreach ((WindowLayoutMigration migration, FileInfo file) in files)
            migration.UpdateWindowIni(new IniFile(file.FullName, applyBaseIni: false), migration.oldInis[file.FullName]);

        DirectoryInfo translationsDir = SafePath.GetDirectory(resourcesDir.Parent!.FullName,
            clientDefinitionsIni.GetStringValue("Translations", "TranslationsFolder", "Resources/Translations"));

        foreach (WindowLayoutMigration migration in migrations)
        {
            migration.CreateMissingInis();
            migration.UpdateTranslations(translationsDir);
        }
    }

    /// <summary>
    /// Finds the folders of the client's themes. The Resources folder can be one of them.
    /// </summary>
    private static List<string> FindThemeDirectories(IniFile clientDefinitionsIni, DirectoryInfo resourcesDir)
    {
        string resourcesPath = GetFile(resourcesDir, GenericWindowIni).DirectoryName!;
        List<string> themeDirs = [];

        foreach (KeyValuePair<string, string> kvp in GetKeys(clientDefinitionsIni, "Themes"))
        {
            string themeDir = SafePath.GetFile(resourcesDir.FullName, kvp.Value.Split(',').Last().Trim(), GenericWindowIni).DirectoryName!;

            if (!Directory.Exists(themeDir))
                continue;

            if (pathComparer.Equals(themeDir, resourcesPath) || pathComparer.Equals(themeDir.Substring(0, Math.Min(themeDir.Length, resourcesPath.Length + 1)), resourcesPath + Path.DirectorySeparatorChar))
                themeDirs.Add(themeDir);
            else
                Logger.Log($"WARNING: Skip updating {themeDir}, because it is outside of {resourcesPath}");
        }

        return themeDirs;
    }

    /// <summary>
    /// Counts how many files come one after the other in the files that an INI file is based on.
    /// </summary>
    private static int GetBaseFileDepth(FileInfo file, DirectoryInfo resourcesDir)
        => FindBaseFiles(new IniFile(file.FullName, applyBaseIni: false), resourcesDir)
            .Select(baseFile => GetBaseFileDepth(baseFile, resourcesDir) + 1)
            .DefaultIfEmpty()
            .Max();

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

    /// <summary>
    /// Creates the window's INI file in the Resources folder, and in themes that have other values than this file.
    /// </summary>
    private void CreateMissingInis()
    {
        if (layout.GetBooleanValue(windowName, NewIniFile, false))
        {
            if (!baseFile.Exists)
                UpdateWindowIni(new IniFile { FilePath = baseFile.FullName }, new IniFile());

            return;
        }

        IniFile oldIni = oldInis[baseFile.FullName];

        if (!baseFile.Exists)
            UpdateWindowIni(CopyBaseIni(baseFile, string.Empty), oldIni);

        foreach (FileInfo themeFile in themeFiles.Where(file => !file.Exists))
        {
            IniFile oldThemeIni = oldInis[themeFile.FullName];

            if (HasSameValues(oldIni, oldThemeIni))
                continue;

            int depth = themeFile.DirectoryName!.Substring(baseFile.DirectoryName!.Length).Count(character => character == Path.DirectorySeparatorChar);

            UpdateWindowIni(CopyBaseIni(themeFile, string.Concat(Enumerable.Repeat(@"..\", depth))), oldThemeIni);
        }
    }

    /// <summary>
    /// Copies the old values of the INI file in the Resources folder.
    /// </summary>
    /// <param name="file">The new file.</param>
    /// <param name="pathToResources">The relative path from the folder of the new file to the Resources folder.</param>
    private IniFile CopyBaseIni(FileInfo file, string pathToResources)
    {
        var copy = new IniFile { FilePath = file.FullName };

        foreach (string section in oldBaseIni.GetSections())
            AddKeys(copy, section, GetKeys(oldBaseIni, section));

        if (oldBaseIni.KeyExists(IniSystem, BasedOn))
            copy.SetStringValue(IniSystem, BasedOn, MoveBasedOn(oldBaseIni, pathToResources));

        return copy;
    }

    /// <summary>
    /// Gets the files that an INI file is based on for a file in another folder.
    /// </summary>
    private static string MoveBasedOn(IniFile iniFile, string pathToFolder)
        => string.Join(",", iniFile.GetStringValue(IniSystem, BasedOn, string.Empty).Split(',')
            .Select(basedOn => basedOn.Contains(ThemeDir) || basedOn == string.Empty ? basedOn : pathToFolder + basedOn));

    /// <summary>
    /// Checks whether both files leave the window in the same state, apart from keys that it inherits in any case.
    /// </summary>
    private bool HasSameValues(IniFile first, IniFile second)
    {
        if (first.SectionExists(windowName) != second.SectionExists(windowName))
            return false;

        if (!DefinesControls(layout))
            return true;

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
    private void UpdateWindowIni(IniFile windowIni, IniFile oldIni)
    {
        if (DefinesControls(windowIni))
        {
            Logger.Log($"Skip updating {windowIni.FilePath}, reason: [{windowName}] already defines controls");
            return;
        }

        // Without controls in the layout, an existing file only has to name the section of the window
        if (!DefinesControls(layout) && File.Exists(windowIni.FilePath) && (oldIni.SectionExists(windowName) || !oldIni.SectionExists(GenericWindow)))
            return;

        MoveExtraControlsOfPanels(windowIni);

        List<FileInfo> layoutFiles = FindBaseFiles(windowIni, resourcesDir).Where(HasLayout).ToList();
        bool inheritsControls = layoutFiles.Any(file => pathComparer.Equals(file.Name, baseFile.Name));

        // If the old values already define controls, the files that this one is based on have been updated before
        if (inheritsControls && (DefinesControls(oldIni) || (layoutFiles.Count == 1 && !ChangesLayout(windowIni, oldIni))))
        {
            Logger.Log($"Update {windowIni.FilePath}: The controls are defined in the file that it is based on");
            WriteIniFile(windowIni);

            return;
        }

        if (inheritsControls)
            windowIni = CreateIndependentIni(windowIni, oldIni);

        var updatedIni = new IniFile { FilePath = windowIni.FilePath };
        AddKeys(updatedIni, IniSystem, GetKeys(windowIni, IniSystem));

        if (!oldIni.SectionExists(windowName) && (oldIni.SectionExists(GenericWindow) || windowIni.GetStringValue(IniSystem, BasedOn, string.Empty).Contains(ThemeDir)))
            updatedIni.SetStringValue(windowName, BaseSection, GenericWindow);

        List<IniFile> baseInis = FindBaseFiles(windowIni, resourcesDir).Select(ReadWithBaseInis).ToList();

        List<KeyValuePair<string, string>> inheritedKeys = GetWindowKeys(oldIni);
        List<KeyValuePair<string, string>> ownKeys = GetOldKeys(windowIni, windowName);

        ownKeys.AddRange(ConvertInheritedKeys(inheritedKeys, inheritedKeys.Select(kvp => kvp.Key).Where(key => !windowIni.KeyExists(windowName, key)).ToList())
            .Where(kvp => expressionKeys.ContainsKey(kvp.Key) && layout.KeyExists(windowName, kvp.Key is "$X" or "$Y" ? "Location" : "Size")));

        AddKeys(updatedIni, windowName, MergeKeys(windowName, ownKeys, inheritedKeys, oldIni));

        HashSet<(string ControlName, string Attribute)> fileChanges = [];

        foreach (string controlName in layout.GetSections().Where(name => name != windowName))
        {
            List<KeyValuePair<string, string>> oldKeys = GetOldKeys(oldIni, controlName)
                .Where(kvp => kvp.Key != BaseSection && !layout.GetBooleanValue(controlName, KeepReferences, false))
                .ToList();

            foreach (KeyValuePair<string, string> oldKey in oldKeys)
                fileChanges.Add((controlName, oldKey.Key));

            List<string> baseKeys = baseInis.SelectMany(baseIni => GetKeys(baseIni, controlName)).Select(kvp => kvp.Key).ToList();
            List<KeyValuePair<string, string>> keys = MergeKeys(controlName, ConvertRelativeKeys(controlName, oldKeys, baseKeys, oldIni), oldKeys, oldIni);
            keys.InsertRange(0, GetDefaultTextures(controlName, oldKeys));

            // The client reads an inherited texture before the default size, which would replace the size of the texture
            if (baseKeys.Contains("IdleTexture") && oldKeys.Any(kvp => kvp.Key == "IdleTexture"))
                keys.RemoveAll(kvp => kvp.Key == "Size" && !oldKeys.Contains(kvp));

            AddKeys(updatedIni, controlName, ConvertInheritedKeys(keys, baseKeys));

            // The client now gives a button without a size the size of its texture, so this doesn't hide it anymore
            if (HasNoSize(controlName, oldKeys) && updatedIni.GetBooleanValue(controlName, "Visible", true))
                updatedIni.SetStringValue(controlName, "Visible", "false");
        }

        // The layout of another window can have keys for controls with the same name that this one doesn't replace or has in
        // another order. The place of an inherited key counts, even if it gets another value here.
        if (!inheritsControls && layoutFiles.Count > 0 && layout.GetSections().Where(name => name != windowName).Any(IsChangedByLayoutFiles))
        {
            IniFile independentIni = CreateIndependentIni(windowIni, oldIni);

            if (independentIni.GetStringValue(IniSystem, BasedOn, string.Empty) != windowIni.GetStringValue(IniSystem, BasedOn, string.Empty))
            {
                UpdateWindowIni(independentIni, oldIni);
                return;
            }
        }

        foreach (string section in windowIni.GetSections().Where(name => !updatedIni.SectionExists(name)))
            AddKeys(updatedIni, section, GetKeys(windowIni, section));

        Logger.Log($"Update {updatedIni.FilePath}: Add the controls of {windowName}");
        WriteIniFile(updatedIni);
        changedAttributes[updatedIni.FilePath] = fileChanges;

        bool IsChangedByLayoutFiles(string section)
        {
            List<string> inheritedKeys = layoutFiles.SelectMany(file => GetKeys(ReadWithBaseInis(file), section)).Select(kvp => kvp.Key).ToList();
            List<string> orderedKeys = GetKeys(updatedIni, section).Where(kvp => IsGeometryKey(kvp) || expressionKeys.ContainsKey(kvp.Key)).Select(kvp => kvp.Key).ToList();

            return inheritedKeys.Any(key => !oldIni.KeyExists(section, key) && !updatedIni.KeyExists(section, key))
                || !inheritedKeys.Intersect(orderedKeys).Union(orderedKeys).SequenceEqual(orderedKeys);
        }
    }

    /// <summary>
    /// Checks whether an INI file has to define the controls itself instead of using the ones of the file that it is based
    /// on: because it changes the default layout, so that other controls or the order of the keys matter, or because it
    /// inherits other values than the file in the Resources folder.
    /// </summary>
    private bool ChangesLayout(IniFile windowIni, IniFile oldIni)
    {
        IniFile oldResourcesIni = oldInis[baseFile.FullName];

        return windowIni.SectionExists(windowName) || layout.GetSections().Any(section => GetKeys(windowIni, section).Any(IsLayoutKey)
            || !GetInheritedKeys(oldIni, section).SequenceEqual(GetInheritedKeys(oldResourcesIni, section)));

        IEnumerable<KeyValuePair<string, string>> GetInheritedKeys(IniFile iniFile, string section)
            => section == windowName
                ? GetWindowKeys(iniFile).Where(IsGeometryKey)
                : GetOldKeys(iniFile, section).Where(kvp => !windowIni.KeyExists(section, kvp.Key));
    }

    /// <summary>
    /// Copies the old values of the INI files that now have a layout, of this or of another window, into an INI file
    /// that is based on them.
    /// </summary>
    private IniFile CreateIndependentIni(IniFile windowIni, IniFile oldIni)
    {
        var independentIni = new IniFile { FilePath = windowIni.FilePath };
        DirectoryInfo directory = new FileInfo(windowIni.FilePath).Directory!;
        List<string> basedOns = [];
        List<IniFile> copiedInis = [windowIni];

        AddBaseFiles(windowIni, string.Empty);

        // Other values are still inherited, and every theme can have its own ones
        foreach (string section in copiedInis.SelectMany(iniFile => iniFile.GetSections()).Distinct())
        {
            AddKeys(independentIni, section, GetKeys(oldIni, section)
                .Where(kvp => IsGeometryKey(kvp) || copiedInis.Any(iniFile => iniFile.KeyExists(section, kvp.Key))));
        }

        independentIni.SetStringValue(IniSystem, BasedOn, string.Join(",", basedOns));

        return independentIni;

        void AddBaseFiles(IniFile iniFile, string pathToFolder)
        {
            foreach (string basedOn in MoveBasedOn(iniFile, pathToFolder).Split([','], StringSplitOptions.RemoveEmptyEntries))
            {
                FileInfo file = GetFile(directory, basedOn);

                if (!file.Exists || !HasLayout(file))
                {
                    basedOns.Add(basedOn);
                    continue;
                }

                var baseIni = new IniFile(file.FullName, applyBaseIni: false);
                copiedInis.Add(baseIni);
                AddBaseFiles(baseIni, basedOn.Substring(0, basedOn.Length - file.Name.Length));
            }
        }
    }

    /// <summary>
    /// Applies the old keys of a control on top of its default layout. The client used to read the old keys after
    /// the control had been set up, so keys that change the location or the size have to stay in order at the end.
    /// In a control that contains other controls, they come before these, so that the other controls can use them.
    /// Only the padding of a panel comes after its controls, because it moves them.
    /// </summary>
    /// <param name="section">The section of the control.</param>
    /// <param name="oldKeys">The old keys to add.</param>
    /// <param name="replacingKeys">The old keys, including the ones that the section inherits, that replace default values.</param>
    /// <param name="oldIni">All values that the client has been reading for the window.</param>
    private List<KeyValuePair<string, string>> MergeKeys(string section, List<KeyValuePair<string, string>> oldKeys,
        List<KeyValuePair<string, string>> replacingKeys, IniFile oldIni)
    {
        bool hasAnchorPoint = HasAnchorPoint(replacingKeys);
        bool hasTextureSize = replacingKeys.Any(kvp => kvp.Key == "IdleTexture");
        bool hasBackground = replacingKeys.Any(kvp => kvp.Key is "BackgroundTexture" or "SolidColorBackgroundTexture");
        bool hasVisible = replacingKeys.Any(kvp => kvp.Key == "Visible");
        bool keepReferences = layout.GetBooleanValue(section, KeepReferences, false);
        bool fillsParent = section == windowName && replacingKeys.Any(kvp => kvp.Key is "FillWidth" or "FillHeight");

        List<KeyValuePair<string, string>> keys = GetKeys(layout, section)
            .SelectMany(kvp => fillsParent && kvp.Key == "Size" ? SplitPair(kvp) : [kvp])
            .Where(kvp => kvp.Key is not (DefaultWidth or DefaultHeight or KeepReferences or NewIniFile) && !oldTranslationKeys.Any(key => key.LayoutKey == kvp.Key))
            .Where(kvp => !hasAnchorPoint || kvp.Key is not ("Location" or "$X" or "$Y"))
            .Where(kvp => !hasTextureSize || kvp.Key is not ("$Width" or "$Height"))
            .Where(kvp => !hasBackground || kvp.Key is not ("BackgroundTexture" or "SolidColorBackgroundTexture"))
            .Where(kvp => !hasVisible || kvp.Key != "Enabled")
            .Where(kvp => !replacingKeys.Any(oldKey => IsReplacedBy(kvp.Key, oldKey.Key)
                || (oldKey.Key == kvp.Key && (IsGeometryKey(oldKey) || !oldKeys.Contains(oldKey)))))
            .Select(kvp => keepReferences ? kvp : new KeyValuePair<string, string>(kvp.Key, ReplaceReferences(section, kvp.Value, oldIni)))
            .ToList();

        foreach (KeyValuePair<string, string> oldKey in oldKeys)
        {
            int index = keys.FindIndex(kvp => kvp.Key == oldKey.Key);
            int firstControlIndex = keys.FindIndex(kvp => IsControlKey(kvp.Key));

            if (index > -1)
                keys[index] = oldKey;
            else if (firstControlIndex > -1 && !IsControlKey(oldKey.Key) && (oldKey.Key != "Padding" || section == windowName))
                keys.Insert(firstControlIndex, oldKey);
            else
                keys.Add(oldKey);
        }

        return keys;
    }

    /// <summary>
    /// Converts keys like DistanceFromRightBorder to expressions if the client would now calculate them with another size
    /// or location of the control: before a later key changes it, or before the default values of the section are added.
    /// </summary>
    private List<KeyValuePair<string, string>> ConvertRelativeKeys(string controlName, List<KeyValuePair<string, string>> oldKeys,
        List<string> baseKeys, IniFile oldIni)
    {
        List<KeyValuePair<string, string>> keys = [.. oldKeys];

        // The client used to read the keys of a panel after the ones of its controls. It read the INI file of the options
        // window twice for these controls, so the keys have been using the final values there.
        bool isInPanel = GetParentName(controlName) != windowName;
        bool isReadTwice = isInPanel && windowName == "OptionsWindow";

        foreach ((string key, string property, string dependency) in relativeKeys)
        {
            int index = keys.FindIndex(kvp => kvp.Key == key);

            // A later key for the same property replaces the result in any case
            if (index == -1 || keys.Skip(index + 1).Any(kvp => ChangesProperty(kvp.Key, property)))
                continue;

            bool isChangedLater = !keys.Take(index).Any(kvp => ChangesProperty(kvp.Key, dependency))
                && keys.Skip(index + 1).Any(kvp => ChangesProperty(kvp.Key, dependency));

            string parentSize = $"get{(property is "X" or "Width" ? "Width" : "Height")}($ParentControl)";
            string oldParentSize = isInPanel && !isReadTwice ? ReplaceReferences(controlName, parentSize, oldIni) : parentSize;

            if (!isChangedLater && oldParentSize == parentSize && !baseKeys.Contains(key))
                continue;

            string value = keys[index].Value;
            string distance = value.StartsWith("-", StringComparison.Ordinal) ? $"+ {value.Substring(1)}" : $"- {value}";
            string? defaultValue = isChangedLater && !isReadTwice ? GetLayoutExpression(controlName, dependency, oldIni) : null;
            string current = defaultValue ?? $"get{dependency}($Self)";

            // The client counts everything after a product as a part of it, so a calculated default value comes last
            var expression = new KeyValuePair<string, string>($"${property}", current.StartsWith("(", StringComparison.Ordinal)
                ? $"{oldParentSize} {distance} - {current}"
                : $"{oldParentSize} - {current} {distance}");

            // A button without a default size had the one of its default texture. If another texture replaces it, the button
            // has no size before this texture, so its size is the closest value.
            if (isChangedLater && (isReadTwice || (defaultValue == null && keys.Skip(index).Any(kvp => kvp.Key == "IdleTexture"))))
                keys.Insert(keys.FindLastIndex(kvp => ChangesProperty(kvp.Key, dependency)) + 1, expression);
            else
                keys.Insert(index + 1, expression);

            keys.RemoveAt(index);
        }

        return keys;
    }

    /// <summary>
    /// Converts keys that set the location or the size to expressions if a base file has the same key. The client reads
    /// inherited keys before the default values that the section adds, so these would replace them.
    /// </summary>
    private static IEnumerable<KeyValuePair<string, string>> ConvertInheritedKeys(List<KeyValuePair<string, string>> keys, List<string> baseKeys)
    {
        for (int i = 0; i < keys.Count; i++)
        {
            KeyValuePair<string, string> kvp = keys[i];

            if (!baseKeys.Contains(kvp.Key))
            {
                yield return kvp;
            }
            else if (kvp.Key is "X" or "Y" or "Width" or "Height" && !keys.Skip(i + 1).Any(key => ChangesProperty(key.Key, kvp.Key)))
            {
                yield return new KeyValuePair<string, string>($"${kvp.Key}", kvp.Value);
            }
            else if (kvp.Value.Contains(",") && ((kvp.Key == "Location" && baseKeys.Any(key => key is "X" or "Y"))
                || (kvp.Key == "Size" && (baseKeys.Any(key => key is "Width" or "Height") || keys.Take(i).Any(key => key.Key == "IdleTexture" && !baseKeys.Contains(key.Key))))))
            {
                // A section can only have one expression for a property, and the place of the last one counts
                foreach (KeyValuePair<string, string> pairKey in SplitPair(kvp).Where(pairKey => !keys.Skip(i + 1).Any(key => ChangesProperty(key.Key, pairKey.Key.Substring(1)))))
                    yield return pairKey;
            }
            else
            {
                yield return kvp;
            }
        }
    }

    /// <summary>
    /// Converts a location or a size to one expression for each of its values.
    /// </summary>
    private static KeyValuePair<string, string>[] SplitPair(KeyValuePair<string, string> pair)
    {
        string[] values = pair.Value.Split(',');
        (string firstKey, string secondKey) = pair.Key == "Location" ? ("$X", "$Y") : ("$Width", "$Height");

        return [new KeyValuePair<string, string>(firstKey, values[0].Trim()), new KeyValuePair<string, string>(secondKey, values[1].Trim())];
    }

    /// <summary>
    /// Gets the default textures of a button if its width or one of the textures has been changed.
    /// The client now picks them by the width of the button in the INI file.
    /// </summary>
    private List<KeyValuePair<string, string>> GetDefaultTextures(string controlName, List<KeyValuePair<string, string>> oldKeys)
    {
        if (GetControlType(controlName) != "XNAClientButton" || layout.KeyExists(controlName, "IdleTexture")
            || !oldKeys.Any(kvp => ChangesProperty(kvp.Key, "Width") || kvp.Key == "MatchTextureSize"))
        {
            return [];
        }

        string defaultWidth = GetLayoutValue(controlName, "Width");

        // A layout that a window switches to only changes buttons that already have their textures
        if (defaultWidth == string.Empty)
            return [];

        return new[] { ("IdleTexture", $"{defaultWidth}pxbtn.png"), ("HoverTexture", $"{defaultWidth}pxbtn_c.png") }
            .Where(texture => !oldKeys.Any(kvp => kvp.Key == texture.Item1))
            .Select(texture => new KeyValuePair<string, string>(texture.Item1, texture.Item2))
            .ToList();
    }

    /// <summary>
    /// Replaces references to controls that have been moved or resized in an INI file with their default values.
    /// The client used to calculate the default layout before it read the INI file.
    /// </summary>
    private string ReplaceReferences(string section, string value, IniFile oldIni)
    {
        if (value == CenterOnParent)
            return GetDefaultValue(GetParentName(section), "Width", oldIni) is string width ? $"({width} - getWidth($Self)) / 2" : value;

        return referenceRegex.Replace(value, match =>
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
    }

    /// <summary>
    /// Gets the default value of a property that has been changed in an INI file.
    /// </summary>
    /// <returns>The default value, or <see langword="null"/> if the property wasn't changed or has no default value.</returns>
    private string? GetDefaultValue(string controlName, string property, IniFile oldIni)
    {
        List<KeyValuePair<string, string>> oldKeys = controlName == windowName ? GetWindowKeys(oldIni) : GetOldKeys(oldIni, controlName);

        bool isChanged = oldKeys.Any(kvp => ChangesProperty(kvp.Key, property))
            || (property is "X" or "Y" ? HasAnchorPoint(oldKeys) : layout.KeyExists(controlName, $"$Default{property}") && oldKeys.Any(ChangesTextSize));

        return isChanged ? GetLayoutExpression(controlName, property, oldIni) : null;

        bool ChangesTextSize(KeyValuePair<string, string> kvp)
            => kvp.Key == "FontIndex" || (kvp.Key == "Text" && (property == "Width" || CountLines(kvp.Value) != CountLines(layout.GetStringValue(controlName, "Text", string.Empty))));

        static int CountLines(string text) => text == string.Empty ? 0 : text.Split('@', '\n').Length;
    }

    /// <summary>
    /// Gets the default value of a property for the use in an expression, or <see langword="null"/> if it has none.
    /// </summary>
    private string? GetLayoutExpression(string controlName, string property, IniFile oldIni)
    {
        string value = layout.GetStringValue(controlName, $"$Default{property}", GetLayoutValue(controlName, property));

        if (int.TryParse(value, out _))
            return value;

        return value == string.Empty || value == CenterOnParent ? null : $"({ReplaceReferences(controlName, value, oldIni)})";
    }

    /// <summary>
    /// Gets the value of a property in the default layout, or an empty string if it isn't set.
    /// </summary>
    private string GetLayoutValue(string controlName, string property)
    {
        string[] pair = layout.GetStringValue(controlName, property is "X" or "Y" ? "Location" : "Size", ",").Split(',');

        return layout.GetStringValue(controlName, $"${property}", pair[property is "X" or "Width" ? 0 : 1].Trim());
    }

    /// <summary>
    /// Copies translations of texts that the client used to look up by a key of its code to the keys that belong
    /// to the INI files. The files are edited as text to keep their comments.
    /// </summary>
    private void UpdateTranslations(DirectoryInfo translationsDir)
    {
        if (changedAttributes.Count == 0 || !translationsDir.Exists)
            return;

        foreach (FileInfo file in FindFiles(translationsDir, "*.ini"))
        {
            using var reader = new StreamReader(file.FullName, new UTF8Encoding(false));
            string oldText = reader.ReadToEnd();
            Encoding encoding = reader.CurrentEncoding;
            reader.Close();

            string text = oldText;

            // The file in the Resources folder has no effect if every theme has its own controls
            List<HashSet<(string, string)>> usedChanges = changedAttributes
                .Where(change => !pathComparer.Equals(change.Key, baseFile.FullName) || isResourcesDirUsed || !themeFiles.All(file => changedAttributes.ContainsKey(file.FullName)))
                .Select(change => change.Value)
                .ToList();

            foreach (string controlName in layout.GetSections())
            {
                foreach ((string layoutKey, string attribute) in oldTranslationKeys)
                {
                    string oldKey = layout.GetStringValue(controlName, layoutKey, string.Empty);

                    if (oldKey == string.Empty || usedChanges.All(changes => changes.Contains((controlName, attribute))))
                        continue;

                    text = CopyTranslation(text, oldKey, $"INI:Controls:{GetParentName(controlName)}:{controlName}:{attribute}", file,
                        isChanged: changedAttributes.Values.Any(changes => changes.Contains((controlName, attribute))));
                }

                foreach (string attribute in new[] { "Location", "Size" })
                {
                    if (layout.KeyExists(controlName, attribute) && !changedAttributes.Values.Any(changes => changes.Contains((controlName, attribute))))
                        text = CommentOutTranslation(text, $"INI:Controls:{GetParentName(controlName)}:{controlName}:{attribute}", file);
                }
            }

            if (text != oldText)
                File.WriteAllText(file.FullName, text, encoding);
        }
    }

    /// <summary>
    /// Copies the translation of a key of the client's code to the key of the INI file.
    /// </summary>
    /// <param name="text">The text of the translation file.</param>
    /// <param name="oldKey">The key of the client's code.</param>
    /// <param name="newKey">The key of the INI file.</param>
    /// <param name="file">The translation file.</param>
    /// <param name="isChanged">Whether an INI file has been changing the translated text.</param>
    private static string CopyTranslation(string text, string oldKey, string newKey, FileInfo file, bool isChanged)
    {
        Match oldLine = Regex.Match(text, $@"^{Regex.Escape(oldKey)}(?<value>{ValuePattern})", RegexOptions.Multiline);

        if (!oldLine.Success)
            return text;

        Logger.Log($"Update {file.FullName}: Copy {oldKey} to {newKey}");

        string newLine = newKey + oldLine.Groups["value"].Value;
        Match existingLine = Regex.Match(text, $@"^{Regex.Escape(newKey)}{ValuePattern}", RegexOptions.Multiline);

        if (isChanged)
            Logger.Log($"WARNING: {newKey} is also used by themes with another text. If the translation doesn't fit, set the key in the translation of the theme.");

        // An existing line has been used only if an INI file has been changing the text of the control
        if (existingLine.Success && isChanged)
            return text;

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

    /// <summary>
    /// Checks whether a key changes a property of a control. The size of a button follows its texture.
    /// </summary>
    private static bool ChangesProperty(string key, string property)
        => IsReplacedBy($"${property}", key) || key == $"${property}" || (key == "IdleTexture" && property is "Width" or "Height");

    private bool DefinesControls(IniFile iniFile) => GetKeys(iniFile, windowName).Any(kvp => IsControlKey(kvp.Key));

    /// <summary>
    /// Checks whether the INI file of a window defines the window's controls, itself or by a file that it is based on.
    /// </summary>
    private bool HasLayout(FileInfo file)
        => GetKeys(ReadWithBaseInis(file), Path.GetFileNameWithoutExtension(file.Name)).Any(kvp => IsControlKey(kvp.Key));

    private static bool IsControlKey(string key) => key.StartsWith(ControlKeyPrefix, StringComparison.Ordinal);

    private static bool IsGeometryKey(KeyValuePair<string, string> kvp)
        => geometryKeys.Contains(kvp.Key) || expressionKeys.Values.Any(replacements => replacements.Contains(kvp.Key));

    /// <summary>
    /// Checks whether other controls, the order of the keys or the translations depend on a key.
    /// </summary>
    private static bool IsLayoutKey(KeyValuePair<string, string> kvp)
        => IsGeometryKey(kvp) || kvp.Key is "Text" or "ToolTip" or "FontIndex" or "HoverTexture" or "MatchTextureSize" or "TextAnchor" or "AnchorPoint" or "Padding";

    /// <summary>
    /// Checks whether the keys place a label by an anchor point, which replaces any other location.
    /// </summary>
    private static bool HasAnchorPoint(List<KeyValuePair<string, string>> keys)
    {
        int textAnchorIndex = keys.FindIndex(kvp => kvp.Key == "TextAnchor" && kvp.Value != "NONE");

        return textAnchorIndex > -1 && keys.FindIndex(kvp => kvp.Key == "AnchorPoint") > textAnchorIndex;
    }

    /// <summary>
    /// Checks whether the keys hide a button by a size of zero. A button of the client only needs a width of zero to get
    /// the size of its texture, the one of the UI framework also needs a height of zero.
    /// </summary>
    private bool HasNoSize(string controlName, List<KeyValuePair<string, string>> keys)
    {
        string controlType = GetControlType(controlName);

        return buttonTypes.Contains(controlType) && IsZero("Width", 0) && (controlType != "XNAButton" || IsZero("Height", 1));

        bool IsZero(string property, int index)
        {
            KeyValuePair<string, string> lastKey = keys.LastOrDefault(kvp => ChangesProperty(kvp.Key, property));

            return (lastKey.Key == property && lastKey.Value.Trim() == "0")
                || (lastKey.Key == "Size" && lastKey.Value.Split(',').ElementAtOrDefault(index)?.Trim() == "0");
        }
    }

    /// <summary>
    /// Gets the keys that the client has been reading for the window itself.
    /// </summary>
    private List<KeyValuePair<string, string>> GetWindowKeys(IniFile oldIni)
        => GetOldKeys(oldIni, oldIni.SectionExists(windowName) ? windowName : GenericWindow);

    /// <summary>
    /// Gets the keys that the client has been reading for a control. It used to ignore expression keys.
    /// </summary>
    private static List<KeyValuePair<string, string>> GetOldKeys(IniFile oldIni, string section)
        => GetKeys(oldIni, section).Where(kvp => !expressionKeys.ContainsKey(kvp.Key)).ToList();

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
    /// Renames [ExtraControls] to [$ExtraControls] in the specified files and in the files that they are based on.
    /// The section is only removed from files that already have the new one, because its controls are the ones that
    /// other windows have been using. Panels that only show a texture become extra panels, which let clicks through.
    /// </summary>
    private static void RenameExtraControls(IEnumerable<FileInfo> files, DirectoryInfo resourcesDir)
    {
        // Every file comes after the ones that it is based on
        List<IniFile> iniFiles = [];

        foreach (FileInfo file in files)
            AddWithBaseInis(file);

        foreach (IniFile iniFile in iniFiles.Where(iniFile => !iniFile.SectionExists(NewExtraControls)))
        {
            List<IniFile> baseInis = GetBaseInis(iniFile).ToList();

            foreach (KeyValuePair<string, string> kvp in GetKeys(iniFile, OldExtraControls))
            {
                string name = IsControlKey(kvp.Key) ? kvp.Key.Substring(ControlKeyPrefix.Length) : kvp.Key;
                string key = $"{ControlKeyPrefix}{name}";

                // The key must not replace a control of a base file if it hasn't been doing so before
                if (baseInis.Any(baseIni => baseIni.KeyExists(NewExtraControls, key)) && !baseInis.Any(baseIni => baseIni.KeyExists(OldExtraControls, kvp.Key)))
                    key = $"{ControlKeyPrefix}Extra{name}";

                iniFile.SetStringValue(NewExtraControls, key, kvp.Value);
            }
        }

        foreach (IniFile iniFile in iniFiles)
        {
            // Other panels take the clicks on the controls that they cover, and all windows have these panels now
            List<KeyValuePair<string, string>> framePanels = GetKeys(iniFile, NewExtraControls)
                .Where(kvp => kvp.Value.EndsWith(":XNAPanel", StringComparison.Ordinal))
                .Where(kvp => !GetPanelKeys(iniFiles, kvp.Value.Split(':')[0]).Any(key => IsControlKey(key) || key == "$LeftClickAction"))
                .ToList();

            foreach (KeyValuePair<string, string> kvp in framePanels)
            {
                string name = kvp.Value.Split(':')[0];

                if (!GetPanelKeys(GetBaseInis(iniFile).Append(iniFile), name).Contains("DrawBorders"))
                    iniFile.SetStringValue(name, "DrawBorders", "true");

                iniFile.SetStringValue(NewExtraControls, kvp.Key, $"{name}:XNAExtraPanel");
            }

            if (framePanels.Count > 0)
                Logger.Log($"Update {iniFile.FilePath}: Let clicks through the panels in [{NewExtraControls}]");

            if (iniFile.SectionExists(OldExtraControls))
            {
                Logger.Log($"Update {iniFile.FilePath}: Replace [{OldExtraControls}] with [{NewExtraControls}]");
                iniFile.RemoveSection(OldExtraControls);
            }
            else if (framePanels.Count == 0)
            {
                continue;
            }

            WriteIniFile(iniFile);
        }

        void AddWithBaseInis(FileInfo file)
        {
            if (iniFiles.Any(iniFile => pathComparer.Equals(iniFile.FilePath, file.FullName)))
                return;

            var newIniFile = new IniFile(file.FullName, applyBaseIni: false);

            foreach (FileInfo baseFile in FindBaseFiles(newIniFile, resourcesDir))
                AddWithBaseInis(baseFile);

            iniFiles.Add(newIniFile);
        }

        IEnumerable<IniFile> GetBaseInis(IniFile iniFile)
            => FindBaseFiles(iniFile, resourcesDir)
                .Select(file => iniFiles.First(baseIni => pathComparer.Equals(baseIni.FilePath, file.FullName)))
                .SelectMany(baseIni => GetBaseInis(baseIni).Append(baseIni));

        static List<string> GetPanelKeys(IEnumerable<IniFile> inis, string name)
        {
            List<KeyValuePair<string, string>> keys = inis.SelectMany(ini => GetKeys(ini, name)).ToList();
            IEnumerable<string> baseSections = keys.Where(kvp => kvp.Key == BaseSection).Select(kvp => kvp.Value);

            return keys.Concat(baseSections.SelectMany(section => inis.SelectMany(ini => GetKeys(ini, section)))).Select(kvp => kvp.Key).ToList();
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
    private IniFile ReadWithBaseInis(FileInfo file) => ReadWithBaseInis(file, file.Directory!);

    private IniFile ReadWithBaseInis(FileInfo file, DirectoryInfo themeDir) => new CCIniFile(file.FullName, themeDir.FullName, resourcesDir.FullName);

    /// <summary>
    /// Finds the files that an INI file is based on. For a file in the Resources folder, $THEME_DIR$ can be any theme.
    /// </summary>
    private static List<FileInfo> FindBaseFiles(IniFile iniFile, DirectoryInfo resourcesDir)
    {
        DirectoryInfo directory = new FileInfo(iniFile.FilePath).Directory!;
        bool isThemeFile = !pathComparer.Equals(directory.FullName, GetFile(resourcesDir, GenericWindowIni).DirectoryName);

        return iniFile.GetStringValue(IniSystem, BasedOn, string.Empty)
            .Split([','], StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(GetFiles)
            .Where(file => file.Exists && !pathComparer.Equals(file.FullName, iniFile.FilePath))
            .ToList();

        IEnumerable<FileInfo> GetFiles(string basedOn)
        {
            if (!basedOn.Contains(ThemeDir))
                return [GetFile(directory, basedOn)];

            if (!isThemeFile)
                return FindFiles(resourcesDir, Path.GetFileName(basedOn.Replace('\\', '/')));

            string relativePath = basedOn.Replace(ThemeDir, ".");

            return [GetFile(directory, relativePath), GetFile(resourcesDir, relativePath)];
        }
    }

    private static List<KeyValuePair<string, string>> GetKeys(IniFile iniFile, string section)
        => iniFile.GetSection(section)?.Keys ?? [];

    /// <summary>
    /// Writes an INI file. The texts of text blocks need another line break and semicolon, because they become normal keys.
    /// </summary>
    private static void WriteIniFile(IniFile iniFile)
    {
        foreach (string section in iniFile.GetSections())
        {
            foreach (KeyValuePair<string, string> kvp in GetKeys(iniFile, section).Where(kvp => kvp.Value.Contains("\n") || kvp.Value.Contains(";")).ToList())
                iniFile.SetStringValue(section, kvp.Key, kvp.Value.Replace("\r", string.Empty).Replace("\n", "@").Replace(";", @"\semicolon"));
        }

        iniFile.WriteIniFile();
    }

    private static void AddKeys(IniFile iniFile, string section, IEnumerable<KeyValuePair<string, string>> keys)
    {
        foreach (KeyValuePair<string, string> kvp in keys)
            iniFile.SetStringValue(section, kvp.Key, kvp.Value);
    }
}
