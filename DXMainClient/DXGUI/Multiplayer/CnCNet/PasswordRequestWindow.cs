using ClientGUI;
using DTAClient.Domain.Multiplayer.CnCNet;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;

namespace DTAClient.DXGUI.Multiplayer.CnCNet
{
    internal class PasswordRequestWindow : INItializableWindow
    {
        public PasswordRequestWindow(WindowManager windowManager, PrivateMessagingWindow privateMessagingWindow) : base(windowManager)
        {
            this.privateMessagingWindow = privateMessagingWindow;
        }

        public event EventHandler<PasswordEventArgs> PasswordEntered;

        private XNATextBox tbPassword;

        private HostedCnCNetGame hostedGame;

        private PrivateMessagingWindow privateMessagingWindow;
        private bool pmWindowWasEnabled { get; set; }

        public override void Initialize()
        {
            Name = "PasswordRequestWindow";
            BackgroundTexture = AssetLoader.LoadTexture("passwordquerybg.png");
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

            base.Initialize();

            tbPassword = FindChild<XNATextBox>(nameof(tbPassword));
            FindChild<XNAClientButton>("btnPasswordOK").LeftClick += BtnOK_LeftClick;
            FindChild<XNAClientButton>("btnCancel").LeftClick += BtnCancel_LeftClick;

            CenterOnParent();

            EnabledChanged += PasswordRequestWindow_EnabledChanged;
            tbPassword.EnterPressed += TextBoxPassword_EnterPressed;
        }

        private void TextBoxPassword_EnterPressed(object sender, EventArgs eventArgs)
        {
            BtnOK_LeftClick(this, eventArgs);
        }

        private void PasswordRequestWindow_EnabledChanged(object sender, EventArgs e)
        {
            if (Enabled)
            {
                WindowManager.SelectedControl = tbPassword;
                if (!privateMessagingWindow.Enabled) return;
                pmWindowWasEnabled = true;
                privateMessagingWindow.Disable();
            } 
            else if(pmWindowWasEnabled)
            {
                privateMessagingWindow.Enable();
            }
        }

        private void BtnCancel_LeftClick(object sender, EventArgs e)
        {
            Disable();
        }

        private void BtnOK_LeftClick(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(tbPassword.Text))
                return;

            pmWindowWasEnabled = false;
            Disable();

            PasswordEntered?.Invoke(this, new PasswordEventArgs(tbPassword.Text, hostedGame));
            tbPassword.Text = string.Empty;
        }

        public void SetHostedGame(HostedCnCNetGame hostedGame)
        {
            this.hostedGame = hostedGame;
        }
    }

    public class PasswordEventArgs : EventArgs
    {
        public PasswordEventArgs(string password, HostedCnCNetGame hostedGame)
        {
            Password = password;
            HostedGame = hostedGame;
        }

        /// <summary>
        /// The password input by the user.
        /// </summary>
        public string Password { get; private set; }

        /// <summary>
        /// The game that the user is attempting to join.
        /// </summary>
        public HostedCnCNetGame HostedGame { get; private set; }
    }
}
