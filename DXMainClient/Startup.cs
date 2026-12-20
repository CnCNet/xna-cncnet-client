using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;
using DTAClient.Domain;
using ClientCore;
using Rampastring.Tools;
using DTAClient.DXGUI;
using ClientUpdater;
using System.Security.Principal;
using System.DirectoryServices;
using System.Linq;
using DTAClient.Online;
using ClientCore.INIProcessing;
using System.Threading.Tasks;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ClientCore.Settings;
using ClientGUI;
using Steamworks;

namespace DTAClient
{
    /// <summary>
    /// A class that handles initialization of the Client.
    /// </summary>
    public class Startup
    {
        public const int UNATTENDED_UPDATE_SUCCEEDED = 0;
        public const int UNATTENDED_UPDATE_FAILED = 1;
        public const int UNATTENDED_UPDATE_MANUAL_UPDATE_REQUIRED = 2;

        /// <summary>
        /// How long to wait for the second-stage updater during an unattended update.
        /// An older second-stage updater waits for a key press on failure, so it can hang in a hidden console.
        /// </summary>
        private static readonly TimeSpan SecondStageUpdaterTimeout = TimeSpan.FromMinutes(10);

        /// <summary>
        /// The main method for startup and initialization.
        /// </summary>
        /// <param name="unattendedUpdate">Whether to only check for and install updates without showing any UI.</param>
        public void Execute(bool unattendedUpdate)
        {
            ProgramConstants.RESOURCES_DIR = SafePath.CombineDirectoryPath(ProgramConstants.BASE_RESOURCE_PATH, UserINISettings.Instance.ThemeFolderPath);

            DirectoryInfo resourcesDirectory = SafePath.GetDirectory(ProgramConstants.GetResourcePath());

            if (!resourcesDirectory.Exists)
                throw new DirectoryNotFoundException("Theme directory not found!" + Environment.NewLine + ProgramConstants.RESOURCES_DIR);

            Logger.Log("Initializing updater.");

            SafePath.DeleteFileIfExists(ProgramConstants.GamePath, "version_u");

            Updater.Initialize(ProgramConstants.GamePath, ProgramConstants.GetBaseResourcePath(), ClientConfiguration.Instance.SettingsIniName, ClientConfiguration.Instance.LocalGame, SafePath.GetFile(ProgramConstants.StartupExecutable).Name);

            if (unattendedUpdate)
            {
                DeleteTemporaryUpdaterDirectory();
                Environment.ExitCode = RunUnattendedUpdate();

                return;
            }

            Logger.Log("OSDescription: " + RuntimeInformation.OSDescription);
            Logger.Log("OSArchitecture: " + RuntimeInformation.OSArchitecture);
            Logger.Log("ProcessArchitecture: " + RuntimeInformation.ProcessArchitecture);
            Logger.Log("FrameworkDescription: " + RuntimeInformation.FrameworkDescription);
            Logger.Log("Selected OS profile: " + MainClientConstants.OSId);
            Logger.Log("Current culture: " + CultureInfo.CurrentCulture);

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // The query in CheckSystemSpecifications takes lots of time,
                // so we'll do it in a separate thread to make startup faster
                Thread thread = new Thread(CheckSystemSpecifications);
                thread.Start();
            }

            // Using tasks here causes crashes on Wine for some reason
            Thread onlineIdThread = new Thread(GenerateOnlineId);
            onlineIdThread.Start();

            if (GameLogManager.IsSupported)
                Task.Run(GameLogManager.PruneGameLogs);

            Task.Run(ChatLogger.PruneChatHistory);

            Task.Run(MigrateOldLogFiles);

            // Start INI file preprocessor
            PreprocessorBackgroundTask.Instance.Run();

            DeleteTemporaryUpdaterDirectory();

            if (ClientConfiguration.Instance.CreateSavedGamesDirectory)
            {
                DirectoryInfo savedGamesFolder = SafePath.GetDirectory(ProgramConstants.GamePath, "Saved Games");

                if (!savedGamesFolder.Exists)
                {
                    Logger.Log("Saved Games directory does not exist - attempting to create one.");
                    try
                    {
                        savedGamesFolder.Create();
                    }
                    catch
                    {
                    }
                }
            }

