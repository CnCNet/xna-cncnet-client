using ClientCore;
using DTAClient.Domain.Multiplayer.CnCNet;
using ClientGUI;
using ClientCore.Extensions;
using Microsoft.Xna.Framework;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;

namespace DTAClient.DXGUI.Multiplayer.CnCNet
{
    class CnCNetLoginWindow : INItializableWindow
    {
        public CnCNetLoginWindow(WindowManager windowManager) : base(windowManager)
        {
        }

        XNATextBox tbPlayerName;
        XNAClientCheckBox chkRememberMe;
        XNAClientCheckBox chkPersistentMode;
        XNAClientCheckBox chkAutoConnect;

        public event EventHandler Cancelled;
        public event EventHandler Connect;

        public override void Initialize()
        {
            Name = "CnCNetLoginWindow";
            ClientRectangle = new Rectangle(0, 0, 300, 220);
            BackgroundTexture = AssetLoader.LoadTextureUncached("logindialogbg.png");
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

            base.Initialize();

            tbPlayerName = FindChild<XNATextBox>(nameof(tbPlayerName));

            chkRememberMe = FindChild<XNAClientCheckBox>(nameof(chkRememberMe));
            chkRememberMe.CheckedChanged += ChkRememberMe_CheckedChanged;

            chkPersistentMode = FindChild<XNAClientCheckBox>(nameof(chkPersistentMode));
            chkPersistentMode.CheckedChanged += ChkPersistentMode_CheckedChanged;

            chkAutoConnect = FindChild<XNAClientCheckBox>(nameof(chkAutoConnect));

            FindChild<XNAClientButton>("btnConnect").LeftClick += BtnConnect_LeftClick;
            FindChild<XNAClientButton>("btnCancel").LeftClick += BtnCancel_LeftClick;

            CenterOnParent();

            UserINISettings.Instance.SettingsSaved += Instance_SettingsSaved;
        }

        protected override void SetUpChildControl(XNAControl child)
        {
            if (child.Name == nameof(tbPlayerName))
            {
                var playerNameTextBox = (XNATextBox)child;
                playerNameTextBox.MaximumTextLength = ClientConfiguration.Instance.MaxNameLength;
                playerNameTextBox.IMEDisabled = true; // Has no effect after the initialization
            }
        }

        private void Instance_SettingsSaved(object sender, EventArgs e)
        {
            tbPlayerName.Text = UserINISettings.Instance.PlayerName;
        }

        private void BtnCancel_LeftClick(object sender, EventArgs e)
        {
            Cancelled?.Invoke(this, EventArgs.Empty);
        }

        private void ChkRememberMe_CheckedChanged(object sender, EventArgs e)
        {
            CheckAutoConnectAllowance();
        }

        private void ChkPersistentMode_CheckedChanged(object sender, EventArgs e)
        {
            CheckAutoConnectAllowance();
        }

        private void CheckAutoConnectAllowance()
        {
            chkAutoConnect.AllowChecking = chkPersistentMode.Checked && chkRememberMe.Checked;
            if (!chkAutoConnect.AllowChecking)
                chkAutoConnect.Checked = false;
        }

        private void BtnConnect_LeftClick(object sender, EventArgs e)
        {
            NameValidationError validationError = NameValidator.IsNameValid(tbPlayerName.Text, out string errorMessage);

            if (validationError != NameValidationError.None)
            {
                XNAMessageBox.Show(WindowManager, "Invalid Player Name".L10N("Client:Main:InvalidPlayerName"), errorMessage);
                return;
            }

            ProgramConstants.PLAYERNAME = tbPlayerName.Text;

            UserINISettings.Instance.SkipConnectDialog.Value = chkRememberMe.Checked;
            UserINISettings.Instance.PersistentMode.Value = chkPersistentMode.Checked;
            UserINISettings.Instance.AutomaticCnCNetLogin.Value = chkAutoConnect.Checked;
            UserINISettings.Instance.PlayerName.Value = ProgramConstants.PLAYERNAME;

            UserINISettings.Instance.SaveSettings();

            Connect?.Invoke(this, EventArgs.Empty);
        }

        public void LoadSettings()
        {
            chkAutoConnect.Checked = UserINISettings.Instance.AutomaticCnCNetLogin;
            chkPersistentMode.Checked = UserINISettings.Instance.PersistentMode;
            chkRememberMe.Checked = UserINISettings.Instance.SkipConnectDialog;

            tbPlayerName.Text = UserINISettings.Instance.PlayerName;

            if (chkRememberMe.Checked)
                BtnConnect_LeftClick(this, EventArgs.Empty);
        }
    }
}
