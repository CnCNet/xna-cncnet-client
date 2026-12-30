using System;

using ClientCore;
using ClientCore.Extensions;
using ClientCore.Launch;

using ClientGUI;

using DTAClient.Domain.Multiplayer.CnCNet;

using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace DTAClient.DXGUI.Multiplayer.CnCNet
{
    /// <summary>
    /// A window that allows the user to host a new game on CnCNet.
    /// </summary>
    class GameCreationWindow : INItializableWindow
    {
        public GameCreationWindow(WindowManager windowManager) : base(windowManager)
        {
        }

        public event EventHandler Cancelled;
        public event EventHandler<GameCreationEventArgs> GameCreated;
        public event EventHandler<GameCreationEventArgs> LoadedGameCreated;

        private XNATextBox tbGameName;
        private XNAClientDropDown ddMaxPlayers;
        private XNAClientDropDown ddSkillLevel;
        private XNATextBox tbPassword;

        private XNALabel lblTunnelServer;
        private XNADropDown ddTunnelMode;
        private TunnelListBox lbTunnelList;
        private XNAPanel pnlTunnelListDisabledOverlay;

        private XNAClientButton btnCreateGame;
        private XNAClientButton btnLoadMPGame;
        private XNAClientButton btnDisplayAdvancedOptions;

        private string[] SkillLevelOptions;

        public override void Initialize()
        {
            SkillLevelOptions = ClientConfiguration.Instance.GetSkillLevelOptions();

            Name = "GameCreationWindow";
            BackgroundTexture = AssetLoader.LoadTexture("gamecreationoptionsbg.png");
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

            base.Initialize();

            tbGameName = FindChild<XNATextBox>(nameof(tbGameName));
            tbGameName.Text = string.Format("{0}'s Game", ProgramConstants.PLAYERNAME);

            ddMaxPlayers = FindChild<XNAClientDropDown>(nameof(ddMaxPlayers));
            for (int i = 8; i > 1; i--)
                ddMaxPlayers.AddItem(i.ToString());
            ddMaxPlayers.SelectedIndex = 0;

            ddSkillLevel = FindChild<XNAClientDropDown>(nameof(ddSkillLevel));

            for (int i = 0; i < SkillLevelOptions.Length; i++)
            {
                string skillLevel = SkillLevelOptions[i];
                string localizedSkillLevel = skillLevel.L10N($"INI:ClientDefinitions:SkillLevel:{i}");
                ddSkillLevel.AddItem(localizedSkillLevel);
            }

            ddSkillLevel.SelectedIndex = ClientConfiguration.Instance.DefaultSkillLevelIndex;

            tbPassword = FindChild<XNATextBox>(nameof(tbPassword));

            btnDisplayAdvancedOptions = FindChild<XNAClientButton>(nameof(btnDisplayAdvancedOptions));
            btnDisplayAdvancedOptions.LeftClick += BtnDisplayAdvancedOptions_LeftClick;

            lblTunnelServer = FindChild<XNALabel>(nameof(lblTunnelServer));
            lblTunnelServer.Disable();

            ddTunnelMode = FindChild<XNADropDown>(nameof(ddTunnelMode));
            ddTunnelMode.AddItem(new XNADropDownItem { Text = "Dynamic (V3)".L10N("Client:Main:TunnelSelModeDynamic"), Tag = TunnelMode.V3Dynamic });
            ddTunnelMode.AddItem(new XNADropDownItem { Text = "Static (V3)".L10N("Client:Main:TunnelSelModeStatic"), Tag = TunnelMode.V3Static });
            ddTunnelMode.AddItem(new XNADropDownItem { Text = "Legacy (V2)".L10N("Client:Main:TunnelSelModeLegacy"), Tag = TunnelMode.V2Legacy });
            ddTunnelMode.SelectedIndexChanged += DdTunnelMode_SelectedIndexChanged;

            lbTunnelList = FindChild<TunnelListBox>(nameof(lbTunnelList));
            lbTunnelList.TargetVersion = (TunnelMode)UserINISettings.Instance.TunnelMode.Value == TunnelMode.V2Legacy ? 2 : 3;
            lbTunnelList.Disable();
            lbTunnelList.ListRefreshed += LbTunnelList_ListRefreshed;

            pnlTunnelListDisabledOverlay = FindChild<XNAPanel>(nameof(pnlTunnelListDisabledOverlay));
            pnlTunnelListDisabledOverlay.Visible = false;

            btnCreateGame = FindChild<XNAClientButton>(nameof(btnCreateGame));
            btnCreateGame.LeftClick += BtnCreateGame_LeftClick;

            btnLoadMPGame = FindChild<XNAClientButton>(nameof(btnLoadMPGame));
            btnLoadMPGame.LeftClick += BtnLoadMPGame_LeftClick;

            if (ClientConfiguration.Instance.DisableMultiplayerGameLoading)
                btnLoadMPGame.Disable();

            FindChild<XNAClientButton>("btnCancel").LeftClick += BtnCancel_LeftClick;

            CenterOnParent();

            UserINISettings.Instance.SettingsSaved += Instance_SettingsSaved;

            if (UserINISettings.Instance.AlwaysDisplayTunnelList)
                BtnDisplayAdvancedOptions_LeftClick(this, EventArgs.Empty);
        }

        private void LbTunnelList_ListRefreshed(object sender, EventArgs e)
        {
            if (lbTunnelList.ItemCount == 0)
            {
                btnCreateGame.AllowClick = false;
                btnLoadMPGame.AllowClick = false;
            }
            else
            {
                btnCreateGame.AllowClick = true;
                btnLoadMPGame.AllowClick = AllowLoadingGame();
            }
        }

        private void Instance_SettingsSaved(object sender, EventArgs e)
        {
            tbGameName.Text = string.Format("{0}'s Game", UserINISettings.Instance.PlayerName.Value);
        }

        private void BtnCancel_LeftClick(object sender, EventArgs e)
        {
            Cancelled?.Invoke(this, EventArgs.Empty);
        }

        private void BtnLoadMPGame_LeftClick(object sender, EventArgs e)
        {
            string gameName = NameValidator.GetSanitizedGameName(tbGameName.Text);

            NameValidationError validationError = NameValidator.IsGameNameValid(gameName, out string errorMessage);
            if (validationError != NameValidationError.None)
            {
                XNAMessageBox.Show(WindowManager, "Invalid game name".L10N("Client:Main:InvalidGameName"),
                    errorMessage);
                return;
            }

            CnCNetTunnel selectedTunnel = null;
            if ((TunnelMode)UserINISettings.Instance.TunnelMode.Value != TunnelMode.V3Dynamic)
            {
                if (!lbTunnelList.IsValidIndexSelected())
                    return;
                selectedTunnel = lbTunnelList.GetSelectedTunnel();
            }

            SavedMatchInfo savedMatch = SavedMatchStore.LoadInfo();

            string password = Utilities.CalculateSHA1ForString(
                savedMatch.GetGameID(string.Empty)).Substring(0, 10);

            GameCreationEventArgs ea = new GameCreationEventArgs(gameName,
                savedMatch.GetPlayerCount(2), password,
                selectedTunnel, ddSkillLevel.SelectedIndex);
            LoadedGameCreated?.Invoke(this, ea);
        }

        private void BtnCreateGame_LeftClick(object sender, EventArgs e)
        {
            string gameName = NameValidator.GetSanitizedGameName(tbGameName.Text);

            NameValidationError validationError = NameValidator.IsGameNameValid(gameName, out string errorMessage);
            if (validationError != NameValidationError.None)
            {
                XNAMessageBox.Show(WindowManager, "Invalid game name".L10N("Client:Main:InvalidGameName"),
                    errorMessage);
                return;
            }

            CnCNetTunnel selectedTunnel = null;
            if ((TunnelMode)UserINISettings.Instance.TunnelMode.Value != TunnelMode.V3Dynamic)
            {
                if (!lbTunnelList.IsValidIndexSelected())
                    return;
                selectedTunnel = lbTunnelList.GetSelectedTunnel();
            }

            GameCreated?.Invoke(this,
                new GameCreationEventArgs(gameName, int.Parse(ddMaxPlayers.SelectedItem.Text),
                    tbPassword.Text, selectedTunnel, ddSkillLevel.SelectedIndex)
            );
        }

        private void BtnDisplayAdvancedOptions_LeftClick(object sender, EventArgs e)
        {
            Name = "GameCreationWindow_Advanced";

            lblTunnelServer.Enable();
            ddTunnelMode.Enable();
            lbTunnelList.Visible = true;

            btnDisplayAdvancedOptions.Disable();

            ReadINIForCurrentName();

            UpdateTunnelListState();

            CenterOnParent();
        }

        public void Refresh()
        {
            bool isAdvancedMode = Name == "GameCreationWindow_Advanced";

            lblTunnelServer.Visible = isAdvancedMode;
            ddTunnelMode.Visible = isAdvancedMode;
            lbTunnelList.Visible = isAdvancedMode;
            btnDisplayAdvancedOptions.Visible = !isAdvancedMode;

            var mode = (TunnelMode)UserINISettings.Instance.TunnelMode.Value;
            int selectedIndex = ddTunnelMode.Items.FindIndex(i => (TunnelMode)i.Tag == mode);
            if (selectedIndex == -1)
                selectedIndex = ddTunnelMode.Items.FindIndex(i => (TunnelMode)i.Tag == TunnelMode.V3Static);
            ddTunnelMode.SelectedIndex = selectedIndex;

            DdTunnelMode_SelectedIndexChanged(this, EventArgs.Empty);

            btnLoadMPGame.AllowClick = AllowLoadingGame();
        }

        private TunnelMode GetSelectedMode() => (TunnelMode)(ddTunnelMode.SelectedItem?.Tag ?? TunnelMode.V3Static);

        /// <summary>
        /// Applies the tunnel list's enabled state and the "disabled" dimming overlay for the
        /// currently selected tunnel mode. The overlay is only shown when the tunnel list itself
        /// is displayed, otherwise it would be drawn over the non-advanced window.
        /// </summary>
        private void UpdateTunnelListState()
        {
            bool isDynamic = GetSelectedMode() == TunnelMode.V3Dynamic;

            lbTunnelList.Enabled = !isDynamic;
            pnlTunnelListDisabledOverlay.Visible = isDynamic && lbTunnelList.Visible;
        }

        private void DdTunnelMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            var mode = GetSelectedMode();

            UpdateTunnelListState();
            lbTunnelList.TargetVersion = mode == TunnelMode.V2Legacy ? 2 : 3;

            if ((TunnelMode)UserINISettings.Instance.TunnelMode.Value != mode)
            {
                UserINISettings.Instance.TunnelMode.Value = (int)mode;
                UserINISettings.Instance.SaveSettings();
            }

            LbTunnelList_ListRefreshed(this, EventArgs.Empty);
        }

        private bool AllowLoadingGame()
        {
            if (!SavedMatchStore.Exists)
                return false;

            SavedMatchInfo savedMatch = SavedMatchStore.LoadInfo();

            if (savedMatch.LocalPlayerName != ProgramConstants.PLAYERNAME)
                return false;

            if (!savedMatch.IsHost)
                return false;

            return true;
        }
    }
}
