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
            RemoveDefaultGameCreationWindowSize(genericWindowIniFile);

        foreach (FileInfo passwordRequestWindowIniFile in ResouresDir.GetFiles("PasswordRequestWindow.ini", SearchOption.AllDirectories))
            RenamePasswordRequestWindowOKButton(passwordRequestWindowIniFile);
    }

    /// <summary>
    /// Removes [GameCreationWindow] Size=490,205 that older default themes shipped in GenericWindow.ini.
    /// It clips the game creation window. Other values are kept, since a theme may have set them on purpose.
    /// </summary>
    private static void RemoveDefaultGameCreationWindowSize(FileInfo genericWindowIniFile)
    {
        var genericWindowIni = new IniFile(genericWindowIniFile.FullName);

        if (HasLocalValue(genericWindowIni, "GameCreationWindow", "Size", "490,205") &&
            RemoveKeyWithLog(genericWindowIni, "GameCreationWindow", "Size"))
        {
            genericWindowIni.WriteIniFile();
        }
    }

    /// <summary>
    /// The OK button of the password request window was renamed from btnOK to btnPasswordOK,
    /// so that a [btnOK] section in GenericWindow.ini no longer applies to it.
    /// </summary>
    private static void RenamePasswordRequestWindowOKButton(FileInfo passwordRequestWindowIniFile)
    {
        var passwordRequestWindowIni = new IniFile(passwordRequestWindowIniFile.FullName);

        if (RenameSectionWithLog(passwordRequestWindowIni, "btnOK", "btnPasswordOK"))
            passwordRequestWindowIni.WriteIniFile();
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

