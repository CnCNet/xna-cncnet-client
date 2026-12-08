using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using ClientCore;
using ClientCore.Extensions;
using ClientCore.Launch;
using ClientCore.Launch.Spawner;

using ClientGUI;

using DTAClient.Domain;
using DTAClient.DXGUI.Campaign;
using DTAClient.DXGUI.Generic.LoadGamePanels;

using Microsoft.Xna.Framework;

using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace DTAClient.DXGUI.Generic
{
    /// <summary>
    /// A window for loading saved singleplayer games and replays.
    /// </summary>
    public class GameLoadingWindow : XNAWindow
    {
        private const string SAVED_GAMES_DIRECTORY = "Saved Games";

        private const int REPLAY_WINDOW_WIDTH = 700;
        private const int REPLAY_WINDOW_HEIGHT = 575;
        private const int BUTTON_WIDTH = 110;
        private const int BUTTON_HEIGHT = 23;
        private const int BUTTON_SPACING = 10;
        private const int MARGIN = 12;
        private const int SAVED_GAMES_TAB_INDEX = 0;
        private const int REPLAYS_TAB_INDEX = 1;
        private const int DATE_COLUMN_WIDTH = 214;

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

            bool replaySupport = ReplayManager.IsSupported;

            ClientRectangle = replaySupport
                ? new Rectangle(0, 0, REPLAY_WINDOW_WIDTH, REPLAY_WINDOW_HEIGHT)
                : new Rectangle(0, 0, 600, 380);
            CenterOnParent();

            if (replaySupport)
                CreateReplayControls();

            Rectangle listRectangle = replaySupport
                ? GetReplayContentRectangle()
                : new Rectangle(13, 13, 574, 317);

            lbSaveGameList = new XNAMultiColumnListBox(WindowManager);
            lbSaveGameList.Name = nameof(lbSaveGameList);
            lbSaveGameList.ClientRectangle = listRectangle;
            lbSaveGameList.AddColumn("SAVED GAME NAME".L10N("Client:Main:SavedGameNameColumnHeader"), listRectangle.Width - DATE_COLUMN_WIDTH);
            lbSaveGameList.AddColumn("DATE / TIME".L10N("Client:Main:SavedGameDateTimeColumnHeader"), DATE_COLUMN_WIDTH);
            lbSaveGameList.BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 128), 1, 1);
            lbSaveGameList.PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.STRETCHED;
            lbSaveGameList.SelectedIndexChanged += ListBox_SelectedIndexChanged;
            lbSaveGameList.RightClick += LbSaveGameList_RightClick;
            lbSaveGameList.AllowKeyboardInput = true;

            saveGameContextMenu = new XNAContextMenu(WindowManager);
            saveGameContextMenu.Name = nameof(saveGameContextMenu);
            saveGameContextMenu.Width = 160;
            saveGameContextMenu.AddItem("Show in folder".L10N("Client:Main:SavedGameShowInFolder"),
                selectAction: OpenSavedGamesFolder);

            int buttonY = replaySupport ? Height - BUTTON_HEIGHT - MARGIN : 345;
            int launchX = (Width - ((BUTTON_WIDTH * 4) + (BUTTON_SPACING * 3))) / 2;

            btnLaunch = new XNAClientButton(WindowManager);
            btnLaunch.Name = nameof(btnLaunch);
            btnLaunch.ClientRectangle = new Rectangle(launchX, buttonY, BUTTON_WIDTH, BUTTON_HEIGHT);
            btnLaunch.Text = "Load".L10N("Client:Main:ButtonLoad");
            btnLaunch.AllowClick = false;
            btnLaunch.LeftClick += BtnLaunch_LeftClick;

            btnDelete = new XNAClientButton(WindowManager);
            btnDelete.Name = nameof(btnDelete);
            btnDelete.ClientRectangle = new Rectangle(btnLaunch.Right + 10, btnLaunch.Y, 110, 23);
            btnDelete.Text = "Delete".L10N("Client:Main:ButtonDelete");
            btnDelete.AllowClick = false;
            btnDelete.LeftClick += BtnDelete_LeftClick;

            btnOpenFolder = new XNAClientButton(WindowManager);
            btnOpenFolder.Name = nameof(btnOpenFolder);
            btnOpenFolder.ClientRectangle = new Rectangle(btnDelete.Right + 10, btnLaunch.Y, 110, 23);
            btnOpenFolder.Text = "Open Folder".L10N("Client:Main:ButtonOpenFolder");
            btnOpenFolder.LeftClick += BtnOpenFolder_LeftClick;

            btnCancel = new XNAClientButton(WindowManager);
            btnCancel.Name = nameof(btnCancel);
            btnCancel.ClientRectangle = new Rectangle(btnOpenFolder.Right + 10, btnLaunch.Y, 110, 23);
            btnCancel.Text = "Cancel".L10N("Client:Main:ButtonCancel");
            btnCancel.LeftClick += BtnCancel_LeftClick;

            if (tabControl != null)
                AddChild(tabControl);

            AddChild(lbSaveGameList);

            if (replaysPanel != null)
            {
                AddChild(replaysPanel);
                replaysPanel.Disable();
            }

            AddChild(btnLaunch);
            AddChild(btnDelete);
            AddChild(btnOpenFolder);
            AddChild(btnCancel);
            AddChild(saveGameContextMenu);

            base.Initialize();

            initialized = true;

            ListSaves();
            UpdateButtonStates();
        }

        private void CreateReplayControls()
        {
            tabControl = new XNAClientTabControl(WindowManager);
            tabControl.Name = nameof(tabControl);
            tabControl.ClientRectangle = new Rectangle(MARGIN, MARGIN, 0, BUTTON_HEIGHT);
            tabControl.FontIndex = 1;
            tabControl.ClickSound = new EnhancedSoundEffect("button.wav");
            tabControl.AddTab("Saved Games".L10N("Client:Main:TabSavedGames"), UIDesignConstants.BUTTON_WIDTH_133);
            tabControl.AddTab("Replays".L10N("Client:Main:TabReplays"), UIDesignConstants.BUTTON_WIDTH_133);
            tabControl.SelectedTabIndex = SAVED_GAMES_TAB_INDEX;
            tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;

            replaysPanel = new ReplaysPanel(WindowManager, discordHandler, campaignTagSelector);
            replaysPanel.ClientRectangle = GetReplayContentRectangle();
            replaysPanel.SelectionChanged += (_, _) => UpdateButtonStates();
            replaysPanel.LaunchRequested += (_, _) => Disable();
        }

        private Rectangle GetReplayContentRectangle()
        {
            int contentTop = tabControl.Bottom + MARGIN;
            int contentHeight = Height - BUTTON_HEIGHT - (MARGIN * 2) - contentTop;

            return new Rectangle(MARGIN, contentTop, Width - (MARGIN * 2), contentHeight);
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