            SinglePlayerSavedGameManager.PruneSavedGames();

            if (Updater.CustomComponents != null)
            {
                Logger.Log("Removing partial custom component downloads.");
                foreach (var component in Updater.CustomComponents)
                {
                    try
                    {
                        SafePath.DeleteFileIfExists(ProgramConstants.GamePath, FormattableString.Invariant($"{component.LocalPath}_u"));
                    }
                    catch
                    {

                    }
                }
            }

            FinalSunSettings.WriteFinalSunIniAsync();

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                WriteInstallPathToRegistry();

            ClientConfiguration.Instance.RefreshSettings();

            using GameClass gameClass = new GameClass();

            if (!UserINISettings.Instance.BorderlessWindowedClient)
            {
                // Find the largest recommended resolution as the default windowed resolution
                var bestRecommendedResolution = XNAScreenResolutionManager.GetBestRecommendedResolution();

                UserINISettings.Instance.ClientResolutionX = new IntSetting(UserINISettings.Instance.SettingsIni, UserINISettings.VIDEO, "ClientResolutionX", bestRecommendedResolution.Width);
                UserINISettings.Instance.ClientResolutionY = new IntSetting(UserINISettings.Instance.SettingsIni, UserINISettings.VIDEO, "ClientResolutionY", bestRecommendedResolution.Height);
            }
            else
            {
                // Find the largest fullscreen resolution as the default fullscreen resolution
                var resolution = XNAScreenResolutionManager.SafeFullScreenResolution;
                UserINISettings.Instance.ClientResolutionX = new IntSetting(UserINISettings.Instance.SettingsIni, UserINISettings.VIDEO, "ClientResolutionX", resolution.Width);
                UserINISettings.Instance.ClientResolutionY = new IntSetting(UserINISettings.Instance.SettingsIni, UserINISettings.VIDEO, "ClientResolutionY", resolution.Height);
            }

#if DEBUG
            // Calculate hashes
            {
                FileHashCalculator fhc = new();
                fhc.CalculateHashes();
            }
#endif

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                Task.Run(InitSteamworks);

            gameClass.Run();
        }

        private static void DeleteTemporaryUpdaterDirectory()
        {
            DirectoryInfo updaterFolder = SafePath.GetDirectory(ProgramConstants.GamePath, "Updater");

            if (updaterFolder.Exists)
            {
                Logger.Log("Attempting to delete temporary updater directory.");
                try
                {
                    updaterFolder.Delete(true);
                }
                catch
                {
                }
            }

            DeleteMovedAsideUpdaterFiles();
        }

        /// <summary>
        /// Deletes the files that the second-stage updater renamed during an unattended update because
        /// this client still had them loaded. They are no longer in use once the client has restarted.
        /// </summary>
        private static void DeleteMovedAsideUpdaterFiles()
        {
            // note: both names should be consistent with the ones in xna-cncnet-client/SecondStageUpdater/Program.cs
            const string movedAsideFileExtension = ".updater-old";
            FileInfo listFile = SafePath.GetFile(ProgramConstants.ClientUserFilesPath, "SecondStageUpdaterLeftovers.txt");

            if (!listFile.Exists)
                return;

            string[] remainingFiles = File.ReadAllLines(listFile.FullName)
                .Select(line => line.Trim())
                .Where(relativePath => relativePath.EndsWith(movedAsideFileExtension, StringComparison.OrdinalIgnoreCase))
                .Where(relativePath => !TryDeleteMovedAsideUpdaterFile(relativePath))
                .ToArray();

            try
            {
                if (remainingFiles.Length == 0)
                    listFile.Delete();
                else
                    File.WriteAllLines(listFile.FullName, remainingFiles);
            }
            catch (Exception ex)
            {
                Logger.Log("Failed to update " + listFile.Name + ". Message: " + ex.Message);
            }
        }

