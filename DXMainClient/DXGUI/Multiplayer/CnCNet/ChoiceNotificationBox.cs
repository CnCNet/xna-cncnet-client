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
    /// A box that allows users to make a choice,
    /// top-left of the game window.
    /// </summary>
    public class ChoiceNotificationBox : INItializableWindow
    {
        private const double DOWN_TIME_WAIT_SECONDS = 4.0;
        private const double DOWN_MOVEMENT_RATE = 2.0;
        private const double UP_MOVEMENT_RATE = 2.0;

        public ChoiceNotificationBox(WindowManager windowManager) : base(windowManager)
        {
            downTimeWaitTime = TimeSpan.FromSeconds(DOWN_TIME_WAIT_SECONDS);
        }

        public Action<ChoiceNotificationBox> AffirmativeClickedAction { get; set; }
        public Action<ChoiceNotificationBox> NegativeClickedAction { get; set; }

        private XNALabel lblHeader;
        private XNAPanel gameIconPanel;
        private XNALabel lblSender;
        private XNALabel lblChoiceText;
        private XNAClientButton affirmativeButton;
        private XNAClientButton negativeButton;

        private TimeSpan downTime = TimeSpan.Zero;

        private TimeSpan downTimeWaitTime;

        private bool isDown = false;

        private double locationY;

        public override void Initialize()
        {
            Name = nameof(ChoiceNotificationBox);
            BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 196), 1, 1);
            ClientRectangle = new Rectangle(0, 0, 300, 101);

            base.Initialize();

            lblHeader = FindChild<XNALabel>(nameof(lblHeader));
            gameIconPanel = FindChild<XNAPanel>(nameof(gameIconPanel));
            lblSender = FindChild<XNALabel>(nameof(lblSender));
            lblChoiceText = FindChild<XNALabel>(nameof(lblChoiceText));

            affirmativeButton = FindChild<XNAClientButton>(nameof(affirmativeButton));
            affirmativeButton.LeftClick += AffirmativeButton_LeftClick;

            negativeButton = FindChild<XNAClientButton>(nameof(negativeButton));
            negativeButton.LeftClick += NegativeButton_LeftClick;

            locationY = -Height;
            Y = -Height;
        }

        // a timeout of zero means the notification will never be automatically dismissed
        public void Show(
            string headerText,
            Texture2D gameIcon,
            string sender,
            string choiceText,
            string affirmativeText,
            string negativeText,
            int timeout = 0)
        {
            Enable();

            lblHeader.Text = headerText;
            gameIconPanel.BackgroundTexture = gameIcon;
            lblSender.Text = sender;
            lblChoiceText.Text = choiceText;
            affirmativeButton.Text = affirmativeText;
            negativeButton.Text = negativeText;

            // use the same clipping logic as the PM notification
            if (lblChoiceText.Width > Width)
            {
                while (lblChoiceText.Width > Width)
                {
                    lblChoiceText.Text = lblChoiceText.Text.SubstringSurrogateAware(0, lblChoiceText.Text.Length - 1);
                }
            }

            downTime = TimeSpan.Zero;
            isDown = true;

            downTimeWaitTime = TimeSpan.FromSeconds(timeout);
        }

        public void Hide()
        {
            isDown = false;
            locationY = -Height;
            ClientRectangle = new Rectangle(X, (int)locationY,
                Width, Height);
            Disable();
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

                    // only change our "down" state if we have a valid timeout
                    if (downTimeWaitTime != TimeSpan.Zero)
                    {
                        isDown = downTime < downTimeWaitTime;
                    }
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
                    // effectively delete ourselves when we've timed out
                    WindowManager.RemoveControl(this);
                }
            }

            base.Update(gameTime);
        }

        private void AffirmativeButton_LeftClick(object sender, EventArgs e)
        {
            AffirmativeClickedAction?.Invoke(this);
            WindowManager.RemoveControl(this);
        }

        private void NegativeButton_LeftClick(object sender, EventArgs e)
        {
            NegativeClickedAction?.Invoke(this);
            WindowManager.RemoveControl(this);
        }
    }
}
