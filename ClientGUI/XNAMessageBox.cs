using System;

using Microsoft.Xna.Framework.Input;

using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace ClientGUI
{
    /// <summary>
    /// A generic message box with OK or Yes/No or OK/Cancel buttons.
    /// </summary>
    public class XNAMessageBox : INItializableWindow
    {
        /// <summary>
        /// Creates a new message box.
        /// </summary>
        /// <param name="windowManager">The window manager.</param>
        /// <param name="caption">The caption of the message box.</param>
        /// <param name="description">The actual message of the message box.</param>
        /// <param name="messageBoxButtons">Defines which buttons are available in the dialog.</param>
        public XNAMessageBox(WindowManager windowManager,
            string caption, string description, XNAMessageBoxButtons messageBoxButtons)
            : base(windowManager)
        {
            this.caption = caption;
            this.description = description;
            this.messageBoxButtons = messageBoxButtons;
        }

        /// <summary>
        /// The method that is called when the user clicks OK on the message box.
        /// </summary>
        public Action<XNAMessageBox> OKClickedAction { get; set; }

        /// <summary>
        /// The method that is called when the user clicks Yes on the message box.
        /// </summary>
        public Action<XNAMessageBox> YesClickedAction { get; set; }

        /// <summary>
        /// The method that is called when the user clicks No on the message box.
        /// </summary>
        public Action<XNAMessageBox> NoClickedAction { get; set; }

        /// <summary>
        /// The method that is called when the user clicks Cancel on the message box.
        /// </summary>
        public Action<XNAMessageBox> CancelClickedAction { get; set; }


        private string caption;
        private string description;
        private XNAMessageBoxButtons messageBoxButtons;

        public override void Initialize()
        {
            Name = "MessageBox";
            BackgroundTexture = AssetLoader.LoadTexture("msgboxform.png");
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

            base.Initialize();

            XNAButton btnOK = FindChild<XNAButton>("btnOK");
            btnOK.HotKey = Keys.Enter;

            XNAButton btnYes = FindChild<XNAButton>("btnYes");
            btnYes.LeftClick += BtnYes_LeftClick;
            btnYes.HotKey = Keys.Y;

            XNAButton btnNo = FindChild<XNAButton>("btnNo");
            btnNo.LeftClick += BtnNo_LeftClick;
            btnNo.HotKey = Keys.N;

            XNAButton btnCancel = FindChild<XNAButton>("btnCancel");
            btnCancel.LeftClick += BtnCancel_LeftClick;
            btnCancel.HotKey = Keys.C;

            if (messageBoxButtons == XNAMessageBoxButtons.OK)
            {
                btnOK.LeftClick += BtnOK_LeftClick;
                btnYes.Disable();
                btnNo.Disable();
                btnCancel.Disable();
            }
            else if (messageBoxButtons == XNAMessageBoxButtons.YesNo)
            {
                btnOK.Disable();
                btnCancel.Disable();
            }
            else // messageBoxButtons == XNAMessageBoxButtons.OKCancel
            {
                btnOK.LeftClick += BtnYes_LeftClick;
                btnOK.X = btnYes.X;
                btnYes.Disable();
                btnNo.Disable();
            }

            WindowManager.CenterControlOnScreen(this);
        }

        protected override void SetUpChildControl(XNAControl child)
        {
            switch (child.Name)
            {
                case "lblCaption":
                    child.Text = caption;
                    break;
                case "lblDescription":
                    child.Text = description;
                    break;
            }
        }

        private void BtnOK_LeftClick(object sender, EventArgs e)
        {
            Hide();
            OKClickedAction?.Invoke(this);
        }

        private void BtnYes_LeftClick(object sender, EventArgs e)
        {
            Hide();
            YesClickedAction?.Invoke(this);
        }

        private void BtnNo_LeftClick(object sender, EventArgs e)
        {
            Hide();
            NoClickedAction?.Invoke(this);
        }

        private void BtnCancel_LeftClick(object sender, EventArgs e)
        {
            Hide();
            CancelClickedAction?.Invoke(this);
        }

        private void Hide()
        {
            if (this.Parent != null)
                WindowManager.RemoveControl(this.Parent);
            else
                WindowManager.RemoveControl(this);
        }

        public void Show()
        {
            DarkeningPanel.AddAndInitializeWithControl(WindowManager, this);
        }

        #region Static Show methods

        /// <summary>
        /// Creates and displays a new message box with the specified caption and description.
        /// </summary>
        /// <param name="game">The game.</param>
        /// <param name="caption">The caption/header of the message box.</param>
        /// <param name="description">The description of the message box.</param>
        public static void Show(WindowManager windowManager, string caption, string description)
        {
            var panel = new DarkeningPanel(windowManager)
            {
                Focused = true
            };

            windowManager.AddAndInitializeControl(panel);

            var msgBox = new XNAMessageBox(windowManager,
                Renderer.GetSafeString(caption, 1), 
                Renderer.GetSafeString(description, 0), 
                XNAMessageBoxButtons.OK);

            panel.AddChild(msgBox);
            msgBox.OKClickedAction = MsgBox_OKClicked;
            windowManager.SelectedControl = null;
        }

        private static void MsgBox_OKClicked(XNAMessageBox messageBox)
        {
            var parent = (DarkeningPanel)messageBox.Parent;
            parent.Hide();
            parent.Hidden += Parent_Hidden;
        }

        /// <summary>
        /// Shows a message box with "Yes" and "No" being the user input options.
        /// </summary>
        /// <param name="windowManager">The WindowManager.</param>
        /// <param name="caption">The caption of the message box.</param>
        /// <param name="description">The description in the message box.</param>
        /// <returns>The XNAMessageBox instance that is created.</returns>
        public static XNAMessageBox ShowYesNoDialog(WindowManager windowManager, string caption, string description)
        {
            var panel = new DarkeningPanel(windowManager)
            {
                Focused = true
            };

            windowManager.AddAndInitializeControl(panel);

            var msgBox = new XNAMessageBox(windowManager,
                Renderer.GetSafeString(caption, 1),
                Renderer.GetSafeString(description, 0),
                XNAMessageBoxButtons.YesNo);

            panel.AddChild(msgBox);
            msgBox.YesClickedAction = MsgBox_YesClicked;
            msgBox.NoClickedAction = MsgBox_NoClicked;

            return msgBox;
        }

        private static void MsgBox_NoClicked(XNAMessageBox messageBox)
        {
            var parent = (DarkeningPanel)messageBox.Parent;
            parent.Hide();
            parent.Hidden += Parent_Hidden;
        }

        private static void MsgBox_YesClicked(XNAMessageBox messageBox)
        {
            var parent = (DarkeningPanel)messageBox.Parent;
            parent.Hide();
            parent.Hidden += Parent_Hidden;
        }

        private static void Parent_Hidden(object sender, EventArgs e)
        {
            var darkeningPanel = (DarkeningPanel)sender;

            darkeningPanel.WindowManager.RemoveControl(darkeningPanel);
            darkeningPanel.Hidden -= Parent_Hidden;
        }

        #endregion
    }

    public enum XNAMessageBoxButtons
    {
        OK,
        YesNo,
        OKCancel
    }
}