        private static bool TryDeleteMovedAsideUpdaterFile(string relativePath)
        {
            try
            {
                FileInfo movedAsideFile = SafePath.GetFile(ProgramConstants.GamePath, relativePath);

                if (movedAsideFile.Exists)
                {
                    Logger.Log("Deleting file left by the second-stage updater: " + relativePath);
                    movedAsideFile.Delete();
                }

                return true;
            }
            catch (Exception ex)
            {
                Logger.Log("Failed to delete file left by the second-stage updater: " + relativePath + ". Message: " + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Checks for updates and installs them without showing any UI.
        /// </summary>
        /// <returns>The exit code of the client process.</returns>
        private static int RunUnattendedUpdate()
        {
            if (Updater.UpdateMirrors.Count < 1)
            {
                Logger.Log("Unattended update: No update mirrors are configured.");
                return UNATTENDED_UPDATE_FAILED;
            }

            Updater.Unattended = true;
            Updater.CheckLocalFileVersions();

            var versionCheck = new TaskCompletionSource<bool>();
            Updater.FileIdentifiersUpdated += () => versionCheck.TrySetResult(true);
            Updater.CheckForUpdates();
            versionCheck.Task.Wait();

            switch (Updater.VersionState)
            {
                case VersionState.UPTODATE:
                    Logger.Log("Unattended update: The game is up to date.");
                    return UNATTENDED_UPDATE_SUCCEEDED;
                case VersionState.OUTDATED when Updater.ManualUpdateRequired:
                    Logger.Log("Unattended update: A manual update is required. Download URL: " + Updater.ManualDownloadURL);
                    return UNATTENDED_UPDATE_MANUAL_UPDATE_REQUIRED;
                case VersionState.OUTDATED:
                    break;
                default:
                    Logger.Log("Unattended update: Checking for updates failed.");
                    return UNATTENDED_UPDATE_FAILED;
            }

            Logger.Log("Unattended update: Updating to version " + Updater.ServerGameVersion + ".");

            var update = new TaskCompletionSource<bool>();
            Updater.OnUpdateCompleted += () => update.TrySetResult(true);
            Updater.OnUpdateFailed += _ => update.TrySetResult(false);

            // The second-stage updater replaces the remaining files after this process exits
            Updater.Restart += (_, _) => update.TrySetResult(true);

            Updater.StartUpdate();

            if (!update.Task.Result)
            {
                Logger.Log("Unattended update: The update failed.");
                return UNATTENDED_UPDATE_FAILED;
            }

            if (Updater.SecondStageUpdaterProcess != null)
                Logger.Log("Unattended update: Files downloaded. The second-stage updater replaces them after the client exits.");
            else
                Logger.Log("Unattended update: The update finished.");

            return UNATTENDED_UPDATE_SUCCEEDED;
        }

        /// <summary>
        /// Waits for the second-stage updater started by an unattended update, if any, and sets the exit code from its result.
        /// The second-stage updater waits for the client mutex, so this must be called after the mutex is released.
        /// </summary>
        public static void WaitForSecondStageUpdater()
        {
            using Process process = Updater.SecondStageUpdaterProcess;

            if (process == null)
                return;

            Logger.Log("Unattended update: Waiting for the second-stage updater to finish.");

            if (!process.WaitForExit((int)SecondStageUpdaterTimeout.TotalMilliseconds))
            {
                Logger.Log("Unattended update: Timed out waiting for the second-stage updater.");
                Environment.ExitCode = UNATTENDED_UPDATE_FAILED;
                return;
            }

            if (process.ExitCode != 0)
            {
                Logger.Log("Unattended update: The second-stage updater failed with exit code " + process.ExitCode + ". See SecondStageUpdater.log.");
                Environment.ExitCode = UNATTENDED_UPDATE_FAILED;
                return;
            }

            Logger.Log("Unattended update: The update finished.");
        }

        [SupportedOSPlatform("windows")]
        private void InitSteamworks()
        {
            if (UserINISettings.Instance.SteamIntegration)
            {
                uint? steamAppId = ClientConfiguration.Instance.ClientGameType.ToSteamAppId();
                if (!steamAppId.HasValue)
                    return;

                try
                {
                    Logger.Log("Steam init called");
                    SteamClient.Init(steamAppId.Value);
                }
                catch (System.Exception e)
                {
                    Logger.Log("Steam init failed: " + e.Message);
                    // Couldn't init for some reason (steam is closed etc)
                }
            }
        }

        /// <summary>
        /// Move log files from obsolete directories to currently used ones and adjust filenames to match currently used timestamp scheme.
        /// </summary>
        private void MigrateOldLogFiles()
        {
            MigrateLogFiles(SafePath.GetDirectory(ProgramConstants.ClientUserFilesPath, "ClientCrashLogs"), "ClientCrashLog*.txt");
            MigrateLogFiles(SafePath.GetDirectory(ProgramConstants.ClientUserFilesPath, "GameCrashLogs"), "EXCEPT*.txt");
            MigrateLogFiles(SafePath.GetDirectory(ProgramConstants.ClientUserFilesPath, "SyncErrorLogs"), "SYNC*.txt");
        }

        /// <summary>
        /// Move log files matching given search pattern from specified directory to another one and adjust filename timestamps.
        /// </summary>
        /// <param name="newDirectory">New log files directory.</param>
        /// <param name="searchPattern">Search string the log file names must match against to be copied. Can contain wildcard characters (* and ?) but doesn't support regular expressions.</param>
        private static void MigrateLogFiles(DirectoryInfo newDirectory, string searchPattern)
        {
            DirectoryInfo currentDirectory = SafePath.GetDirectory(ProgramConstants.ClientUserFilesPath, "ErrorLogs");
            try
            {
                if (!currentDirectory.Exists)
                    return;

                if (!newDirectory.Exists)
                    newDirectory.Create();

                foreach (FileInfo file in currentDirectory.EnumerateFiles(searchPattern))
                {
                    string filenameTS = Path.GetFileNameWithoutExtension(file.Name);
                    string[] ts = filenameTS.Split(new string[] { "_" }, StringSplitOptions.RemoveEmptyEntries);

                    string timestamp = string.Empty;
                    string baseFilename = Path.GetFileNameWithoutExtension(ts[0]);

                    if (ts.Length >= 6)
                    {
                        timestamp = string.Format("_{0}_{1}_{2}_{3}_{4}",
                            ts[3], ts[2].PadLeft(2, '0'), ts[1].PadLeft(2, '0'), ts[4].PadLeft(2, '0'), ts[5].PadLeft(2, '0'));
                    }

                    string newFilename = SafePath.CombineFilePath(newDirectory.FullName, baseFilename, timestamp, file.Extension);
                    file.MoveTo(newFilename);
                }

                if (!currentDirectory.EnumerateFiles().Any())
                    currentDirectory.Delete();
            }
            catch (Exception ex)
            {
                Logger.Log("MigrateLogFiles: An error occured while moving log files from " +
                    currentDirectory.Name + " to " +
                    newDirectory.Name + ". Message: " + ex.ToString());
            }
        }

        /// <summary>
        /// Writes processor, graphics card and memory info to the log file.
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static void CheckSystemSpecifications()
        {
            string cpu = string.Empty;
            string videoController = string.Empty;
            string memory = string.Empty;

            ManagementObjectSearcher searcher;

            try
            {
                searcher = new ManagementObjectSearcher("SELECT * FROM Win32_Processor");

                foreach (var proc in searcher.Get())
                {
                    cpu = cpu + proc["Name"].ToString().Trim() + " (" + proc["NumberOfCores"] + " cores) ";
                }

            }
            catch
            {
                cpu = "CPU info not found";
            }

            try
            {
                searcher = new ManagementObjectSearcher("SELECT * FROM Win32_VideoController");

                foreach (ManagementObject mo in searcher.Get())
                {
                    var currentBitsPerPixel = mo.Properties["CurrentBitsPerPixel"];
                    var description = mo.Properties["Description"];
                    if (currentBitsPerPixel != null && description != null)
                    {
                        if (currentBitsPerPixel.Value != null)
                            videoController = videoController + "Video controller: " + description.Value.ToString().Trim() + " ";
                    }
                }
            }
            catch
            {
                cpu = "Video controller info not found";
            }

            try
            {
                searcher = new ManagementObjectSearcher("Select * From Win32_PhysicalMemory");
                ulong total = 0;

                foreach (ManagementObject ram in searcher.Get())
                {
                    total += Convert.ToUInt64(ram.GetPropertyValue("Capacity"));
                }

                if (total != 0)
                    memory = "Total physical memory: " + (total >= 1073741824 ? total / 1073741824 + "GB" : total / 1048576 + "MB");
            }
            catch
            {
                cpu = "Memory info not found";
            }

            Logger.Log(string.Format("Hardware info: {0} | {1} | {2}", cpu.Trim(), videoController.Trim(), memory));
        }

        /// <summary>
        /// Generate an ID for online play.
        /// </summary>
        private static void GenerateOnlineId()
        {
#if !WINFORMS
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
#endif
#pragma warning disable format
                try
                {
                    ManagementObjectCollection mbsList = null;
                    ManagementObjectSearcher mbs = new ManagementObjectSearcher("Select * From Win32_processor");
                    mbsList = mbs.Get();
                    string cpuid = "";

                    foreach (ManagementObject mo in mbsList)
                        cpuid = mo["ProcessorID"].ToString();

                    ManagementObjectSearcher mos = new ManagementObjectSearcher("SELECT * FROM Win32_BaseBoard");
                    var moc = mos.Get();
                    string mbid = "";

                    foreach (ManagementObject mo in moc)
                        mbid = (string)mo["SerialNumber"];

                    string sid = new SecurityIdentifier((byte[])new DirectoryEntry(string.Format("WinNT://{0},Computer", Environment.MachineName)).Children.Cast<DirectoryEntry>().First().InvokeGet("objectSID"), 0).AccountDomainSid.Value;

                    Connection.SetId(cpuid + mbid + sid);
                    using RegistryKey key = Registry.CurrentUser.CreateSubKey("SOFTWARE\\" + ClientConfiguration.Instance.InstallationPathRegKey);
                    key.SetValue("Ident", cpuid + mbid + sid);
                }
                catch (Exception)
                {
                    Random rn = new Random();

                    using RegistryKey key = Registry.CurrentUser.CreateSubKey("SOFTWARE\\" + ClientConfiguration.Instance.InstallationPathRegKey);
                    string str = rn.Next(Int32.MaxValue - 1).ToString();

                    try
                    {
                        Object o = key.GetValue("Ident");
                        if (o == null)
                            key.SetValue("Ident", str);
                        else
                            str = o.ToString();
                    }
                    catch { }

                    Connection.SetId(str);
                }
#pragma warning restore format
#if !WINFORMS
            }
            else
            {
                try
                {
                    string machineId = File.ReadAllText("/var/lib/dbus/machine-id");

                    Connection.SetId(machineId);
                }
                catch (Exception)
                {
                    Connection.SetId(new Random().Next(int.MaxValue - 1).ToString());
                }
            }
#endif
        }

        /// <summary>
        /// Writes the game installation path to the Windows registry.
        /// </summary>
        [SupportedOSPlatform("windows")]
        private static void WriteInstallPathToRegistry()
        {
            if (!UserINISettings.Instance.WritePathToRegistry)
            {
                Logger.Log("Skipping writing installation path to the Windows Registry because of INI setting.");
                return;
            }

            Logger.Log("Writing installation path to the Windows registry.");

            try
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey("SOFTWARE\\" + ClientConfiguration.Instance.InstallationPathRegKey);
                key.SetValue("InstallPath", ProgramConstants.GamePath);
            }
            catch
            {
                Logger.Log("Failed to write installation path to the Windows registry");
            }
        }

    }
}