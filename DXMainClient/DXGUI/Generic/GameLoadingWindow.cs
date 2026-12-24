using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using ClientCore;
using ClientCore.Extensions;
using ClientCore.Launch;

using ClientGUI;

using DTAClient.Domain;
using DTAClient.DXGUI.Campaign;
using DTAClient.DXGUI.Generic.LoadGamePanels;

using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace DTAClient.DXGUI.Generic
{
    /// <summary>
    /// A window for loading saved singleplayer games and replays.
    /// </summary>
    public class GameLoadingWindow : INItializableWindow
    {
        private const string SAVED_GAMES_DIRECTORY = "Saved Games";

        private const int SAVED_GAMES_TAB_INDEX = 0;
        private const int REPLAYS_TAB_INDEX = 1;

        public GameLoadingWindow(WindowManager windowManager, DiscordHandler discordHandler, CampaignTagSelector campaignTagSelector) : base(windowManager)
        {
            this.discordHandler = discordHandler;
            this.campaignTagSelector = campaignTagSelector;
        }

        private DiscordHandler discordHandler;
        private CampaignTagSelector campaignTagSelector;

        private XNAMultiColumnListBox lbSaveGameList;
        private XNAContextMenu saveGameContextMenu;
        private XNAClientButton btnLaunch;
        private XNAClientButton btnDelete;
        private XNAClientButton btnOpenFolder;
        private XNAClientButton btnCancel;

        private XNAClientTabControl tabControl;
        private ReplaysPanel replaysPanel;

        private List<SavedGame> savedGames = new List<SavedGame>();
        private bool initialized;

        private bool IsReplayTabSelected => tabControl != null && tabControl.SelectedTabIndex == REPLAYS_TAB_INDEX;

        public override void Initialize()
        {
            Name = "GameLoadingWindow";
            BackgroundTexture = AssetLoader.LoadTexture("loadmissionbg.png");
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

            base.Initialize();

            lbSaveGameList = FindChild<XNAMultiColumnListBox>(nameof(lbSaveGameList));
            lbSaveGameList.SelectedIndexChanged += ListBox_SelectedIndexChanged;
            lbSaveGameList.RightClick += LbSaveGameList_RightClick;
            lbSaveGameList.AllowKeyboardInput = true;

            btnLaunch = FindChild<XNAClientButton>(nameof(btnLaunch));
            btnLaunch.LeftClick += BtnLaunch_LeftClick;

            btnDelete = FindChild<XNAClientButton>(nameof(btnDelete));
            btnDelete.LeftClick += BtnDelete_LeftClick;

            btnOpenFolder = FindChild<XNAClientButton>(nameof(btnOpenFolder));
            btnOpenFolder.LeftClick += BtnOpenFolder_LeftClick;

            btnCancel = FindChild<XNAClientButton>(nameof(btnCancel));
            btnCancel.LeftClick += BtnCancel_LeftClick;

            saveGameContextMenu = new XNAContextMenu(WindowManager);
            saveGameContextMenu.Name = nameof(saveGameContextMenu);
            saveGameContextMenu.Width = 160;
            saveGameContextMenu.AddItem("Show in folder".L10N("Client:Main:SavedGameShowInFolder"),
                selectAction: OpenSavedGamesFolder);

            AddChild(saveGameContextMenu);
            ReadINIForControl(saveGameContextMenu);

            InitializeReplayControls();

            initialized = true;

            ListSaves();
            UpdateButtonStates();
        }

        protected override void SetUpChildControl(XNAControl child)
        {
            switch (child.Name)
            {
                case nameof(tabControl):
                    var tabs = (XNAClientTabControl)child;
                    tabs.FontIndex = 1;
                    tabs.AddTab("Saved Games".L10N("Client:Main:TabSavedGames"), UIDesignConstants.BUTTON_WIDTH_133);
                    tabs.AddTab("Replays".L10N("Client:Main:TabReplays"), UIDesignConstants.BUTTON_WIDTH_133);
                    break;
                case nameof(lbSaveGameList):
                    var saveGameList = (XNAMultiColumnListBox)child;
                    saveGameList.AddColumn("SAVED GAME NAME".L10N("Client:Main:SavedGameNameColumnHeader"), ReplayManager.IsSupported ? 462 : 360);
                    saveGameList.AddColumn("DATE / TIME".L10N("Client:Main:SavedGameDateTimeColumnHeader"), 214);
                    break;
                case ReplaysPanel.REPLAY_LIST_NAME:
                    ReplaysPanel.AddReplayListColumns((XNAMultiColumnListBox)child);
                    break;
            }
        }

        private void InitializeReplayControls()
        {
            if (!ReplayManager.IsSupported)
            {
                FindChild<XNAClientTabControl>(nameof(tabControl), optional: true)?.Disable();
                FindChild<ReplaysPanel>(nameof(ReplaysPanel), optional: true)?.Disable();

                return;
            }

            tabControl = FindChild<XNAClientTabControl>(nameof(tabControl));
            tabControl.SelectedTabIndex = SAVED_GAMES_TAB_INDEX;
            tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;

            replaysPanel = FindChild<ReplaysPanel>(nameof(ReplaysPanel));
            replaysPanel.Disable();
            replaysPanel.SelectionChanged += (_, _) => UpdateButtonStates();
            replaysPanel.LaunchRequested += (_, _) => Disable();

            ReadINIForControl(FindChild<XNAContextMenu>("replayContextMenu"));
        }

        protected override void OnEnabledChanged(object sender, EventArgs args)
        {
            base.OnEnabledChanged(sender, args);

            if (Enabled && initialized)
                RefreshSelectedTab();
        }

        private void TabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (IsReplayTabSelected)
            {
                lbSaveGameList.Disable();
                replaysPanel.Enable();
            }
            else
            {
                replaysPanel.Disable();
                lbSaveGameList.Enable();
            }

            RefreshSelectedTab();
        }

        private void RefreshSelectedTab()
        {
            if (IsReplayTabSelected)
                replaysPanel.Refresh();
            else
                ListSaves();

            UpdateButtonStates();
        }

        private void UpdateButtonStates()
        {
            if (!initialized)
                return;

            if (IsReplayTabSelected)
            {
                btnLaunch.Text = replaysPanel.LaunchButtonText;
                btnLaunch.AllowClick = replaysPanel.CanLaunch;
                btnDelete.AllowClick = replaysPanel.CanDelete;
                return;
            }

            btnLaunch.Text = "Load".L10N("Client:Main:ButtonLoad");
            btnLaunch.AllowClick = lbSaveGameList.SelectedIndex > -1;
            btnDelete.AllowClick = lbSaveGameList.SelectedIndex > -1;
        }

        private void ListBox_SelectedIndexChanged(object sender, EventArgs e) => UpdateButtonStates();

        public void Open()
        {
            Enable();
        }

        /// <summary>
        /// Opens the window on the Replays tab with the given replay selected.
        /// </summary>
        /// <param name="fileName">The replay's file name in the replay directory.</param>
        public void OpenReplay(string fileName)
        {
            if (replaysPanel == null)
                return;

            replaysPanel.SelectOnNextRefresh(fileName);

            // Switching tabs refreshes the list, which selects the replay.
            if (!IsReplayTabSelected)
                tabControl.SelectedTabIndex = REPLAYS_TAB_INDEX;
            else if (Enabled)
                RefreshSelectedTab();

            Enable();
        }

        private void BtnOpenFolder_LeftClick(object sender, EventArgs e)
        {
            if (IsReplayTabSelected)
                replaysPanel.OpenFolder();
            else
                OpenSavedGamesFolder();
        }

        private void LbSaveGameList_RightClick(object sender, EventArgs e)
        {
            if (lbSaveGameList.HoveredIndex < 0 || lbSaveGameList.HoveredIndex >= lbSaveGameList.ItemCount)
                return;

            lbSaveGameList.SelectedIndex = lbSaveGameList.HoveredIndex;
            saveGameContextMenu.Open(GetCursorPoint());
        }

        /// <summary>
        /// Opens the saved games directory, selecting the selected saved game where the file manager supports it.
        /// </summary>
        private void OpenSavedGamesFolder()
        {
            if (lbSaveGameList.SelectedIndex > -1)
            {
                ProcessLauncher.OpenContainingFolder(SafePath.CombineFilePath(ProgramConstants.GamePath,
                    SAVED_GAMES_DIRECTORY, savedGames[lbSaveGameList.SelectedIndex].FileName));
                return;
            }

            try
            {
                DirectoryInfo directory = SafePath.GetDirectory(ProgramConstants.GamePath, SAVED_GAMES_DIRECTORY);
                if (!directory.Exists)
                    directory.Create();

                ProcessLauncher.OpenFolder(directory.FullName);
            }
            catch (Exception ex)
            {
                Logger.Log("Could not open the saved games directory: " + ex.Message);
            }
        }

        private void BtnCancel_LeftClick(object sender, EventArgs e)
        {
            Disable();
        }

        private void BtnLaunch_LeftClick(object sender, EventArgs e)
        {
            if (IsReplayTabSelected)
            {
                replaysPanel.Launch();
                return;
            }

            SavedGame sg = savedGames[lbSaveGameList.SelectedIndex];
            Logger.Log("Loading saved game " + sg.FileName);

            Mission mission = campaignTagSelector.UniqueIDToMissions.GetValueOrDefault(sg.CustomMissionID, null);

            CustomMissionHelper.DeleteSupplementalMissionFiles();

            if (mission != null)
                CustomMissionHelper.CopySupplementalMissionFiles(mission);

            IniFile gameOptionsIni = new IniFile(SafePath.CombineFilePath(ProgramConstants.GetBaseResourcePath(),
                ClientConfiguration.GAME_OPTIONS));

            var request = new SavedMissionLaunchRequest
            {
                SaveGameName = sg.FileName,
                SidebarHack = ClientConfiguration.Instance.SidebarHack,
                CustomLoadScreen = LoadingScreenController.GetLoadScreenName("g"),
                GameSpeed = UserINISettings.Instance.GameSpeed,
                CustomMissionID = mission != null ? sg.CustomMissionID : null,
                MissionSection = mission != null ? CampaignSelector.GetMissionSection(mission) : null,
                OptionLayers = [CampaignSelector.GetCampaignForcedOptionLayer(gameOptionsIni)],
            };

            discordHandler.UpdatePresence(sg.GUIName, true);

            Disable();

            LaunchResult result = GameSessionManager.Launcher.Launch(request);

            if (result.Succeeded)
            {
                result.Session.WhenEnded(_ => GameProcessExited_Callback());
            }
            else
            {
                LaunchErrorMessage.Show(WindowManager, result);

                // A game that didn't start is cleaned up as if it had exited.
                GameProcessExited_Callback();
            }
        }

        private void BtnDelete_LeftClick(object sender, EventArgs e)
        {
            if (IsReplayTabSelected)
            {
                replaysPanel.Delete();
                return;
            }

            SavedGame sg = savedGames[lbSaveGameList.SelectedIndex];
            var msgBox = new XNAMessageBox(WindowManager, "Delete Confirmation".L10N("Client:Main:DeleteConfirmationTitle"),
                string.Format(("The following saved game will be deleted permanently:\n\n" +
                    "Filename: {0}\n" +
                    "Saved game name: {1}\n" +
                    "Date and time: {2}\n\n" +
                    "Are you sure you want to proceed?").L10N("Client:Main:DeleteConfirmationText"),
                    sg.FileName, Renderer.GetSafeString(sg.GUIName, lbSaveGameList.FontIndex), sg.LastModified.ToString()),
                XNAMessageBoxButtons.YesNo);
            msgBox.Show();
            msgBox.YesClickedAction = DeleteMsgBox_YesClicked;
        }

        private void DeleteMsgBox_YesClicked(XNAMessageBox obj)
        {
            SavedGame sg = savedGames[lbSaveGameList.SelectedIndex];

            Logger.Log("Deleting saved game " + sg.FileName);
            SafePath.DeleteFileIfExists(ProgramConstants.GamePath, SAVED_GAMES_DIRECTORY, sg.FileName);
            ListSaves();
        }

        private void GameProcessExited_Callback()
        {
            WindowManager.AddCallback(new Action(GameProcessExited), null);
        }

        protected virtual void GameProcessExited()
        {
            CustomMissionHelper.DeleteSupplementalMissionFiles();

            discordHandler.UpdatePresence();
        }

        public void ListSaves()
        {
            savedGames.Clear();
            lbSaveGameList.ClearItems();
            lbSaveGameList.SelectedIndex = -1;

            DirectoryInfo savedGamesDirectoryInfo = SafePath.GetDirectory(ProgramConstants.GamePath, SAVED_GAMES_DIRECTORY);

            if (!savedGamesDirectoryInfo.Exists)
            {
                Logger.Log("Saved Games directory not found!");
                return;
            }

            IEnumerable<FileInfo> files = savedGamesDirectoryInfo.EnumerateFiles("*.SAV", SearchOption.TopDirectoryOnly);

            foreach (FileInfo file in files)
            {
                // Note: ParseSaveGame modifies savedGames
                ParseSaveGame(file.FullName);
            }

            savedGames = savedGames.OrderBy(sg => sg.LastModified.Ticks).ToList();
            savedGames.Reverse();

            foreach (SavedGame sg in savedGames)
            {
                string[] item = new string[] {
                    Renderer.GetSafeString(sg.GUIName, lbSaveGameList.FontIndex),
                    sg.LastModified.ToString() };
                lbSaveGameList.AddItem(item, true);
            }
        }

        private void ParseSaveGame(string fileName)
        {
            string shortName = Path.GetFileName(fileName);

            SavedGame sg = new SavedGame(shortName);
            if (sg.ParseInfo())
                savedGames.Add(sg);
        }
    }
}
