#nullable enable

using System;
using System.IO;

using ClientCore;
using ClientCore.Extensions;

using ClientGUI;

using DTAClient.Domain;

using Microsoft.Xna.Framework;

using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace DTAClient.DXGUI.Generic.OptionPanels;

/// <summary>Configures how much disk space is used for various client features.</summary>
class StorageOptionsPanel : XNAOptionsPanel
{
    private const int TEXT_BOX_WIDTH = 70;
    private const int TEXT_BOX_HEIGHT = 21;
    private const int TEXT_BOX_X = 170;

    private const int ROW_SPACING = 30;
    private const int HEADER_SPACING = 11;
    private const int SECTION_SPACING = 12;

    private const int MAX_KEPT_FILES_LIMIT = 100000;
    private const int MAX_FOLDER_SIZE_LIMIT_MB = 1024 * 1024;
    private const int MAX_AGE_DAYS_LIMIT = 3650;

    /// <summary>Exposes the content panel, which holds everything that scrolls.</summary>
    private sealed class StorageScrollPanel : XNAScrollPanel
    {
        public StorageScrollPanel(WindowManager windowManager) : base(windowManager)
        {
        }

        public XNAPanel Content => ContentPanel;
    }

    public StorageOptionsPanel(WindowManager windowManager, UserINISettings iniSettings)
        : base(windowManager, iniSettings)
    {
    }

    private StorageScrollPanel scrollPanel = null!;

    private XNATextBox tbMaxKeptLogFiles = null!;
    private XNATextBox tbMaxLogFolderSize = null!;
    private XNATextBox tbMaxKeptSavedGames = null!;
    private XNATextBox tbMaxSavedGameFolderSize = null!;

    private XNAClientCheckBox chkSaveChatHistory = null!;
    private XNATextBox tbMaxChatHistoryAge = null!;
    private XNATextBox tbMaxChatHistoryFolderSize = null!;

    private XNATextBox? tbMaxGameLogAge;
    private XNATextBox? tbMaxGameLogFolderSize;

    private XNATextBox? tbMaxKeptReplays;
    private XNATextBox? tbMaxReplayFolderSize;
    private XNATextBox? tbReplayKeyframeStorageLimit;
    private XNALabel? lblReplayUsage;

    public override void Initialize()
    {
        base.Initialize();

        Name = "StorageOptionsPanel";

        // The sections outgrow the panel once every feature is enabled, so they scroll.
        scrollPanel = new StorageScrollPanel(WindowManager);
        scrollPanel.Name = nameof(scrollPanel);
        scrollPanel.ClientRectangle = new Rectangle(0, 0, Width, Height);
        scrollPanel.DrawBorders = false;
        scrollPanel.AllowScroll = (false, true);
        // Arrow keys belong to the text boxes.
        scrollPanel.AllowKeyboardInput = false;
        scrollPanel.ScrollStep = ROW_SPACING;
        AddChild(scrollPanel);

        int nextSectionY = InitializeClientLogSection(14);
        nextSectionY = InitializeChatHistorySection(nextSectionY);

        if (GameLogManager.IsSupported)
            nextSectionY = InitializeGameLogSection(nextSectionY);

        nextSectionY = InitializeSavedGameSection(nextSectionY);

        if (ReplayManager.IsSupported)
            nextSectionY = InitializeReplaySections(nextSectionY);

        // A spacer so the last row does not sit flush against the bottom edge when scrolled down.
        var bottomMargin = new XNAPanel(WindowManager);
        bottomMargin.Name = nameof(bottomMargin);
        bottomMargin.DrawBorders = false;
        bottomMargin.ClientRectangle = new Rectangle(0, nextSectionY, 1, 1);
        AddContent(bottomMargin);
    }

    private void AddContent(params XNAControl[] controls)
    {
        foreach (XNAControl control in controls)
            scrollPanel.Content.AddChild(control);
    }

