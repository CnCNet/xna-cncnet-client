using Rampastring.Tools;

namespace ClientGUI.Settings
{
    interface IFileSetting : IUserSetting
    {
        /// <summary>
        /// Determines if the setting availability is checked on runtime.
        /// </summary>
        bool CheckAvailability { get; }

        /// <summary>
        /// Determines if the client would adjust the setting value automatically
        /// if the current value becomes unavailable.
        /// </summary>
        bool ResetUnavailableValue { get; }

        /// <summary>
        /// Refreshes the setting to account for possible
        /// changes that could affect it's functionality.
        /// </summary>
        /// <returns>A bool that determines whether the 
        /// setting's value was changed.</returns>
        bool RefreshSetting();

        /// <summary>
        /// Reads the lists of files from the setting's section of an INI file.
        /// </summary>
        /// <remarks>
        /// GetAttributes calls it after it has read the other keys of the section. The INI reader calls it
        /// for a setting that a <c>$CC</c> key creates, because it reads the section without GetAttributes.
        /// </remarks>
        /// <param name="iniFile">The INI file.</param>
        void ReadFileLists(IniFile iniFile);
    }
}
