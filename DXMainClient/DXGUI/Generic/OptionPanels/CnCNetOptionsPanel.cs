using ClientCore;
using ClientCore.Extensions;
using ClientCore.Settings;
using ClientGUI;
using DTAClient.Domain.Multiplayer.CnCNet;
using Microsoft.Xna.Framework;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DTAClient.DXGUI.Generic.OptionPanels
{
    class CnCNetOptionsPanel : XNAOptionsPanel
    {
        public CnCNetOptionsPanel(WindowManager windowManager, UserINISettings iniSettings,
            GameCollection gameCollection, TunnelHandler tunnelHandler)
            : base(windowManager, iniSettings)
        {
            this.gameCollection = gameCollection;
            this.tunnelHandler = tunnelHandler;
        }

        XNAClientCheckBox chkPingUnofficialTunnels;
        XNAClientCheckBox chkWriteInstallPathToRegistry;
        XNAClientCheckBox chkDisableMainMenuHotkeys;

        XNAClientCheckBox chkNotifyOnUserListChange;

        XNAClientCheckBox chkSkipLoginWindow;
        XNAClientCheckBox chkPersistentMode;
        XNAClientCheckBox chkConnectOnStartup;
        XNAClientCheckBox chkDiscordIntegration;
        XNAClientCheckBox chkSteamIntegration;
        XNAClientCheckBox chkAllowGameInvitesFromFriendsOnly;
        XNAClientCheckBox chkDisablePrivateMessagePopup;

        XNAClientDropDown ddAllowPrivateMessagesFrom;

        XNAClientDropDown ddTunnelMode;
        XNAClientCheckBox chkEnableP2P;

        GameCollection gameCollection;
        TunnelHandler tunnelHandler;

        List<XNAClientCheckBox> followedGameChks = new List<XNAClientCheckBox>();

        public override void Initialize()
        {
            base.Initialize();

            InitOptions();
            InitGameListPanel();
        }

        private void InitOptions()
        {
            chkPingUnofficialTunnels = FindChild<XNAClientCheckBox>(nameof(chkPingUnofficialTunnels));
            chkWriteInstallPathToRegistry = FindChild<XNAClientCheckBox>(nameof(chkWriteInstallPathToRegistry));
            chkDisableMainMenuHotkeys = FindChild<XNAClientCheckBox>(nameof(chkDisableMainMenuHotkeys));
            chkNotifyOnUserListChange = FindChild<XNAClientCheckBox>(nameof(chkNotifyOnUserListChange));
            chkDisablePrivateMessagePopup = FindChild<XNAClientCheckBox>(nameof(chkDisablePrivateMessagePopup));

            InitAllowPrivateMessagesFromDropdown();

            chkSkipLoginWindow = FindChild<XNAClientCheckBox>(nameof(chkSkipLoginWindow));
            chkSkipLoginWindow.CheckedChanged += ChkSkipLoginWindow_CheckedChanged;

            chkPersistentMode = FindChild<XNAClientCheckBox>(nameof(chkPersistentMode));
            chkPersistentMode.CheckedChanged += ChkPersistentMode_CheckedChanged;

            chkConnectOnStartup = FindChild<XNAClientCheckBox>(nameof(chkConnectOnStartup));
            chkConnectOnStartup.AllowChecking = false;

            chkDiscordIntegration = FindChild<XNAClientCheckBox>(nameof(chkDiscordIntegration));

            if (ClientConfiguration.Instance.DiscordIntegrationGloballyDisabled)
            {
                chkDiscordIntegration.AllowChecking = false;
                chkDiscordIntegration.Checked = false;
            }

            chkAllowGameInvitesFromFriendsOnly = FindChild<XNAClientCheckBox>(nameof(chkAllowGameInvitesFromFriendsOnly));
            chkSteamIntegration = FindChild<XNAClientCheckBox>(nameof(chkSteamIntegration));

            ddTunnelMode = FindChild<XNAClientDropDown>(nameof(ddTunnelMode));
            ddTunnelMode.AddItem(new XNADropDownItem()
            {
                Text = "Dynamic (V3)".L10N("Client:Main:TunnelSelModeDynamic"),
                Tag = TunnelMode.V3Dynamic,
            });
            ddTunnelMode.AddItem(new XNADropDownItem()
            {
                Text = "Static (V3)".L10N("Client:Main:TunnelSelModeStatic"),
                Tag = TunnelMode.V3Static,
            });
            ddTunnelMode.AddItem(new XNADropDownItem()
            {
                Text = "Legacy (V2)".L10N("Client:Main:TunnelSelModeLegacy"),
                Tag = TunnelMode.V2Legacy,
            });

            chkEnableP2P = FindChild<XNAClientCheckBox>(nameof(chkEnableP2P));
            chkEnableP2P.CheckedChanged += ChkEnableP2P_CheckedChanged;
        }

        private void ChkEnableP2P_CheckedChanged(object sender, EventArgs e)
        {
            if (!chkEnableP2P.Checked)
                return;

            var msgBox = new XNAMessageBox(WindowManager,
                "Direct P2P Warning".L10N("Client:DTAConfig:P2PWarningTitle"),
                ("Enabling P2P allows players to connect directly to each other\n" +
                 "instead of routing traffic through CnCNet relay servers.\n\n" +
                 "This will share your IP address with all other players\n" +
                 "in your game session. Your IP address can reveal your\n" +
                 "approximate location and may expose you to risks if\n" +
                 "shared with someone with malicious intent.\n\n" +
                 "Only enable this if you trust the players you play with.\n\n" +
                 "Do you want to enable P2P connections?").L10N("Client:DTAConfig:P2PWarningText"),
                XNAMessageBoxButtons.YesNo);
            msgBox.YesClickedAction = _ => tunnelHandler.ClearP2PEndpointCache();
            msgBox.NoClickedAction = _ => chkEnableP2P.Checked = false;
            msgBox.Show();
        }

        private void InitAllowPrivateMessagesFromDropdown()
        {
            ddAllowPrivateMessagesFrom = FindChild<XNAClientDropDown>(nameof(ddAllowPrivateMessagesFrom));

            ddAllowPrivateMessagesFrom.AddItem(new XNADropDownItem()
            {
                Text = "All".L10N("Client:DTAConfig:PMAll"),
                Tag = AllowPrivateMessagesFromEnum.All,
            });

            ddAllowPrivateMessagesFrom.AddItem(new XNADropDownItem()
            {
                Text = "Current channel".L10N("Client:DTAConfig:PMCurrentChannel"),
                Tag = AllowPrivateMessagesFromEnum.CurrentChannel,
            });

            ddAllowPrivateMessagesFrom.AddItem(new XNADropDownItem()
            {
                Text = "Friends".L10N("Client:DTAConfig:PMFriends"),
                Tag = AllowPrivateMessagesFromEnum.Friends,
            });

            ddAllowPrivateMessagesFrom.AddItem(new XNADropDownItem()
            {
                Text = "None".L10N("Client:DTAConfig:PMNone"),
                Tag = AllowPrivateMessagesFromEnum.None,
            });
        }

        private void InitGameListPanel()
        {
            XNAPanel gameListPanel = FindChild<XNAPanel>(nameof(gameListPanel));
            XNALabel lblFollowedGames = FindChild<XNALabel>(nameof(lblFollowedGames));

            // Spacing between the edges of the panel, the label and the games
            const int padding = 12;
            // Max number of games per column
            const int maxGamesPerColumn = 4;
            // Spacing buffer between columns
            const int columnBuffer = 20;
            // Spacing buffer between rows
            const int rowBuffer = 22;
            // Render width of a game icon
            const int gameIconWidth = 16;
            // Spacing buffer between game icon and game check box
            const int gameIconBuffer = 6;

            // List of supported games
            IEnumerable<CnCNetGame> supportedGames = gameCollection.GameList
                .Where(game => game.Supported && !string.IsNullOrEmpty(game.GameBroadcastChannel));

            // Convert to a matrix of XNAPanels that contain the game icons and check boxes
            List<List<XNAPanel>> gamePanelMatrix = supportedGames
                .Select(game =>
                {
                    var gameIconPanel = new XNAPanel(WindowManager);
                    gameIconPanel.Name = "gameIcon" + game.InternalName.ToUpperInvariant();
                    gameIconPanel.ClientRectangle = new Rectangle(0, 0, gameIconWidth, gameIconWidth);
                    gameIconPanel.DrawBorders = false;
                    gameIconPanel.BackgroundTexture = game.Texture;

                    var gameChkBox = new XNAClientCheckBox(WindowManager);
                    gameChkBox.Name = game.InternalName.ToUpperInvariant();
                    gameChkBox.ClientRectangle = new Rectangle(gameIconPanel.Right + gameIconBuffer, 0, 0, 0);
                    gameChkBox.Text = game.UIName;

                    var gamePanel = new XNAPanel(WindowManager);
                    gamePanel.AddChild(gameIconPanel);
                    gamePanel.AddChild(gameChkBox);
                    gamePanel.Name = "gamePanel" + game.InternalName.ToUpperInvariant();
                    gamePanel.DrawBorders = false;
                    gamePanel.ClientRectangle = new Rectangle(padding, 0, gameIconPanel.Width + gameChkBox.Width + gameIconBuffer, gameIconPanel.Height);

                    followedGameChks.Add(gameChkBox);
                    return gamePanel;
                })
                .ToMatrix(maxGamesPerColumn);


            // Calculate max widths for each column
            List<int> columnWidths = gamePanelMatrix
                .Select(columnList => columnList.Max(gamePanel => gamePanel.Children.Last().Right + columnBuffer))
                .ToList();

            // Reposition each game panel and then add them to the overall list panel
            int startY = padding + lblFollowedGames.Height + padding;
            for (int col = 0; col < gamePanelMatrix.Count; col++)
            {
                List<XNAPanel> gamePanelColumn = gamePanelMatrix[col];
                for (int row = 0; row < gamePanelColumn.Count; row++)
                {
                    int columnOffset = columnWidths.Take(col).Sum();
                    int rowOffset = startY + row * rowBuffer;
                    XNAPanel gamePanel = gamePanelColumn[row];
                    gamePanel.ClientRectangle = new Rectangle(gamePanel.X + columnOffset, rowOffset, gamePanel.Width, gamePanel.Height);
                    gameListPanel.AddChild(gamePanel);

                    foreach (XNAControl child in gamePanel.Children)
                        ReadINIForControl(child);

                    ReadINIForControl(gamePanel);
                }
            }
        }

        private void ChkSkipLoginWindow_CheckedChanged(object sender, EventArgs e)
        {
            CheckConnectOnStartupAllowance();
        }

        private void ChkPersistentMode_CheckedChanged(object sender, EventArgs e)
        {
            CheckConnectOnStartupAllowance();
        }

        private void CheckConnectOnStartupAllowance()
        {
            if (!chkSkipLoginWindow.Checked || !chkPersistentMode.Checked)
            {
                chkConnectOnStartup.AllowChecking = false;
                chkConnectOnStartup.Checked = false;
                return;
            }

            chkConnectOnStartup.AllowChecking = true;
        }

        public override void Load()
        {
            base.Load();

            chkPingUnofficialTunnels.Checked = IniSettings.PingUnofficialCnCNetTunnels;
            chkWriteInstallPathToRegistry.Checked = IniSettings.WritePathToRegistry;
            chkNotifyOnUserListChange.Checked = IniSettings.NotifyOnUserListChange;
            chkDisablePrivateMessagePopup.Checked = IniSettings.DisablePrivateMessagePopups;
            chkDisableMainMenuHotkeys.Checked = IniSettings.DisableMainMenuHotkeys;
            SetAllowPrivateMessagesFromState(IniSettings.AllowPrivateMessagesFromState);
            chkConnectOnStartup.Checked = IniSettings.AutomaticCnCNetLogin;
            chkSkipLoginWindow.Checked = IniSettings.SkipConnectDialog;
            chkPersistentMode.Checked = IniSettings.PersistentMode;
            chkSteamIntegration.Checked = IniSettings.SteamIntegration;
            SetTunnelMode();
            chkEnableP2P.CheckedChanged -= ChkEnableP2P_CheckedChanged;
            chkEnableP2P.Checked = IniSettings.EnableP2P;
            chkEnableP2P.CheckedChanged += ChkEnableP2P_CheckedChanged;

            chkDiscordIntegration.Checked = !ClientConfiguration.Instance.DiscordIntegrationGloballyDisabled
                && IniSettings.DiscordIntegration;

            chkAllowGameInvitesFromFriendsOnly.Checked = IniSettings.AllowGameInvitesFromFriendsOnly;

            string localGame = ClientConfiguration.Instance.LocalGame.ToUpperInvariant();

            foreach (var chkBox in followedGameChks)
            {
                if (chkBox.Name == localGame)
                {
                    chkBox.AllowChecking = false;
                    chkBox.Checked = true;
                    IniSettings.SettingsIni.SetBooleanValue("Channels", localGame, true);
                    continue;
                }

                chkBox.Checked = IniSettings.IsGameFollowed(chkBox.Name);
            }

        }

        public override bool Save()
        {
            bool restartRequired = base.Save();

            IniSettings.PingUnofficialCnCNetTunnels.Value = chkPingUnofficialTunnels.Checked;
            IniSettings.WritePathToRegistry.Value = chkWriteInstallPathToRegistry.Checked;
            IniSettings.NotifyOnUserListChange.Value = chkNotifyOnUserListChange.Checked;
            IniSettings.DisablePrivateMessagePopups.Value = chkDisablePrivateMessagePopup.Checked;
            IniSettings.DisableMainMenuHotkeys.Value = chkDisableMainMenuHotkeys.Checked;
            IniSettings.AllowPrivateMessagesFromState.Value = GetAllowPrivateMessagesFromState();
            IniSettings.AutomaticCnCNetLogin.Value = chkConnectOnStartup.Checked;
            IniSettings.SkipConnectDialog.Value = chkSkipLoginWindow.Checked;
            IniSettings.PersistentMode.Value = chkPersistentMode.Checked;
            IniSettings.SteamIntegration.Value = chkSteamIntegration.Checked;
            var tunnelMode = (TunnelMode)(ddTunnelMode.SelectedItem?.Tag ?? TunnelMode.V3Static);
            IniSettings.TunnelMode.Value = (int)tunnelMode;
            IniSettings.EnableP2P.Value = chkEnableP2P.Checked;

            if (!ClientConfiguration.Instance.DiscordIntegrationGloballyDisabled)
            {
                IniSettings.DiscordIntegration.Value = chkDiscordIntegration.Checked;
            }

            IniSettings.AllowGameInvitesFromFriendsOnly.Value = chkAllowGameInvitesFromFriendsOnly.Checked;

            foreach (var chkBox in followedGameChks)
            {
                IniSettings.SettingsIni.SetBooleanValue("Channels", chkBox.Name, chkBox.Checked);
            }

            return restartRequired;
        }

        private void SetTunnelMode()
        {
            var mode = (TunnelMode)IniSettings.TunnelMode.Value;
            var selectedIndex = ddTunnelMode.Items.FindIndex(i => (TunnelMode)i.Tag == mode);
            if (selectedIndex < 0)
                selectedIndex = ddTunnelMode.Items.FindIndex(i => (TunnelMode)i.Tag == TunnelMode.V3Static);

            ddTunnelMode.SelectedIndex = selectedIndex;
        }

        private void SetAllowPrivateMessagesFromState(int state)
        {
            var selectedIndex = ddAllowPrivateMessagesFrom.Items.FindIndex(i => (int)i.Tag == state);
            if (selectedIndex < 0)
                selectedIndex = ddAllowPrivateMessagesFrom.Items.FindIndex(i => (AllowPrivateMessagesFromEnum)i.Tag == AllowPrivateMessagesFromEnum.All);

            ddAllowPrivateMessagesFrom.SelectedIndex = selectedIndex;
        }

        private int GetAllowPrivateMessagesFromState()
        {
            return (int)(ddAllowPrivateMessagesFrom.SelectedItem?.Tag ?? AllowPrivateMessagesFromEnum.All);
        }
    }
}