    private int InitializeClientLogSection(int y)
    {
        var lblLogsHeader = new XNALabel(WindowManager);
        lblLogsHeader.Name = nameof(lblLogsHeader);
        lblLogsHeader.FontIndex = 1;
        lblLogsHeader.ClientRectangle = new Rectangle(12, y, 0, 0);
        lblLogsHeader.Text = "Client Logs".L10N("Client:DTAConfig:StorageLogsHeader");

        var lblKeptLogFiles = new XNALabel(WindowManager);
        lblKeptLogFiles.Name = nameof(lblKeptLogFiles);
        lblKeptLogFiles.Text = "Keep at most:".L10N("Client:DTAConfig:StorageKeepAtMost");
        lblKeptLogFiles.ClientRectangle = new Rectangle(12, lblLogsHeader.Bottom + HEADER_SPACING, 0, 0);

        tbMaxKeptLogFiles = new XNATextBox(WindowManager);
        tbMaxKeptLogFiles.Name = nameof(tbMaxKeptLogFiles);
        tbMaxKeptLogFiles.MaximumTextLength = 6;
        tbMaxKeptLogFiles.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblKeptLogFiles.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);

        var lblKeptLogFilesSuffix = new XNALabel(WindowManager);
        lblKeptLogFilesSuffix.Name = nameof(lblKeptLogFilesSuffix);
        lblKeptLogFilesSuffix.Text = "old log files  (0 = no limit)".L10N("Client:DTAConfig:StorageKeepLogsAtMostSuffix");
        lblKeptLogFilesSuffix.ClientRectangle = new Rectangle(
            tbMaxKeptLogFiles.Right + 8, lblKeptLogFiles.Y, 0, 0);

        var lblLogFolderSize = new XNALabel(WindowManager);
        lblLogFolderSize.Name = nameof(lblLogFolderSize);
        lblLogFolderSize.Text = "Maximum size:".L10N("Client:DTAConfig:StorageMaxSize");
        lblLogFolderSize.ClientRectangle = new Rectangle(12, lblKeptLogFiles.Y + ROW_SPACING, 0, 0);

