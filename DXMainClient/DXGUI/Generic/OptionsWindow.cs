using ClientCore;
using ClientCore.Extensions;
using ClientGUI;
using ClientUpdater;
using DTAClient.Domain;
using DTAClient.DXGUI.Generic.OptionPanels;
using Microsoft.Xna.Framework;
using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;

namespace DTAClient.DXGUI.Generic
{
    public class OptionsWindow : INItializableWindow
    {
        public OptionsWindow(WindowManager windowManager) : base(windowManager)
        {
        }

        public event EventHandler OnForceUpdate;

        private const int DISPLAY_INDEX = 0;
        private const int AUDIO_INDEX = 1;
        private const int GAME_INDEX = 2;
        private const int CNCNET_INDEX = 3;
        private const int STORAGE_INDEX = 4;
        private const int UPDATER_INDEX = 5;
        private const int COMPONENTS_INDEX = 6;

        private XNAClientTabControl tabControl;

        private XNAOptionsPanel[] optionsPanels;
        private ComponentsPanel componentsPanel;

        private DisplayOptionsPanel displayOptionsPanel;

        public override void Initialize()
        {
            Name = "OptionsWindow";
            ClientRectangle = new Rectangle(0, 0, 576, 475);
            BackgroundTexture = AssetLoader.LoadTextureUncached("optionsbg.png");
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

            base.Initialize();

            tabControl = FindChild<XNAClientTabControl>(nameof(tabControl));
            tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;

            FindChild<XNAClientButton>("btnCancel").LeftClick += BtnBack_LeftClick;
            FindChild<XNAClientButton>("btnSave").LeftClick += BtnSave_LeftClick;

            displayOptionsPanel = FindChild<DisplayOptionsPanel>(nameof(DisplayOptionsPanel));
            componentsPanel = FindChild<ComponentsPanel>(nameof(ComponentsPanel));
            var updaterOptionsPanel = FindChild<UpdaterOptionsPanel>(nameof(UpdaterOptionsPanel));
            updaterOptionsPanel.OnForceUpdate += (s, e) => { Disable(); OnForceUpdate?.Invoke(this, EventArgs.Empty); };

            optionsPanels = new XNAOptionsPanel[]
            {
                displayOptionsPanel,
                FindChild<AudioOptionsPanel>(nameof(AudioOptionsPanel)),
                FindChild<GameOptionsPanel>(nameof(GameOptionsPanel)),
                FindChild<CnCNetOptionsPanel>(nameof(CnCNetOptionsPanel)),
                FindChild<StorageOptionsPanel>(nameof(StorageOptionsPanel)),
                updaterOptionsPanel,
                componentsPanel,
            };

            foreach (var panel in optionsPanels)
            {
                panel.ReadINIForControlsAddedByCode();
                panel.Load();
                panel.Disable();
            }

            optionsPanels[DISPLAY_INDEX].Enable();

            CenterOnParent();
        }

        protected override void SetUpChildControl(XNAControl child)
        {
            if (child.Name == nameof(tabControl))
                SetUpTabControl((XNAClientTabControl)child);
        }

        private void SetUpTabControl(XNAClientTabControl tabControl)
        {
            const int tabWidth = UIDesignConstants.BUTTON_WIDTH_78;

            tabControl.FontIndex = 1;
            tabControl.AddTab("Display".L10N("Client:DTAConfig:TabDisplay"), tabWidth);
            tabControl.AddTab("Audio".L10N("Client:DTAConfig:TabAudio"), tabWidth);
            tabControl.AddTab("Game".L10N("Client:DTAConfig:TabGame"), tabWidth);
            tabControl.AddTab("CnCNet".L10N("Client:DTAConfig:TabCnCNet"), tabWidth);
            tabControl.AddTab("Storage".L10N("Client:DTAConfig:TabStorage"), tabWidth);
            tabControl.AddTab("Updater".L10N("Client:DTAConfig:TabUpdater"), tabWidth);
            tabControl.AddTab("Addons".L10N("Client:DTAConfig:TabAddons"), tabWidth);

            tabControl.SelectedTabIndex = DISPLAY_INDEX;

            if (ClientConfiguration.Instance.ModMode || Updater.UpdateMirrors == null || Updater.UpdateMirrors.Count < 1)
            {
                tabControl.Tabs[UPDATER_INDEX].Selectable = false;
                tabControl.Tabs[COMPONENTS_INDEX].Selectable = false;
            }
            else if (Updater.CustomComponents == null || Updater.CustomComponents.Count < 1)
            {
                tabControl.Tabs[COMPONENTS_INDEX].Selectable = false;
            }
        }

        private void TabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            foreach (var panel in optionsPanels)
                panel.Disable();

            optionsPanels[tabControl.SelectedTabIndex].Enable();
            optionsPanels[tabControl.SelectedTabIndex].RefreshPanel();
        }

        private void BtnBack_LeftClick(object sender, EventArgs e)
        {
            if (Updater.IsComponentDownloadInProgress())
            {
                var msgBox = new XNAMessageBox(WindowManager, "Downloads in progress".L10N("Client:DTAConfig:DownloadingTitle"),
                    ("Optional component downloads are in progress. The downloads will be cancelled if you exit the Options menu.\n\n" +
                    "Are you sure you want to continue?").L10N("Client:DTAConfig:DownloadingText"), XNAMessageBoxButtons.YesNo);
                msgBox.Show();
                msgBox.YesClickedAction = ExitDownloadCancelConfirmation_YesClicked;

                return;
            }

            WindowManager.SoundPlayer.SetVolume(Convert.ToSingle(UserINISettings.Instance.ClientVolume));
            Disable();
        }

