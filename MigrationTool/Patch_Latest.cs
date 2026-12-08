using System.IO;
using System.Linq;

using Rampastring.Tools;

namespace MigrationTool;

internal class Patch_Latest : Patch
{
    public Patch_Latest(string clientPath) : base(clientPath)
    {
    }

    public override ClientVersion PatchVersion => ClientVersion.Latest;

    public override void Apply()
    {
        base.Apply();

        // Write migration steps for the next release in Patch_Latest.Apply, especially
        // when the next version number is not decided yet. Patch_Latest.Apply must be
        // empty before an official release.

        foreach (FileInfo genericWindowIniFile in ResouresDir.GetFiles("GenericWindow.ini", SearchOption.AllDirectories))
            RemoveDefaultThemeGenericWindowValues(genericWindowIniFile);
    }

    /// <summary>
    /// Removes two values that older default themes shipped in GenericWindow.ini.
    /// [GameCreationWindow] Size=490,205 clips the game creation window, and
    /// [btnOK] DistanceFromRightBorder=25 applies to every window that reads GenericWindow.ini,
    /// which moves the OK button of the password request window over its Cancel button.
    /// Values other than the defaults are kept, since a theme may have set them on purpose.
    /// </summary>
    private static void RemoveDefaultThemeGenericWindowValues(FileInfo genericWindowIniFile)
    {
        var genericWindowIni = new IniFile(genericWindowIniFile.FullName);
        bool changed = false;

        if (HasLocalValue(genericWindowIni, "GameCreationWindow", "Size", "490,205"))
            changed |= RemoveKeyWithLog(genericWindowIni, "GameCreationWindow", "Size");

        if (HasLocalValue(genericWindowIni, "btnOK", "DistanceFromRightBorder", "25"))
        {
            changed |= RemoveKeyWithLog(genericWindowIni, "btnOK", "DistanceFromRightBorder");

            if (genericWindowIni.GetSectionKeys("btnOK").Count == 0)
            {
                genericWindowIni.RemoveSection("btnOK");
                Logger.Log($"Update {genericWindowIni.FilePath}: Remove empty [btnOK] section");
            }
        }

        if (changed)
            genericWindowIni.WriteIniFile();
    }

    private static bool HasLocalValue(IniFile iniFile, string section, string key, string value)
    {
        if (!iniFile.KeyExists(section, key))
            return false;

        string currentValue = new string(iniFile.GetStringValue(section, key, string.Empty).Where(c => !char.IsWhiteSpace(c)).ToArray());

        if (currentValue == value)
            return true;

        Logger.Log($"Update {iniFile.FilePath}: Skip removing [{section}]->{key}, reason: value {currentValue} differs from the old default {value}");
        return false;
    }
}

