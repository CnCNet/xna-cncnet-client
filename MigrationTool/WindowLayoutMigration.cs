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
/// controls that the code used to create, with the values that the code used to give them. In addition,
/// <c>$OldTranslationKey</c> names the translation key that the code used for the text of a control.
/// </remarks>
internal sealed class WindowLayoutMigration
{
    private const string GenericWindow = nameof(GenericWindow);
    private const string GenericWindowIni = $"{GenericWindow}.ini";
    private const string OldExtraControls = "ExtraControls";
    private const string NewExtraControls = $"${OldExtraControls}";
    private const string ControlKeyPrefix = "$CC";
    private const string BaseSection = "$BaseSection";
    private const string OldTranslationKey = "$OldTranslationKey";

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

    private readonly DirectoryInfo resourcesDir;
    private readonly string windowName;
    private readonly IniFile layout;

    /// <summary>
    /// Controls whose text has been changed in an INI file, so that a translation of the default text doesn't fit.
    /// </summary>
    private readonly HashSet<string> controlsWithCustomText = [];

    private bool controlsAdded;

    private WindowLayoutMigration(DirectoryInfo resourcesDir, string windowName, IniFile layout)
    {
        this.resourcesDir = resourcesDir;
        this.windowName = windowName;
        this.layout = layout;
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
            if (AddNewExtraControls(genericWindowIni))
                genericWindowIni.WriteIniFile();
        }

