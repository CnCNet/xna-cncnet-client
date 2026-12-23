using ClientCore.Extensions;
using ClientGUI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;

namespace DTAClient.DXGUI.Multiplayer.CnCNet
{
    /// <summary>
    /// A box that notifies users of new private messages,
    /// top-right of the game window.
    /// </summary>
    public class PrivateMessageNotificationBox : INItializableWindow
    {
        const double DOWN_TIME_WAIT_SECONDS = 4.0;
        const double DOWN_MOVEMENT_RATE = 2.0;
        const double UP_MOVEMENT_RATE = 2.0;

        public PrivateMessageNotificationBox(WindowManager windowManager) : base(windowManager)
        {
            downTimeWaitTime = TimeSpan.FromSeconds(DOWN_TIME_WAIT_SECONDS);
        }

        XNALabel lblSender;
        XNAPanel gameIconPanel;
        XNALabel lblMessage;

        TimeSpan downTime = TimeSpan.Zero;

        TimeSpan downTimeWaitTime;

        bool isDown = false;

        double locationY;

        public override void Initialize()
        {
            Name = "PrivateMessageNotificationBox";
            BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 196), 1, 1);
            ClientRectangle = new Rectangle(0, 0, 300, 100);

            base.Initialize();

            gameIconPanel = FindChild<XNAPanel>(nameof(gameIconPanel));
            lblSender = FindChild<XNALabel>(nameof(lblSender));
            lblMessage = FindChild<XNALabel>(nameof(lblMessage));

            locationY = -Height;
            Y = -Height;
        }

        public void Show(Texture2D gameIcon, string sender, string message)
        {
            Visible = true;
            Enabled = true;
            gameIconPanel.BackgroundTexture = gameIcon;
            lblSender.Text = sender + ":";
            lblMessage.Text = message;

            if (lblMessage.Right > Width)
            {
                while (lblMessage.Right > Width)
                {
                    lblMessage.Text = lblMessage.Text.SubstringSurrogateAware(0, lblMessage.Text.Length - 1);
                }

                if (lblMessage.Text.Length > 3)
                {
                    lblMessage.Text = lblMessage.Text.SubstringSurrogateAware(0, lblMessage.Text.Length - 3) + "...";
                }
            }

            downTime = TimeSpan.Zero;
            isDown = true;
        }

        public void Hide()
        {
            isDown = false;
            locationY = -Height;
            ClientRectangle = new Rectangle(X, (int)locationY,
                Width, Height);
            Visible = false;
            Enabled = false;
        }

        public override void Update(GameTime gameTime)
        {
            if (isDown)
            {
                if (locationY < 0)
                {
                    locationY += DOWN_MOVEMENT_RATE;
                    ClientRectangle = new Rectangle(X, (int)locationY,
                        Width, Height);
                }

                if (WindowManager.HasFocus)
                {
                    downTime += gameTime.ElapsedGameTime;
                    isDown = downTime < downTimeWaitTime;
                }
            }
            else
            {
                if (locationY > -Height)
                {
                    locationY -= UP_MOVEMENT_RATE;
                    ClientRectangle = new Rectangle(X, (int)locationY, Width, Height);
                }
                else
                {
                    Visible = false;
                    Enabled = false;
                }
            }

            base.Update(gameTime);
        }
    }
}
