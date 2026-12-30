#nullable enable

using System;
using System.IO;

using ClientCore;
using ClientCore.Extensions;

using ClientGUI;

using DTAClient.Domain;

using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace DTAClient.DXGUI.Generic.OptionPanels;

/// <summary>Configures how much disk space is used for various client features.</summary>
class StorageOptionsPanel : XNAOptionsPanel
{
    private const int MAX_KEPT_FILES_LIMIT = 100000;
    private const int MAX_FOLDER_SIZE_LIMIT_MB = 1024 * 1024;
    private const int MAX_AGE_DAYS_LIMIT = 3650;

    public StorageOptionsPanel(WindowManager windowManager, UserINISettings iniSettings)
        : base(windowManager, iniSettings)
    {
    }

    private XNATextBox tbMaxKeptLogFiles = null!;
    private XNATextBox tbMaxLogFolderSize = null!;
    private XNATextBox tbMaxKeptSavedGames = null!;
    private XNATextBox tbMaxSavedGameFolderSize = null!;

    private XNATextBox? tbMaxGameLogAge;
    private XNATextBox? tbMaxGameLogFolderSize;

    private XNATextBox tbMaxKeptReplays = null!;
    private XNATextBox tbMaxReplayFolderSize = null!;
    private XNATextBox tbReplayKeyframeStorageLimit = null!;
    private XNALabel lblReplayUsage = null!;

    public override void Initialize()
    {
        base.Initialize();

        tbMaxKeptLogFiles = FindChild<XNATextBox>(nameof(tbMaxKeptLogFiles));
        tbMaxLogFolderSize = FindChild<XNATextBox>(nameof(tbMaxLogFolderSize));

        FindChild<XNAClientButton>("btnBrowseClientLogs").LeftClick += (_, _) => ProcessLauncher.OpenContainingFolder(
            SafePath.CombineFilePath(ProgramConstants.ClientUserFilesPath, "client.log"));

        if (GameLogManager.IsSupported)
        {
            tbMaxGameLogAge = FindChild<XNATextBox>(nameof(tbMaxGameLogAge));
            tbMaxGameLogFolderSize = FindChild<XNATextBox>(nameof(tbMaxGameLogFolderSize));
        }

        tbMaxKeptSavedGames = FindChild<XNATextBox>(nameof(tbMaxKeptSavedGames));
        tbMaxSavedGameFolderSize = FindChild<XNATextBox>(nameof(tbMaxSavedGameFolderSize));

        tbMaxKeptReplays = FindChild<XNATextBox>(nameof(tbMaxKeptReplays));
        tbMaxReplayFolderSize = FindChild<XNATextBox>(nameof(tbMaxReplayFolderSize));
        tbReplayKeyframeStorageLimit = FindChild<XNATextBox>(nameof(tbReplayKeyframeStorageLimit));
        lblReplayUsage = FindChild<XNALabel>(nameof(lblReplayUsage));

        if (!ReplayManager.IsSupported)
            DisableReplaySections();
    }

    private void DisableReplaySections()
    {
        string[] controlNames =
        [
            "lblReplaysHeader",
            "lblKeptReplays",
            nameof(tbMaxKeptReplays),
            "lblKeptReplaysSuffix",
            "lblFolderSize",
            nameof(tbMaxReplayFolderSize),
            "lblFolderSizeSuffix",
            nameof(lblReplayUsage),
            "lblKeyframesHeader",
            "lblKeyframeSize",
            nameof(tbReplayKeyframeStorageLimit),
            "lblKeyframeSizeSuffix",
        ];

        foreach (string controlName in controlNames)
            FindChild<XNAControl>(controlName).Disable();
    }