        private void ExitDownloadCancelConfirmation_YesClicked(XNAMessageBox messageBox)
        {
            componentsPanel.CancelAllDownloads();
            WindowManager.SoundPlayer.SetVolume(Convert.ToSingle(UserINISettings.Instance.ClientVolume));
            Disable();
        }

        private void BtnSave_LeftClick(object sender, EventArgs e)
        {
            if (Updater.IsComponentDownloadInProgress())
            {
                XNAMessageBox msgBox = new XNAMessageBox(WindowManager, "Downloads in progress".L10N("Client:DTAConfig:DownloadingTitle"),
                      ("Optional component downloads are in progress. The downloads will be cancelled if you exit the Options menu.\n\n" +
                      "Are you sure you want to continue?").L10N("Client:DTAConfig:DownloadingText"), XNAMessageBoxButtons.YesNo);
                msgBox.Show();
                msgBox.YesClickedAction = SaveDownloadCancelConfirmation_YesClicked;

                return;
            }

            SaveSettings();
        }

        private void SaveDownloadCancelConfirmation_YesClicked(XNAMessageBox messageBox)
        {
            componentsPanel.CancelAllDownloads();

            SaveSettings();
        }

        private void SaveSettings()
        {
            if (RefreshOptionPanels())
                return;

            bool restartRequired = false;
            int previousMaxKeptReplays = UserINISettings.Instance.MaxKeptReplays;
            int previousMaxReplayFolderSizeMB = UserINISettings.Instance.MaxReplayFolderSizeMB;

            try
            {
                foreach (var panel in optionsPanels)
                    restartRequired = panel.Save() || restartRequired;

                UserINISettings.Instance.SaveSettings();

                if (previousMaxKeptReplays != UserINISettings.Instance.MaxKeptReplays.Value ||
                    previousMaxReplayFolderSizeMB != UserINISettings.Instance.MaxReplayFolderSizeMB.Value)
                {
                    ReplayManager.Prune();
                }
            }
            catch (Exception ex)
            {
                Logger.Log("Saving settings failed! Error message: " + ex.ToString());
                XNAMessageBox.Show(WindowManager, "Saving Settings Failed".L10N("Client:DTAConfig:SaveSettingFailTitle"),
                    "Saving settings failed! Error message:".L10N("Client:DTAConfig:SaveSettingFailText") + " " + ex.Message);
            }

            Disable();

            if (restartRequired)
            {
                var msgBox = new XNAMessageBox(WindowManager, "Restart Required".L10N("Client:DTAConfig:RestartClientTitle"),
                    ("The client needs to be restarted for some of the changes to take effect.\n\n" +
                    "Do you want to restart now?").L10N("Client:DTAConfig:RestartClientText"), XNAMessageBoxButtons.YesNo);
                msgBox.Show();
                msgBox.YesClickedAction = RestartMsgBox_YesClicked;
            }
        }

        private void RestartMsgBox_YesClicked(XNAMessageBox messageBox) => WindowManager.RestartGame();

        /// <summary>
        /// Refreshes the option panels to account for possible
        /// changes that could affect theirs functionality.
        /// Shows the popup to inform the user if needed.
        /// </summary>
        /// <returns>A bool that determines whether the 
        /// settings values were changed.</returns>
        private bool RefreshOptionPanels()
        {
            bool optionValuesChanged = false;

            foreach (var panel in optionsPanels)
                optionValuesChanged = panel.RefreshPanel() || optionValuesChanged;

            if (optionValuesChanged)
            {
                XNAMessageBox.Show(WindowManager, "Setting Value(s) Changed".L10N("Client:DTAConfig:SettingChangedTitle"),
                    ("One or more setting values are\n" +
                    "no longer available and were changed.\n\n" +
                    "You may want to verify the new setting\n" +
                    "values in client's options window.").L10N("Client:DTAConfig:SettingChangedText"));

                return true;
            }

            return false;
        }

        public void RefreshSettings()
        {
            foreach (var panel in optionsPanels)
                panel.Load();

            RefreshOptionPanels();

            foreach (var panel in optionsPanels)
                panel.Save();

            UserINISettings.Instance.SaveSettings();
        }

        public void Open()
        {
            foreach (var panel in optionsPanels)
                panel.Load();

            RefreshOptionPanels();

            componentsPanel.Open();

            Enable();
        }

        public void ToggleMainMenuOnlyOptions(bool enable)
        {
            foreach (var panel in optionsPanels)
            {
                panel.ToggleMainMenuOnlyOptions(enable);
            }
        }

        public void SwitchToCustomComponentsPanel()
        {
            foreach (var panel in optionsPanels)
                panel.Disable();

            tabControl.SelectedTabIndex = COMPONENTS_INDEX;
        }

        public void InstallCustomComponent(int id) => componentsPanel.InstallComponent(id);

        public void PostInit()
        {
            if (ClientConfiguration.Instance.ClientGameType == ClientType.TS)
                displayOptionsPanel.PostInit();
        }
    }
}