        foreach (string resourceName in resourceNames)
        {
            using Stream stream = assembly.GetManifestResourceStream(resourceName)!;
            string windowName = Path.GetFileNameWithoutExtension(resourceName.Substring(resourcePrefix.Length));

            new WindowLayoutMigration(resourcesDir, windowName, new IniFile(stream)).Apply();
        }
    }

    private void Apply()
    {
        foreach (FileInfo file in FindFiles(resourcesDir, $"{windowName}.ini"))
            UpdateWindowIni(new IniFile(file.FullName, applyBaseIni: false), ReadWithBaseInis(file));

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
        var genericWindowIni = ReadWithBaseInis(GetFile(resourcesDir, GenericWindowIni));

        CreateWindowIni(resourcesDir, $@"$THEME_DIR$\{GenericWindowIni}", genericWindowIni);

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

        UpdateWindowIni(windowIni, genericWindowIni);
    }

    /// <summary>
    /// Checks whether both files leave the window in the same state, apart from keys that it inherits in any case.
    /// </summary>
    private bool HasSameValues(IniFile first, IniFile second)
    {
        if (first.SectionExists(windowName) != second.SectionExists(windowName))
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

        if (AddNewExtraControls(windowIni))
            windowIni.RemoveSection(OldExtraControls);

        if (DefinesControls(oldIni))
        {
            Logger.Log($"Update {windowIni.FilePath}: The controls are defined in the file that it is based on");
            windowIni.WriteIniFile();
            return;
        }

        var updatedIni = new IniFile { FilePath = windowIni.FilePath };
        AddKeys(updatedIni, "INISystem", GetKeys(windowIni, "INISystem"));

        if (!oldIni.SectionExists(windowName) && oldIni.SectionExists(GenericWindow))
            updatedIni.SetStringValue(windowName, BaseSection, GenericWindow);

        AddKeys(updatedIni, windowName, GetKeys(windowIni, windowName).Where(kvp => !expressionKeys.ContainsKey(kvp.Key)));
        AddKeys(updatedIni, windowName, GetKeys(layout, windowName));

        foreach (string controlName in layout.GetSections().Where(name => name != windowName))
            AddKeys(updatedIni, controlName, MergeControlKeys(controlName, GetKeys(oldIni, controlName)));

        foreach (string section in windowIni.GetSections().Where(name => !updatedIni.SectionExists(name)))
            AddKeys(updatedIni, section, GetKeys(windowIni, section));

        Logger.Log($"Update {updatedIni.FilePath}: Add the controls of {windowName}");
        updatedIni.WriteIniFile();
        controlsAdded = true;
    }

    /// <summary>
    /// Applies the old keys of a control on top of its default layout. The client used to read the old keys after
    /// the control had been set up, so keys that change the location or the size have to stay in order at the end.
    /// </summary>
    private List<KeyValuePair<string, string>> MergeControlKeys(string controlName, List<KeyValuePair<string, string>> oldKeys)
    {
        List<KeyValuePair<string, string>> keys = GetKeys(layout, controlName)
            .Where(kvp => kvp.Key != OldTranslationKey)
            .ToList();

        // The client used to ignore these
        oldKeys = oldKeys.Where(kvp => kvp.Key != BaseSection && !expressionKeys.ContainsKey(kvp.Key)).ToList();

        if (oldKeys.Any(kvp => kvp.Key == "Text"))
            controlsWithCustomText.Add(controlName);

        // Buttons pick their default textures by width, which now happens after reading the INI file
        if (GetControlType(controlName) == "XNAClientButton" && oldKeys.Any(kvp => kvp.Key is "Size" or "Width")
            && !oldKeys.Any(kvp => kvp.Key == "IdleTexture"))
        {
            string defaultWidth = layout.GetStringValue(controlName, "Size", string.Empty).Split(',')[0];
            keys.Add(new KeyValuePair<string, string>("IdleTexture", $"{defaultWidth}pxbtn.png"));

            if (!oldKeys.Any(kvp => kvp.Key == "HoverTexture"))
                keys.Add(new KeyValuePair<string, string>("HoverTexture", $"{defaultWidth}pxbtn_c.png"));
        }

        foreach (KeyValuePair<string, string> oldKey in oldKeys)
        {
            int index = keys.FindIndex(kvp => kvp.Key == oldKey.Key);

            if (index > -1 && !geometryKeys.Contains(oldKey.Key))
            {
                keys[index] = oldKey;
                continue;
            }

            keys.RemoveAll(kvp => kvp.Key == oldKey.Key
                || (expressionKeys.TryGetValue(kvp.Key, out string[]? replacements) && replacements.Contains(oldKey.Key)));

            keys.Add(oldKey);
        }

        return keys;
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

            foreach (string controlName in layout.GetSections().Where(name => !controlsWithCustomText.Contains(name)))
            {
                string oldKey = layout.GetStringValue(controlName, OldTranslationKey, string.Empty);

                if (oldKey != string.Empty)
                    text = CopyTranslation(text, oldKey, $"INI:Controls:{GetParentName(controlName)}:{controlName}:Text", file);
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

    private bool DefinesControls(IniFile iniFile)
        => GetKeys(iniFile, windowName).Any(kvp => kvp.Key.StartsWith(ControlKeyPrefix, StringComparison.Ordinal));

    private string GetControlType(string controlName) => GetControlDefinition(controlName).Type;

    private string GetParentName(string controlName) => GetControlDefinition(controlName).Parent;

    private (string Parent, string Type) GetControlDefinition(string controlName)
    {
        foreach (string section in layout.GetSections())
        {
            foreach (KeyValuePair<string, string> kvp in GetKeys(layout, section))
            {
                string[] parts = kvp.Value.Split(':');

                if (kvp.Key.StartsWith(ControlKeyPrefix, StringComparison.Ordinal) && parts[0] == controlName)
                    return (section, parts[1]);
            }
        }

        return (string.Empty, string.Empty);
    }

    /// <summary>
    /// Copies [ExtraControls] to the section that is read by windows that define their controls in an INI file.
    /// </summary>
    /// <returns><see langword="true"/> if the file was changed.</returns>
    private static bool AddNewExtraControls(IniFile iniFile)
    {
        if (!iniFile.SectionExists(OldExtraControls) || iniFile.SectionExists(NewExtraControls))
            return false;

        Logger.Log($"Update {iniFile.FilePath}: Copy [{OldExtraControls}] to [{NewExtraControls}]");

        foreach (KeyValuePair<string, string> kvp in GetKeys(iniFile, OldExtraControls))
            iniFile.SetStringValue(NewExtraControls, ControlKeyPrefix + kvp.Key, kvp.Value);

        return true;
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
    private IniFile ReadWithBaseInis(FileInfo file) => new CCIniFile(file.FullName, file.DirectoryName!, resourcesDir.FullName);

    private static List<KeyValuePair<string, string>> GetKeys(IniFile iniFile, string section)
        => iniFile.GetSection(section)?.Keys ?? [];

    private static void AddKeys(IniFile iniFile, string section, IEnumerable<KeyValuePair<string, string>> keys)
    {
        foreach (KeyValuePair<string, string> kvp in keys)
            iniFile.SetStringValue(section, kvp.Key, kvp.Value);
    }
}