    public override void Load()
    {
        base.Load();

        tbMaxKeptLogFiles.Text = IniSettings.MaxKeptClientLogFiles.Value.ToString();
        tbMaxLogFolderSize.Text = IniSettings.MaxClientLogFolderSizeMB.Value.ToString();
        tbMaxKeptSavedGames.Text = IniSettings.MaxKeptSavedGames.Value.ToString();
        tbMaxSavedGameFolderSize.Text = IniSettings.MaxSavedGameFolderSizeMB.Value.ToString();

        if (GameLogManager.IsSupported)
        {
            tbMaxGameLogAge!.Text = IniSettings.MaxGameLogAgeDays.Value.ToString();
            tbMaxGameLogFolderSize!.Text = IniSettings.MaxGameLogFolderSizeMB.Value.ToString();
        }

        if (ReplayManager.IsSupported)
        {
            tbMaxKeptReplays.Text = IniSettings.MaxKeptReplays.Value.ToString();
            tbMaxReplayFolderSize.Text = IniSettings.MaxReplayFolderSizeMB.Value.ToString();
            tbReplayKeyframeStorageLimit.Text = IniSettings.ReplayKeyframeStorageLimitMB.Value.ToString();

            RefreshUsageLabel();
        }
    }

    public override bool Save()
    {
        bool restartRequired = base.Save();

        IniSettings.MaxKeptClientLogFiles.Value =
            ParseLimit(tbMaxKeptLogFiles.Text, IniSettings.MaxKeptClientLogFiles.Value, MAX_KEPT_FILES_LIMIT);
        IniSettings.MaxClientLogFolderSizeMB.Value =
            ParseLimit(tbMaxLogFolderSize.Text, IniSettings.MaxClientLogFolderSizeMB.Value, MAX_FOLDER_SIZE_LIMIT_MB);
        IniSettings.MaxKeptSavedGames.Value =
            ParseLimit(tbMaxKeptSavedGames.Text, IniSettings.MaxKeptSavedGames.Value, MAX_KEPT_FILES_LIMIT);
        IniSettings.MaxSavedGameFolderSizeMB.Value =
            ParseLimit(tbMaxSavedGameFolderSize.Text, IniSettings.MaxSavedGameFolderSizeMB.Value, MAX_FOLDER_SIZE_LIMIT_MB);

        if (GameLogManager.IsSupported)
        {
            IniSettings.MaxGameLogAgeDays.Value =
                ParseLimit(tbMaxGameLogAge!.Text, IniSettings.MaxGameLogAgeDays.Value, MAX_AGE_DAYS_LIMIT);
            IniSettings.MaxGameLogFolderSizeMB.Value =
                ParseLimit(tbMaxGameLogFolderSize!.Text, IniSettings.MaxGameLogFolderSizeMB.Value, MAX_FOLDER_SIZE_LIMIT_MB);
        }

        if (ReplayManager.IsSupported)
        {
            IniSettings.MaxKeptReplays.Value =
                ParseLimit(tbMaxKeptReplays.Text, IniSettings.MaxKeptReplays.Value, MAX_KEPT_FILES_LIMIT);
            IniSettings.MaxReplayFolderSizeMB.Value =
                ParseLimit(tbMaxReplayFolderSize.Text, IniSettings.MaxReplayFolderSizeMB.Value, MAX_FOLDER_SIZE_LIMIT_MB);
            IniSettings.ReplayKeyframeStorageLimitMB.Value =
                ParseLimit(tbReplayKeyframeStorageLimit.Text,
                    IniSettings.ReplayKeyframeStorageLimitMB.Value, MAX_FOLDER_SIZE_LIMIT_MB);
        }

        return restartRequired;
    }

    public override bool RefreshPanel()
    {
        bool valuesChanged = base.RefreshPanel();

        if (ReplayManager.IsSupported)
            RefreshUsageLabel();

        return valuesChanged;
    }

    private void RefreshUsageLabel()
    {
        int count = 0;
        long bytes = 0;

        try
        {
            DirectoryInfo directory = ReplayManager.GetReplayDirectory();
            if (directory.Exists)
            {
                foreach (FileInfo file in directory.EnumerateFiles(ReplayManager.SearchPattern))
                {
                    count++;
                    bytes += file.Length;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Log("StorageOptionsPanel: could not measure the replay directory: " + ex.Message);
        }

        lblReplayUsage.Text = string.Format(
            "Currently stored: {0} replays, {1:0.#} MB".L10N("Client:DTAConfig:StorageReplayUsage"),
            count, bytes / (1024.0 * 1024.0));
    }

    private static int ParseLimit(string? text, int previousValue, int maximum)
    {
        if (!int.TryParse(text?.Trim(), out int value) || value < 0)
            return previousValue;

        return Math.Min(value, maximum);
    }
}