        tbMaxLogFolderSize = new XNATextBox(WindowManager);
        tbMaxLogFolderSize.Name = nameof(tbMaxLogFolderSize);
        tbMaxLogFolderSize.MaximumTextLength = 7;
        tbMaxLogFolderSize.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblLogFolderSize.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);

        var lblLogFolderSizeSuffix = new XNALabel(WindowManager);
        lblLogFolderSizeSuffix.Name = nameof(lblLogFolderSizeSuffix);
        lblLogFolderSizeSuffix.Text = "MB  (0 = no limit)".L10N("Client:DTAConfig:StorageMaxSizeSuffix");
        lblLogFolderSizeSuffix.ClientRectangle = new Rectangle(
            tbMaxLogFolderSize.Right + 8, lblLogFolderSize.Y, 0, 0);

        var btnBrowseClientLogs = new XNAClientButton(WindowManager);
        btnBrowseClientLogs.Name = nameof(btnBrowseClientLogs);
        btnBrowseClientLogs.ClientRectangle = new Rectangle(
            12, tbMaxLogFolderSize.Bottom + 8, UIDesignConstants.BUTTON_WIDTH_160, UIDesignConstants.BUTTON_HEIGHT);
        btnBrowseClientLogs.Text = "Browse Client Logs".L10N("Client:DTAConfig:StorageBrowseClientLogs");
        btnBrowseClientLogs.LeftClick += (_, _) => ProcessLauncher.OpenContainingFolder(
            SafePath.CombineFilePath(ProgramConstants.ClientUserFilesPath, "client.log"));

        AddContent(lblLogsHeader, lblKeptLogFiles, tbMaxKeptLogFiles, lblKeptLogFilesSuffix,
            lblLogFolderSize, tbMaxLogFolderSize, lblLogFolderSizeSuffix, btnBrowseClientLogs);

        return btnBrowseClientLogs.Bottom + SECTION_SPACING;
    }

    private int InitializeChatHistorySection(int y)
    {
        var lblChatHistoryHeader = new XNALabel(WindowManager);
        lblChatHistoryHeader.Name = nameof(lblChatHistoryHeader);
        lblChatHistoryHeader.FontIndex = 1;
        lblChatHistoryHeader.ClientRectangle = new Rectangle(12, y, 0, 0);
        lblChatHistoryHeader.Text = "Chat History".L10N("Client:DTAConfig:StorageChatHistoryHeader");

        chkSaveChatHistory = new XNAClientCheckBox(WindowManager);
        chkSaveChatHistory.Name = nameof(chkSaveChatHistory);
        chkSaveChatHistory.ClientRectangle = new Rectangle(12, lblChatHistoryHeader.Bottom + HEADER_SPACING, 0, 0);
        chkSaveChatHistory.Text = "Save CnCNet chat and private messages".L10N("Client:DTAConfig:StorageSaveChatHistory");

        var lblChatHistoryAge = new XNALabel(WindowManager);
        lblChatHistoryAge.Name = nameof(lblChatHistoryAge);
        lblChatHistoryAge.Text = "Delete after:".L10N("Client:DTAConfig:StorageDeleteAfter");
        lblChatHistoryAge.ClientRectangle = new Rectangle(12, chkSaveChatHistory.Y + ROW_SPACING, 0, 0);

        tbMaxChatHistoryAge = new XNATextBox(WindowManager);
        tbMaxChatHistoryAge.Name = nameof(tbMaxChatHistoryAge);
        tbMaxChatHistoryAge.MaximumTextLength = 4;
        tbMaxChatHistoryAge.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblChatHistoryAge.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);

        var lblChatHistoryAgeSuffix = new XNALabel(WindowManager);
        lblChatHistoryAgeSuffix.Name = nameof(lblChatHistoryAgeSuffix);
        lblChatHistoryAgeSuffix.Text = "days  (0 = never)".L10N("Client:DTAConfig:StorageDeleteAfterDaysSuffix");
        lblChatHistoryAgeSuffix.ClientRectangle = new Rectangle(
            tbMaxChatHistoryAge.Right + 8, lblChatHistoryAge.Y, 0, 0);

        var lblChatHistoryFolderSize = new XNALabel(WindowManager);
        lblChatHistoryFolderSize.Name = nameof(lblChatHistoryFolderSize);
        lblChatHistoryFolderSize.Text = "Maximum size:".L10N("Client:DTAConfig:StorageMaxSize");
        lblChatHistoryFolderSize.ClientRectangle = new Rectangle(12, lblChatHistoryAge.Y + ROW_SPACING, 0, 0);

        tbMaxChatHistoryFolderSize = new XNATextBox(WindowManager);
        tbMaxChatHistoryFolderSize.Name = nameof(tbMaxChatHistoryFolderSize);
        tbMaxChatHistoryFolderSize.MaximumTextLength = 7;
        tbMaxChatHistoryFolderSize.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblChatHistoryFolderSize.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);

        var lblChatHistoryFolderSizeSuffix = new XNALabel(WindowManager);
        lblChatHistoryFolderSizeSuffix.Name = nameof(lblChatHistoryFolderSizeSuffix);
        lblChatHistoryFolderSizeSuffix.Text = "MB  (0 = no limit)".L10N("Client:DTAConfig:StorageMaxSizeSuffix");
        lblChatHistoryFolderSizeSuffix.ClientRectangle = new Rectangle(
            tbMaxChatHistoryFolderSize.Right + 8, lblChatHistoryFolderSize.Y, 0, 0);

        var btnBrowseChatHistory = new XNAClientButton(WindowManager);
        btnBrowseChatHistory.Name = nameof(btnBrowseChatHistory);
        btnBrowseChatHistory.ClientRectangle = new Rectangle(
            12, tbMaxChatHistoryFolderSize.Bottom + 8, UIDesignConstants.BUTTON_WIDTH_160, UIDesignConstants.BUTTON_HEIGHT);
        btnBrowseChatHistory.Text = "Browse Chat History".L10N("Client:DTAConfig:StorageBrowseChatHistory");
        btnBrowseChatHistory.LeftClick += (_, _) => BrowseChatHistory();

        AddContent(lblChatHistoryHeader, chkSaveChatHistory, lblChatHistoryAge, tbMaxChatHistoryAge, lblChatHistoryAgeSuffix,
            lblChatHistoryFolderSize, tbMaxChatHistoryFolderSize, lblChatHistoryFolderSizeSuffix, btnBrowseChatHistory);

        return btnBrowseChatHistory.Bottom + SECTION_SPACING;
    }

    private static void BrowseChatHistory()
    {
        try
        {
            Directory.CreateDirectory(ChatLogger.ChatHistoryDirectory);
            ProcessLauncher.OpenFolder(ChatLogger.ChatHistoryDirectory);
        }
        catch (Exception ex)
        {
            Logger.Log("StorageOptionsPanel: could not open the chat history folder: " + ex.Message);
        }
    }

    private int InitializeGameLogSection(int y)
    {
        var lblGameLogsHeader = new XNALabel(WindowManager);
        lblGameLogsHeader.Name = nameof(lblGameLogsHeader);
        lblGameLogsHeader.FontIndex = 1;
        lblGameLogsHeader.ClientRectangle = new Rectangle(12, y, 0, 0);
        lblGameLogsHeader.Text = "Game Logs".L10N("Client:DTAConfig:StorageGameLogsHeader");

        var lblGameLogAge = new XNALabel(WindowManager);
        lblGameLogAge.Name = nameof(lblGameLogAge);
        lblGameLogAge.Text = "Delete after:".L10N("Client:DTAConfig:StorageDeleteAfter");
        lblGameLogAge.ClientRectangle = new Rectangle(12, lblGameLogsHeader.Bottom + HEADER_SPACING, 0, 0);

        var tbMaxGameLogAge = new XNATextBox(WindowManager);
        tbMaxGameLogAge.Name = nameof(tbMaxGameLogAge);
        tbMaxGameLogAge.MaximumTextLength = 4;
        tbMaxGameLogAge.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblGameLogAge.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);
        this.tbMaxGameLogAge = tbMaxGameLogAge;

        var lblGameLogAgeSuffix = new XNALabel(WindowManager);
        lblGameLogAgeSuffix.Name = nameof(lblGameLogAgeSuffix);
        lblGameLogAgeSuffix.Text = "days  (0 = never)".L10N("Client:DTAConfig:StorageDeleteAfterDaysSuffix");
        lblGameLogAgeSuffix.ClientRectangle = new Rectangle(
            tbMaxGameLogAge.Right + 8, lblGameLogAge.Y, 0, 0);

        var lblGameLogFolderSize = new XNALabel(WindowManager);
        lblGameLogFolderSize.Name = nameof(lblGameLogFolderSize);
        lblGameLogFolderSize.Text = "Maximum size:".L10N("Client:DTAConfig:StorageMaxSize");
        lblGameLogFolderSize.ClientRectangle = new Rectangle(12, lblGameLogAge.Y + ROW_SPACING, 0, 0);

        var tbMaxGameLogFolderSize = new XNATextBox(WindowManager);
        tbMaxGameLogFolderSize.Name = nameof(tbMaxGameLogFolderSize);
        tbMaxGameLogFolderSize.MaximumTextLength = 7;
        tbMaxGameLogFolderSize.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblGameLogFolderSize.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);
        this.tbMaxGameLogFolderSize = tbMaxGameLogFolderSize;

        var lblGameLogFolderSizeSuffix = new XNALabel(WindowManager);
        lblGameLogFolderSizeSuffix.Name = nameof(lblGameLogFolderSizeSuffix);
        lblGameLogFolderSizeSuffix.Text = "MB  (0 = no limit)".L10N("Client:DTAConfig:StorageMaxSizeSuffix");
        lblGameLogFolderSizeSuffix.ClientRectangle = new Rectangle(
            tbMaxGameLogFolderSize.Right + 8, lblGameLogFolderSize.Y, 0, 0);

        var lblGameLogRetentionHint = new XNALabel(WindowManager);
        lblGameLogRetentionHint.Name = nameof(lblGameLogRetentionHint);
        lblGameLogRetentionHint.ClientRectangle = new Rectangle(12, lblGameLogFolderSize.Y + ROW_SPACING, 0, 0);
        lblGameLogRetentionHint.Text = ("Cleans up the debug folder, including game logs, crash reports, and sync files.").L10N("Client:DTAConfig:StorageGameLogRetentionHint");

        AddContent(lblGameLogsHeader, lblGameLogAge, tbMaxGameLogAge, lblGameLogAgeSuffix,
            lblGameLogFolderSize, tbMaxGameLogFolderSize, lblGameLogFolderSizeSuffix, lblGameLogRetentionHint);

        return lblGameLogRetentionHint.Bottom + SECTION_SPACING;
    }

    private int InitializeSavedGameSection(int y)
    {
        var lblSavedGamesHeader = new XNALabel(WindowManager);
        lblSavedGamesHeader.Name = nameof(lblSavedGamesHeader);
        lblSavedGamesHeader.FontIndex = 1;
        lblSavedGamesHeader.ClientRectangle = new Rectangle(12, y, 0, 0);
        lblSavedGamesHeader.Text = "Single-Player Saved Games".L10N("Client:DTAConfig:StorageSavedGamesHeader");

        var lblKeptSavedGames = new XNALabel(WindowManager);
        lblKeptSavedGames.Name = nameof(lblKeptSavedGames);
        lblKeptSavedGames.Text = "Keep at most:".L10N("Client:DTAConfig:StorageKeepAtMost");
        lblKeptSavedGames.ClientRectangle = new Rectangle(12, lblSavedGamesHeader.Bottom + HEADER_SPACING, 0, 0);

        tbMaxKeptSavedGames = new XNATextBox(WindowManager);
        tbMaxKeptSavedGames.Name = nameof(tbMaxKeptSavedGames);
        tbMaxKeptSavedGames.MaximumTextLength = 6;
        tbMaxKeptSavedGames.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblKeptSavedGames.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);

        var lblKeptSavedGamesSuffix = new XNALabel(WindowManager);
        lblKeptSavedGamesSuffix.Name = nameof(lblKeptSavedGamesSuffix);
        lblKeptSavedGamesSuffix.Text = "saved games  (0 = no limit)".L10N("Client:DTAConfig:StorageKeepSavedGamesAtMostSuffix");
        lblKeptSavedGamesSuffix.ClientRectangle = new Rectangle(
            tbMaxKeptSavedGames.Right + 8, lblKeptSavedGames.Y, 0, 0);

        var lblSavedGameFolderSize = new XNALabel(WindowManager);
        lblSavedGameFolderSize.Name = nameof(lblSavedGameFolderSize);
        lblSavedGameFolderSize.Text = "Maximum size:".L10N("Client:DTAConfig:StorageMaxSize");
        lblSavedGameFolderSize.ClientRectangle = new Rectangle(12, lblKeptSavedGames.Y + ROW_SPACING, 0, 0);

        tbMaxSavedGameFolderSize = new XNATextBox(WindowManager);
        tbMaxSavedGameFolderSize.Name = nameof(tbMaxSavedGameFolderSize);
        tbMaxSavedGameFolderSize.MaximumTextLength = 7;
        tbMaxSavedGameFolderSize.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblSavedGameFolderSize.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);

        var lblSavedGameFolderSizeSuffix = new XNALabel(WindowManager);
        lblSavedGameFolderSizeSuffix.Name = nameof(lblSavedGameFolderSizeSuffix);
        lblSavedGameFolderSizeSuffix.Text = "MB  (0 = no limit)".L10N("Client:DTAConfig:StorageMaxSizeSuffix");
        lblSavedGameFolderSizeSuffix.ClientRectangle = new Rectangle(
            tbMaxSavedGameFolderSize.Right + 8, lblSavedGameFolderSize.Y, 0, 0);

        var lblSavedGameRetentionHint = new XNALabel(WindowManager);
        lblSavedGameRetentionHint.Name = nameof(lblSavedGameRetentionHint);
        lblSavedGameRetentionHint.ClientRectangle = new Rectangle(12, lblSavedGameFolderSize.Y + ROW_SPACING, 0, 0);
        lblSavedGameRetentionHint.Text = "When limits are reached, the oldest saves are permanently deleted and cannot be recovered.".L10N("Client:DTAConfig:StorageSavedGameRetentionHint");

        AddContent(lblSavedGamesHeader, lblKeptSavedGames, tbMaxKeptSavedGames, lblKeptSavedGamesSuffix,
            lblSavedGameFolderSize, tbMaxSavedGameFolderSize, lblSavedGameFolderSizeSuffix, lblSavedGameRetentionHint);

        return lblSavedGameRetentionHint.Bottom + SECTION_SPACING;
    }

    private int InitializeReplaySections(int y)
    {
        var lblReplaysHeader = new XNALabel(WindowManager);
        lblReplaysHeader.Name = nameof(lblReplaysHeader);
        lblReplaysHeader.FontIndex = 1;
        lblReplaysHeader.ClientRectangle = new Rectangle(12, y, 0, 0);
        lblReplaysHeader.Text = "Replays".L10N("Client:DTAConfig:StorageReplaysHeader");

        var lblKeptReplays = new XNALabel(WindowManager);
        lblKeptReplays.Name = nameof(lblKeptReplays);
        lblKeptReplays.Text = "Keep at most:".L10N("Client:DTAConfig:StorageKeepAtMost");
        lblKeptReplays.ClientRectangle = new Rectangle(12, lblReplaysHeader.Bottom + HEADER_SPACING, 0, 0);

        var tbMaxKeptReplays = new XNATextBox(WindowManager);
        tbMaxKeptReplays.Name = nameof(tbMaxKeptReplays);
        tbMaxKeptReplays.MaximumTextLength = 6;
        tbMaxKeptReplays.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblKeptReplays.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);
        this.tbMaxKeptReplays = tbMaxKeptReplays;

        var lblKeptReplaysSuffix = new XNALabel(WindowManager);
        lblKeptReplaysSuffix.Name = nameof(lblKeptReplaysSuffix);
        lblKeptReplaysSuffix.Text = "replays  (0 = no limit)".L10N("Client:DTAConfig:StorageKeepAtMostSuffix");
        lblKeptReplaysSuffix.ClientRectangle = new Rectangle(
            tbMaxKeptReplays.Right + 8, lblKeptReplays.Y, 0, 0);

        var lblFolderSize = new XNALabel(WindowManager);
        lblFolderSize.Name = nameof(lblFolderSize);
        lblFolderSize.Text = "Maximum size:".L10N("Client:DTAConfig:StorageMaxSize");
        lblFolderSize.ClientRectangle = new Rectangle(12, lblKeptReplays.Y + ROW_SPACING, 0, 0);

        var tbMaxReplayFolderSize = new XNATextBox(WindowManager);
        tbMaxReplayFolderSize.Name = nameof(tbMaxReplayFolderSize);
        tbMaxReplayFolderSize.MaximumTextLength = 7;
        tbMaxReplayFolderSize.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblFolderSize.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);
        this.tbMaxReplayFolderSize = tbMaxReplayFolderSize;

        var lblFolderSizeSuffix = new XNALabel(WindowManager);
        lblFolderSizeSuffix.Name = nameof(lblFolderSizeSuffix);
        lblFolderSizeSuffix.Text = "MB  (0 = no limit)".L10N("Client:DTAConfig:StorageMaxSizeSuffix");
        lblFolderSizeSuffix.ClientRectangle = new Rectangle(
            tbMaxReplayFolderSize.Right + 8, lblFolderSize.Y, 0, 0);

        var lblReplayUsage = new XNALabel(WindowManager);
        lblReplayUsage.Name = nameof(lblReplayUsage);
        lblReplayUsage.ClientRectangle = new Rectangle(12, lblFolderSize.Y + ROW_SPACING + 6, 0, 0);
        this.lblReplayUsage = lblReplayUsage;

        var lblKeyframesHeader = new XNALabel(WindowManager);
        lblKeyframesHeader.Name = nameof(lblKeyframesHeader);
        lblKeyframesHeader.FontIndex = 1;
        lblKeyframesHeader.ClientRectangle = new Rectangle(12, lblReplayUsage.Y + ROW_SPACING, 0, 0);
        lblKeyframesHeader.Text = "Playback keyframes".L10N("Client:DTAConfig:StorageKeyframesHeader");

        var lblKeyframeSize = new XNALabel(WindowManager);
        lblKeyframeSize.Name = nameof(lblKeyframeSize);
        lblKeyframeSize.Text = "Maximum size:".L10N("Client:DTAConfig:StorageKeyframeMaxSize");
        lblKeyframeSize.ClientRectangle = new Rectangle(12, lblKeyframesHeader.Bottom + HEADER_SPACING, 0, 0);

        var tbReplayKeyframeStorageLimit = new XNATextBox(WindowManager);
        tbReplayKeyframeStorageLimit.Name = nameof(tbReplayKeyframeStorageLimit);
        tbReplayKeyframeStorageLimit.MaximumTextLength = 7;
        tbReplayKeyframeStorageLimit.ClientRectangle = new Rectangle(
            TEXT_BOX_X, lblKeyframeSize.Y - 4, TEXT_BOX_WIDTH, TEXT_BOX_HEIGHT);
        this.tbReplayKeyframeStorageLimit = tbReplayKeyframeStorageLimit;

        var lblKeyframeSizeSuffix = new XNALabel(WindowManager);
        lblKeyframeSizeSuffix.Name = nameof(lblKeyframeSizeSuffix);
        lblKeyframeSizeSuffix.Text = "MB  (0 = no limit)".L10N("Client:DTAConfig:StorageKeyframeMaxSizeSuffix");
        lblKeyframeSizeSuffix.ClientRectangle = new Rectangle(
            tbReplayKeyframeStorageLimit.Right + 8, lblKeyframeSize.Y, 0, 0);

        AddContent(lblReplaysHeader, lblKeptReplays, tbMaxKeptReplays, lblKeptReplaysSuffix,
            lblFolderSize, tbMaxReplayFolderSize, lblFolderSizeSuffix, lblReplayUsage,
            lblKeyframesHeader, lblKeyframeSize, tbReplayKeyframeStorageLimit, lblKeyframeSizeSuffix);

        return tbReplayKeyframeStorageLimit.Bottom + SECTION_SPACING;
    }

    public override void Load()
    {
        base.Load();

        tbMaxKeptLogFiles.Text = IniSettings.MaxKeptClientLogFiles.Value.ToString();
        tbMaxLogFolderSize.Text = IniSettings.MaxClientLogFolderSizeMB.Value.ToString();
        tbMaxKeptSavedGames.Text = IniSettings.MaxKeptSavedGames.Value.ToString();
        chkSaveChatHistory.Checked = IniSettings.SaveChatHistory;
        tbMaxChatHistoryAge.Text = IniSettings.MaxChatHistoryAgeDays.Value.ToString();
        tbMaxChatHistoryFolderSize.Text = IniSettings.MaxChatHistoryFolderSizeMB.Value.ToString();
        tbMaxSavedGameFolderSize.Text = IniSettings.MaxSavedGameFolderSizeMB.Value.ToString();

        if (GameLogManager.IsSupported)
        {
            tbMaxGameLogAge!.Text = IniSettings.MaxGameLogAgeDays.Value.ToString();
            tbMaxGameLogFolderSize!.Text = IniSettings.MaxGameLogFolderSizeMB.Value.ToString();
        }

        if (ReplayManager.IsSupported)
        {
            tbMaxKeptReplays!.Text = IniSettings.MaxKeptReplays.Value.ToString();
            tbMaxReplayFolderSize!.Text = IniSettings.MaxReplayFolderSizeMB.Value.ToString();
            tbReplayKeyframeStorageLimit!.Text = IniSettings.ReplayKeyframeStorageLimitMB.Value.ToString();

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
        IniSettings.SaveChatHistory.Value = chkSaveChatHistory.Checked;
        IniSettings.MaxChatHistoryAgeDays.Value =
            ParseLimit(tbMaxChatHistoryAge.Text, IniSettings.MaxChatHistoryAgeDays.Value, MAX_AGE_DAYS_LIMIT);
        IniSettings.MaxChatHistoryFolderSizeMB.Value =
            ParseLimit(tbMaxChatHistoryFolderSize.Text, IniSettings.MaxChatHistoryFolderSizeMB.Value, MAX_FOLDER_SIZE_LIMIT_MB);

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
                ParseLimit(tbMaxKeptReplays!.Text, IniSettings.MaxKeptReplays.Value, MAX_KEPT_FILES_LIMIT);
            IniSettings.MaxReplayFolderSizeMB.Value =
                ParseLimit(tbMaxReplayFolderSize!.Text, IniSettings.MaxReplayFolderSizeMB.Value, MAX_FOLDER_SIZE_LIMIT_MB);
            IniSettings.ReplayKeyframeStorageLimitMB.Value =
                ParseLimit(tbReplayKeyframeStorageLimit!.Text,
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

        lblReplayUsage!.Text = string.Format(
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