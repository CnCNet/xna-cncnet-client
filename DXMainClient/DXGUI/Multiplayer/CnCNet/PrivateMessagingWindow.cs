using ClientCore;
using DTAClient.Domain.Multiplayer.CnCNet;
using ClientGUI;
using DTAClient.Online;
using DTAClient.Online.EventArguments;
using Microsoft.Xna.Framework.Graphics;
using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ClientCore.Settings;
using ClientCore.Extensions;
using ClientCore.Launch;
using SixLabors.ImageSharp;
using Color = Microsoft.Xna.Framework.Color;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace DTAClient.DXGUI.Multiplayer.CnCNet
{
    public class PrivateMessagingWindow : XNAWindow, ISwitchable
    {
        private const int MESSAGES_INDEX = 0;
        private const int FRIEND_LIST_VIEW_INDEX = 1;
        private const int ALL_PLAYERS_VIEW_INDEX = 2;
        private const int RECENT_PLAYERS_VIEW_INDEX = 3;

        private const int LB_USERS_WIDTH = 150;

        private readonly string DEFAULT_PLAYERS_TEXT = "PLAYERS:".L10N("Client:Main:Players");
        private readonly string RECENT_PLAYERS_TEXT = "RECENT PLAYERS:".L10N("Client:Main:RecentPlayers");

        private CnCNetUserData cncnetUserData;
        private readonly PrivateMessageHandler privateMessageHandler;

        public PrivateMessagingWindow(
            WindowManager windowManager,
            CnCNetManager connectionManager,
            GameCollection gameCollection,
            CnCNetUserData cncnetUserData,
            PrivateMessageHandler privateMessageHandler
        ) : base(windowManager)
        {
            this.gameCollection = gameCollection;
            this.connectionManager = connectionManager;
            this.cncnetUserData = cncnetUserData;
            this.privateMessageHandler = privateMessageHandler;
        }

        private XNALabel lblPrivateMessaging;

        private XNAClientTabControl tabControl;

        private XNALabel lblPlayers;
        private XNAListBox lbUserList;
        private RecentPlayerTable mclbRecentPlayerList;

        private XNALabel lblMessages;
        private ChatListBox lbMessages;

        private XNATextBox tbMessageInput;

        private XNAClientButton btnBlockUser;

        private readonly string BLOCK_USER = "Block User".L10N("Client:Main:BlockUser");
        private readonly string UNBLOCK_USER = "Unblock User".L10N("Client:Main:UnblockUser");
        private readonly string USER_BLOCKED = "{0} has been blocked.".L10N("Client:Main:UserBlocked");
        private readonly string USER_UNBLOCKED = "{0} has been unblocked.".L10N("Client:Main:UserUnblocked");

        /// <summary>
        /// Users for which a WHOIS request to resolve their ident is pending,
        /// so that multiple rapid clicks on the block button can't double-toggle.
        /// </summary>
        private readonly Dictionary<string, EventHandler<WhoEventArgs>> pendingWhoIsUsers =
            new Dictionary<string, EventHandler<WhoEventArgs>>(StringComparer.OrdinalIgnoreCase);

        private GlobalContextMenu globalContextMenu;

        private CnCNetManager connectionManager;

        private GameCollection gameCollection;

        private Texture2D unknownGameIcon;
        private Texture2D adminGameIcon;

        private Color personalMessageColor;
        private Color otherUserMessageColor;

        private string lastReceivedPMSender;
        private string lastConversationPartner;

        /// <summary>
        /// Holds the users that the local user has had conversations with
        /// during this client session.
        /// </summary>
        private List<PrivateMessageUser> privateMessageUsers = new List<PrivateMessageUser>();

        private PrivateMessageNotificationBox notificationBox;

        private EnhancedSoundEffect sndPrivateMessageSound;
        private EnhancedSoundEffect sndMessageSound;

        /// <summary>
        /// Because the user cannot view PMs during a game, we store the latest
        /// PM received during a game in this variable and display it when the
        /// user has returned from the game.
        /// </summary>
        private PrivateMessage pmReceivedDuringGame;

        // These are used by the "invite to game" feature in the
        // context menu and are kept up-to-date by the lobby
        private string inviteChannelName;
        private string inviteGameName;
        private string inviteChannelPassword;

        private Action<IRCUser, IMessageView> JoinUserAction;

        public override void Initialize()
        {
            Name = nameof(PrivateMessagingWindow);
            ClientRectangle = new Rectangle(0, 0, 600, 600);
            BackgroundTexture = AssetLoader.LoadTextureUncached("privatemessagebg.png");

            var assembly = Assembly.GetAssembly(typeof(GameCollection));
            using Stream unknownIconStream = assembly.GetManifestResourceStream("DTAClient.Icons.unknownicon.png");
            using Stream cncnetIconStream = assembly.GetManifestResourceStream("DTAClient.Icons.cncneticon.png");

            unknownGameIcon = AssetLoader.TextureFromImage(Image.Load(unknownIconStream));
            adminGameIcon = AssetLoader.TextureFromImage(Image.Load(cncnetIconStream));

            personalMessageColor = AssetLoader.GetColorFromString(ClientConfiguration.Instance.SentPMColor);
            otherUserMessageColor = AssetLoader.GetColorFromString(ClientConfiguration.Instance.ReceivedPMColor);

            lblPrivateMessaging = new XNALabel(WindowManager);
            lblPrivateMessaging.Name = nameof(lblPrivateMessaging);
            lblPrivateMessaging.FontIndex = 1;
            lblPrivateMessaging.Text = "PRIVATE MESSAGING".L10N("Client:Main:PMLabel");

            AddChild(lblPrivateMessaging);
            lblPrivateMessaging.CenterOnParent();
            lblPrivateMessaging.ClientRectangle = new Rectangle(
                lblPrivateMessaging.X, 12,
                lblPrivateMessaging.Width,
                lblPrivateMessaging.Height);

            tabControl = new XNAClientTabControl(WindowManager);
            tabControl.Name = nameof(tabControl);
            tabControl.ClientRectangle = new Rectangle(34, 50, 0, 0);
            tabControl.ClickSound = new EnhancedSoundEffect("button.wav");
            tabControl.FontIndex = 1;
            tabControl.AddTab("Messages".L10N("Client:Main:MessagesTab"), UIDesignConstants.BUTTON_WIDTH_133);
            tabControl.AddTab("Friend List".L10N("Client:Main:FriendListTab"), UIDesignConstants.BUTTON_WIDTH_133);
            tabControl.AddTab("All Players".L10N("Client:Main:AllPlayersTab"), UIDesignConstants.BUTTON_WIDTH_133);
            tabControl.AddTab("Recent Players".L10N("Client:Main:RecentPlayersTab"), UIDesignConstants.BUTTON_WIDTH_133);
            tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;

            lblPlayers = new XNALabel(WindowManager);
            lblPlayers.Name = nameof(lblPlayers);
            lblPlayers.ClientRectangle = new Rectangle(12, tabControl.Bottom + 24, 0, 0);
            lblPlayers.FontIndex = 1;
            lblPlayers.Text = DEFAULT_PLAYERS_TEXT;

            lbUserList = new XNAListBox(WindowManager);
            lbUserList.Name = nameof(lbUserList);
            lbUserList.ClientRectangle = new Rectangle(lblPlayers.X,
                lblPlayers.Bottom + 6,
                LB_USERS_WIDTH, Height - lblPlayers.Bottom - 18);
            lbUserList.RightClick += LbUserList_RightClick;
            lbUserList.SelectedIndexChanged += LbUserList_SelectedIndexChanged;
            lbUserList.BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 128), 1, 1);
            lbUserList.PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.STRETCHED;
            lbUserList.DoubleLeftClick += UserList_LeftDoubleClick;

            lblMessages = new XNALabel(WindowManager);
            lblMessages.Name = nameof(lblMessages);
            lblMessages.ClientRectangle = new Rectangle(lbUserList.Right + 12,
                lblPlayers.Y, 0, 0);
            lblMessages.FontIndex = 1;
            lblMessages.Text = "MESSAGES:".L10N("Client:Main:Messages");

            lbMessages = new ChatListBox(WindowManager);
            lbMessages.Name = nameof(lbMessages);
            lbMessages.ClientRectangle = new Rectangle(lblMessages.X,
                lbUserList.Y,
                Width - lblMessages.X - 12,
                lbUserList.Height - 25);
            lbMessages.BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 128), 1, 1);
            lbMessages.PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.STRETCHED;
            lbMessages.RightClick += ChatListBox_RightClick;

            tbMessageInput = new XNATextBox(WindowManager);
            tbMessageInput.Name = nameof(tbMessageInput);
            tbMessageInput.ClientRectangle = new Rectangle(lbMessages.X,
                lbMessages.Bottom + 6, lbMessages.Width, 19);
            tbMessageInput.EnterPressed += TbMessageInput_EnterPressed;
            tbMessageInput.MaximumTextLength = 200;
            tbMessageInput.Enabled = false;

            btnBlockUser = new XNAClientButton(WindowManager);
            btnBlockUser.Name = nameof(btnBlockUser);
            btnBlockUser.ClientRectangle = new Rectangle(
                lbMessages.Right - UIDesignConstants.BUTTON_WIDTH_121,
                lbMessages.Y - UIDesignConstants.BUTTON_HEIGHT,
                UIDesignConstants.BUTTON_WIDTH_121,
                UIDesignConstants.BUTTON_HEIGHT);
            btnBlockUser.Text = BLOCK_USER;
            btnBlockUser.LeftClick += BtnBlockUser_LeftClick;

            mclbRecentPlayerList = new RecentPlayerTable(WindowManager, connectionManager);
            mclbRecentPlayerList.ClientRectangle = new Rectangle(lbUserList.X, lbUserList.Y, lbMessages.Right - lbUserList.X, lbUserList.Height);
            mclbRecentPlayerList.PlayerRightClick += RecentPlayersList_RightClick;
            mclbRecentPlayerList.Disable();

            globalContextMenu = new GlobalContextMenu(WindowManager, connectionManager, cncnetUserData, this);
            globalContextMenu.JoinEvent += PlayerContextMenu_JoinUser;

            notificationBox = new PrivateMessageNotificationBox(WindowManager);
            notificationBox.Enabled = false;
            notificationBox.Visible = false;
            notificationBox.LeftClick += NotificationBox_LeftClick;

            AddChild(tabControl);
            AddChild(lblPlayers);
            AddChild(lbUserList);
            AddChild(lblMessages);
            AddChild(lbMessages);
            AddChild(tbMessageInput);
            AddChild(btnBlockUser);
            AddChild(mclbRecentPlayerList);
            AddChild(globalContextMenu);
            WindowManager.AddAndInitializeControl(notificationBox);

            base.Initialize();

            CenterOnParent();

            tabControl.SelectedTabIndex = MESSAGES_INDEX;

            privateMessageHandler.PrivateMessageReceived += PrivateMessageHandler_PrivateMessageReceived;
            connectionManager.UserAdded += ConnectionManager_UserAdded;
            connectionManager.UserRemoved += ConnectionManager_UserRemoved;
            connectionManager.UserGameIndexUpdated += ConnectionManager_UserGameIndexUpdated;

            sndMessageSound = new EnhancedSoundEffect("message.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundMessageCooldown);

            sndPrivateMessageSound = new EnhancedSoundEffect("pm.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundPrivateMessageCooldown);

            sndMessageSound.Enabled = UserINISettings.Instance.MessageSound;

            GameSessionManager.GameExited += SharedUILogic_GameProcessExited;
        }

        private void ChatListBox_RightClick(object sender, EventArgs e)
        {
            if (lbMessages.HoveredIndex < 0 || lbMessages.HoveredIndex >= lbMessages.Items.Count)
                return;

            lbMessages.SelectedIndex = lbMessages.HoveredIndex;
            var chatMessage = lbMessages.SelectedItem.Tag as ChatMessage;
            if (chatMessage == null)
                return;

            globalContextMenu.Show(chatMessage, GetCursorPoint());
        }

        private void UserList_LeftDoubleClick(object sender, EventArgs e)
        {
            if (lbUserList.SelectedItem != null)
                tabControl.SelectedTabIndex = MESSAGES_INDEX;
        }

        private void RecentPlayersList_RightClick(object sender, RecentPlayerTableRightClickEventArgs e)
            => globalContextMenu.Show(e.IrcUser, GetCursorPoint());

        private void ConnectionManager_UserGameIndexUpdated(object sender, UserEventArgs e)
        {
            var userItem = FindItemForName(e.User.Name);

            if (userItem != null)
                userItem.Texture = GetUserTexture(e.User);
        }

        private void ConnectionManager_UserRemoved(object sender, UserNameIndexEventArgs e)
        {
            CancelPendingWhoIs(e.UserName);

            var pmUser = privateMessageUsers.Find(pmsgUser => pmsgUser.IrcUser.Name == e.UserName);
            ChatMessage leaveMessage = null;

            if (pmUser != null)
            {
                leaveMessage = new ChatMessage(Color.White,
                    string.Format("{0} is now offline.".L10N("Client:Main:PlayerOffline"), e.UserName));
                pmUser.Messages.Add(leaveMessage);
            }

            if (tabControl.SelectedTabIndex == ALL_PLAYERS_VIEW_INDEX)
            {
                if (e.UserIndex >= lbUserList.Items.Count || e.UserIndex < 0)
                    return;

                if (e.UserIndex == lbUserList.SelectedIndex)
                {
                    lbUserList.SelectedIndex = -1;
                }
                else if (e.UserIndex < lbUserList.SelectedIndex)
                {
                    lbUserList.SelectedIndexChanged -= LbUserList_SelectedIndexChanged;
                    lbUserList.SelectedIndex--;
                    lbUserList.SelectedIndexChanged += LbUserList_SelectedIndexChanged;
                }

                lbUserList.Items.RemoveAt(e.UserIndex);
            }
            else
            {
                XNAListBoxItem lbItem = FindItemForName(e.UserName);

                if (lbItem != null)
                {
                    lbItem.TextColor = UISettings.ActiveSettings.DisabledItemColor;
                    lbItem.Texture = null;
                    lbItem.Tag = null;

                    if (lbItem == lbUserList.SelectedItem && leaveMessage != null)
                    {
                        tbMessageInput.Enabled = false;
                        lbMessages.AddMessage(leaveMessage);
                    }
                }
            }
        }

        private void ConnectionManager_UserAdded(object sender, UserEventArgs e)
        {
            var pmUser = privateMessageUsers.Find(pmsgUser => pmsgUser.IrcUser.Name == e.User.Name);

            ChatMessage joinMessage = null;

            if (pmUser != null)
            {
                joinMessage = new ChatMessage(string.Format("{0} is now online.".L10N("Client:Main:PlayerOnline"), e.User.Name));
                pmUser.Messages.Add(joinMessage);
            }

            if (tabControl.SelectedTabIndex == ALL_PLAYERS_VIEW_INDEX)
            {
                RefreshAllUsers();
            }
            else // if (tabControl.SelectedTabIndex == 0 or 1)
            {
                XNAListBoxItem lbItem = FindItemForName(e.User.Name);

                if (lbItem != null)
                {
                    lbItem.Tag = e.User;
                    lbItem.Texture = GetUserTexture(e.User);

                    if (lbItem == lbUserList.SelectedItem)
                    {
                        tbMessageInput.Enabled = !IsUserBlocked(e.User);
                        UpdateBlockUserButton();

                        if (joinMessage != null)
                            lbMessages.AddMessage(joinMessage);
                    }
                }
            }
        }

        private void RefreshAllUsers()
        {
            lbUserList.SelectedIndexChanged -= LbUserList_SelectedIndexChanged;

            string selectedUserName = string.Empty;

            var selectedItem = lbUserList.SelectedItem;
            if (selectedItem != null)
                selectedUserName = selectedItem.Text;

            lbUserList.Clear();

            foreach (var ircUser in connectionManager.UserList)
            {
                var item = new XNAListBoxItem(ircUser.Name);
                item.Tag = ircUser;
                item.Texture = GetUserTexture(ircUser);
                lbUserList.AddItem(item);
            }

            lbUserList.SelectedIndex = FindItemIndexForName(selectedUserName);

            if (lbUserList.SelectedIndex == -1)
            {
                // If we previously had an user selected and they now went offline,
                // clear the messages and message input
                tbMessageInput.Text = string.Empty;
                tbMessageInput.Enabled = false;
                lbMessages.Clear();
                lbMessages.SelectedIndex = -1;
                lbMessages.TopIndex = 0;
            }

            lbUserList.SelectedIndexChanged += LbUserList_SelectedIndexChanged;
            UpdateBlockUserButton();
        }

        public void SetInviteChannelInfo(string channelName, string gameName, string channelPassword)
        {
            inviteChannelName = channelName;
            inviteGameName = gameName;
            inviteChannelPassword = channelPassword;
        }

        public void ClearInviteChannelInfo() => SetInviteChannelInfo(string.Empty, string.Empty, string.Empty);

        private void NotificationBox_LeftClick(object sender, EventArgs e) => SwitchOn();

        private void LbUserList_RightClick(object sender, EventArgs e)
        {
            lbUserList.SelectedIndex = lbUserList.HoveredIndex;
            var ircUser = (IRCUser)lbUserList.SelectedItem?.Tag;
            if (ircUser == null)
                return;

            globalContextMenu.Show(new GlobalContextMenuData()
            {
                IrcUser = ircUser,
                inviteChannelName = inviteChannelName,
                inviteChannelPassword = inviteChannelPassword,
                inviteGameName = inviteGameName
            }, GetCursorPoint());
        }

        private void PlayerContextMenu_JoinUser(object sender, JoinUserEventArgs args)
        {
            if (tabControl.SelectedTabIndex == RECENT_PLAYERS_VIEW_INDEX)
                JoinUserAction(args.IrcUser, new RecentPlayerMessageView(WindowManager));
            else
                JoinUserAction(args.IrcUser, lbMessages);
        }

        private void SharedUILogic_GameProcessExited() =>
            WindowManager.AddCallback(new Action(HandleGameProcessExited), null);

        private void HandleGameProcessExited()
        {
            if (pmReceivedDuringGame != null)
            {
                ShowNotification(pmReceivedDuringGame.User, pmReceivedDuringGame.Message);
                pmReceivedDuringGame = null;
            }
        }

        private bool IsPlayerOnline(string playerName) => !string.IsNullOrEmpty(playerName) && connectionManager.UserList.FirstOrDefault(u => u.Name == playerName) != null;

        private bool IsUserBlocked(IRCUser ircUser) =>
            ircUser != null && !string.IsNullOrEmpty(ircUser.Ident) && cncnetUserData.IsIgnored(ircUser.Ident);

        private void UpdateBlockUserButton()
        {
            var ircUser = (IRCUser)lbUserList.SelectedItem?.Tag;

            btnBlockUser.Enabled = ircUser != null &&
                (!string.IsNullOrEmpty(ircUser.Ident) || IsPlayerOnline(ircUser.Name));

            if (ircUser == null || string.IsNullOrEmpty(ircUser.Ident))
            {
                btnBlockUser.Text = BLOCK_USER;
                return;
            }

            btnBlockUser.Text = cncnetUserData.IsIgnored(ircUser.Ident) ? UNBLOCK_USER : BLOCK_USER;
        }

        private void BtnBlockUser_LeftClick(object sender, EventArgs e)
        {
            var ircUser = (IRCUser)lbUserList.SelectedItem?.Tag;
            if (ircUser == null)
                return;

            if (!string.IsNullOrEmpty(ircUser.Ident))
            {
                ToggleIgnoreUserAndNotify(ircUser, ircUser.Ident);
                return;
            }

            if (pendingWhoIsUsers.ContainsKey(ircUser.Name))
                return;

            EventHandler<WhoEventArgs> whoIsReply = (whoSender, whoEventargs) =>
            {
                if (!string.Equals(whoEventargs.UserName, ircUser.Name, StringComparison.OrdinalIgnoreCase))
                    return;

                CancelPendingWhoIs(ircUser.Name);

                if (!string.IsNullOrEmpty(whoEventargs.Ident))
                {
                    ircUser.Ident = whoEventargs.Ident;
                    ToggleIgnoreUserAndNotify(ircUser, whoEventargs.Ident);
                }
            };

            pendingWhoIsUsers.Add(ircUser.Name, whoIsReply);
            connectionManager.WhoReplyReceived += whoIsReply;
            connectionManager.SendWhoIsMessage(ircUser.Name);
        }

        private void CancelPendingWhoIs(string userName)
        {
            if (string.IsNullOrEmpty(userName))
                return;

            if (pendingWhoIsUsers.TryGetValue(userName, out EventHandler<WhoEventArgs> whoIsReply))
            {
                connectionManager.WhoReplyReceived -= whoIsReply;
                pendingWhoIsUsers.Remove(userName);
            }
        }

        private void ToggleIgnoreUserAndNotify(IRCUser ircUser, string ident)
        {
            bool isBlocked = !cncnetUserData.IsIgnored(ident);
            cncnetUserData.ToggleIgnoreUser(ident);
            ircUser.IsIgnored = isBlocked;

            ChatMessage systemMessage = new ChatMessage(string.Format(
                isBlocked ? USER_BLOCKED : USER_UNBLOCKED, ircUser.Name));

            PrivateMessageUser pmUser = privateMessageUsers.Find(u => u.IrcUser.Name == ircUser.Name);
            if (pmUser != null)
                pmUser.Messages.Add(systemMessage);

            if (ReferenceEquals(lbUserList.SelectedItem?.Tag, ircUser))
            {
                lbMessages.AddMessage(systemMessage);
                tbMessageInput.Enabled = IsPlayerOnline(ircUser.Name) && !isBlocked;
            }

            UpdateBlockUserButton();
        }

        private void PrivateMessageHandler_PrivateMessageReceived(object sender, PrivateMessageEventArgs e)
        {
            if (UserINISettings.Instance.AllowPrivateMessagesFromState == (int)AllowPrivateMessagesFromEnum.None)
                return;

            bool isFriend = cncnetUserData.IsFriend(e.Sender);

            if (UserINISettings.Instance.AllowPrivateMessagesFromState == (int)AllowPrivateMessagesFromEnum.Friends && !isFriend)
                return;

            // Exclude messages from users not in the current channel
            if (!isFriend &&
                UserINISettings.Instance.AllowPrivateMessagesFromState != (int)AllowPrivateMessagesFromEnum.All &&
                connectionManager.MainChannel.Users.Find(e.Sender) == null)
                return;

            PrivateMessageUser pmUser = privateMessageUsers.Find(u => u.IrcUser.Name == e.Sender);

            if (pmUser == null)
            {
                pmUser = new PrivateMessageUser(e.ircUser);
                privateMessageUsers.Add(pmUser);

                if (tabControl.SelectedTabIndex == MESSAGES_INDEX)
                {
                    string selecterUserName = string.Empty;

                    if (lbUserList.SelectedItem != null)
                        selecterUserName = lbUserList.SelectedItem.Text;

                    lbUserList.Clear();
                    privateMessageUsers.ForEach(pmsgUser => AddPlayerToList(pmsgUser.IrcUser,
                        IsPlayerOnline(pmsgUser.IrcUser.Name)));

                    lbUserList.SelectedIndex = FindItemIndexForName(selecterUserName);
                }
            }

            ChatMessage message = new ChatMessage(e.Sender, otherUserMessageColor, DateTime.Now, e.Message);

            pmUser.Messages.Add(message);

            lastReceivedPMSender = e.Sender;
            lastConversationPartner = e.Sender;

            if (!Visible)
            {
                HandleNotification(pmUser.IrcUser, e.Message);

                if (lbUserList.SelectedItem == null || lbUserList.SelectedItem.Text != e.Sender)
                    return;
            }
            else if (lbUserList.SelectedItem == null || lbUserList.SelectedItem.Text != e.Sender)
            {
                HandleNotification(pmUser.IrcUser, e.Message);
                return;
            }

            lbMessages.AddMessage(message);
            if (sndMessageSound != null)
                sndMessageSound.Play();
        }

        /// <summary>
        /// Displays a PM message if the user is not in-game, and queues
        /// it to be displayed after the game if the user is in-game.
        /// </summary>
        /// <param name="ircUser">The sender of the private message.</param>
        /// <param name="message">The contents of the private message.</param>
        private void HandleNotification(IRCUser ircUser, string message)
        {
            if (!ProgramConstants.IsInGame)
            {
                ShowNotification(ircUser, message);
            }
            else
                pmReceivedDuringGame = new PrivateMessage(ircUser, message);
        }

        private void ShowNotification(IRCUser ircUser, string message)
        {
            if (!UserINISettings.Instance.DisablePrivateMessagePopups)
                notificationBox.Show(GetUserTexture(ircUser), ircUser.Name, message);
            else
                privateMessageHandler.IncrementUnreadMessageCount();

            if (sndPrivateMessageSound != null)
                sndPrivateMessageSound.Play();
        }

        private Predicate<XNAListBoxItem> MatchItemForName(string userName) => item => ((IRCUser)item.Tag)?.Name == userName;

        private XNAListBoxItem FindItemForName(string userName) => lbUserList.Items.Find(MatchItemForName(userName));

        private int FindItemIndexForName(string userName) => lbUserList.Items.FindIndex(MatchItemForName(userName));

        private void TbMessageInput_EnterPressed(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(tbMessageInput.Text))
                return;

            if (lbUserList.SelectedItem == null)
                return;

            string userName = lbUserList.SelectedItem.Text;

            connectionManager.SendCustomMessage(new QueuedMessage("PRIVMSG " + userName + " :" + tbMessageInput.Text,
                QueuedMessageType.CHAT_MESSAGE, 0));

            PrivateMessageUser pmUser = privateMessageUsers.Find(u => u.IrcUser.Name == userName);
            if (pmUser == null)
            {
                IRCUser iu = connectionManager.UserList.FirstOrDefault(u => u.Name == userName);

                if (iu == null)
                {
                    Logger.Log("Null IRCUser in private messaging?");
                    return;
                }

                pmUser = new PrivateMessageUser(iu);
                privateMessageUsers.Add(pmUser);
            }

            ChatMessage sentMessage = new ChatMessage(ProgramConstants.PLAYERNAME,
                personalMessageColor, DateTime.Now, tbMessageInput.Text);

            pmUser.Messages.Add(sentMessage);

            lbMessages.AddMessage(sentMessage);
            if (sndMessageSound != null)
                sndMessageSound.Play();

            lastConversationPartner = userName;

            if (tabControl.SelectedTabIndex != MESSAGES_INDEX)
            {
                tabControl.SelectedTabIndex = MESSAGES_INDEX;
                lbUserList.SelectedIndex = FindItemIndexForName(userName);
            }

            tbMessageInput.Text = string.Empty;
        }

        private void LbUserList_SelectedIndexChanged(object sender, EventArgs e)
        {
            lbMessages.Clear();
            lbMessages.SelectedIndex = -1;
            lbMessages.TopIndex = 0;
            tbMessageInput.Text = string.Empty;

            if (lbUserList.SelectedItem == null)
            {
                tbMessageInput.Enabled = false;
                return;
            }

            var ircUser = (IRCUser)lbUserList.SelectedItem.Tag;
            tbMessageInput.Enabled = IsPlayerOnline(ircUser?.Name) && !IsUserBlocked(ircUser);
            UpdateBlockUserButton();

            var pmUser = privateMessageUsers.Find(u =>
                u.IrcUser.Name == lbUserList.SelectedItem.Text);

            if (pmUser == null)
            {
                return;
            }

            foreach (ChatMessage message in pmUser.Messages)
            {
                lbMessages.AddMessage(message);
            }

            lbMessages.ScrollToBottom();
        }

        private void MessagesTabSelected()
        {
            ShowRecentPlayers(false);
            var _privateMessageUsers = privateMessageUsers.Select(pMsgUser =>
                new
                {
                    ircUser = pMsgUser.IrcUser,
                    isFriend = cncnetUserData.FriendList.Contains(pMsgUser.IrcUser.Name),
                    isOnline = connectionManager.UserList.Any(u => u.Name == pMsgUser.IrcUser.Name)
                });

            var sortedPrivateMessageUsers = _privateMessageUsers
                .OrderBy(pMsgUser => !pMsgUser.isOnline)
                .ThenBy(pMsgUser => !pMsgUser.isFriend)
                .ThenBy(pMsguser => pMsguser.ircUser.Name);

            foreach (var pMsgUser in sortedPrivateMessageUsers)
                AddPlayerToList(pMsgUser.ircUser, pMsgUser.isOnline);
        }

        private void FriendsListTabSelected()
        {
            ShowRecentPlayers(false);
            var friends = cncnetUserData.FriendList.Select(friendName =>
            {
                var ircUser = connectionManager.UserList.FirstOrDefault(u => u.Name == friendName);

                return new
                {
                    ircUser = ircUser ?? new IRCUser(friendName),
                    isOnline = ircUser != null
                };
            });

            friends
                .OrderBy(friend => !friend.isOnline)
                .ThenBy(friend => friend.ircUser.Name)
                .ToList()
                .ForEach(friend => AddPlayerToList(friend.ircUser, friend.isOnline));
        }

        private void RecentPlayersTabSelected()
        {
            ShowRecentPlayers(true);
            var recentPlayers = cncnetUserData.RecentList.OrderByDescending(rp => rp.GameTime);
            mclbRecentPlayerList.ClearItems();

            foreach (RecentPlayer recentPlayer in recentPlayers)
                mclbRecentPlayerList.AddRecentPlayer(recentPlayer);
        }

        private void AllPlayersTabSelected()
        {
            ShowRecentPlayers(false);

            foreach (var user in connectionManager.UserList)
                AddPlayerToList(user, true);
        }

        private void ShowRecentPlayers(bool show)
        {
            if (show)
            {
                lbMessages.Disable();
                tbMessageInput.Disable();
                lblMessages.Disable();
                lbUserList.Disable();
                btnBlockUser.Disable();
                lblPlayers.Text = RECENT_PLAYERS_TEXT;
                mclbRecentPlayerList.Enable();
            }
            else
            {
                lbMessages.Enable();
                tbMessageInput.Enable();
                lblMessages.Enable();
                lbUserList.Enable();
                lblPlayers.Text = DEFAULT_PLAYERS_TEXT;
                mclbRecentPlayerList.Disable();
                UpdateBlockUserButton();
            }
        }

        private void TabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            lbMessages.Clear();
            lbMessages.SelectedIndex = -1;
            lbMessages.TopIndex = 0;
            lbUserList.Clear();
            lbUserList.SelectedIndex = -1;
            lbUserList.TopIndex = 0;
            tbMessageInput.Text = string.Empty;

            switch (tabControl.SelectedTabIndex)
            {
                case MESSAGES_INDEX:
                    MessagesTabSelected();
                    break;
                case FRIEND_LIST_VIEW_INDEX:
                    FriendsListTabSelected();
                    break;
                case ALL_PLAYERS_VIEW_INDEX:
                    AllPlayersTabSelected();
                    break;
                case RECENT_PLAYERS_VIEW_INDEX:
                    RecentPlayersTabSelected();
                    break;
            }
        }

        private void AddPlayerToList(IRCUser user, bool isOnline, string label = null)
        {
            XNAListBoxItem lbItem = new XNAListBoxItem();
            lbItem.Text = label ?? user.Name;

            lbItem.TextColor = isOnline ?
                UISettings.ActiveSettings.AltColor : UISettings.ActiveSettings.DisabledItemColor;
            lbItem.Tag = user;
            lbItem.Texture = isOnline ? GetUserTexture(user) : null;

            lbUserList.AddItem(lbItem);
        }

        private Texture2D GetUserTexture(IRCUser user)
        {
            if (user.GameID < 0 || user.GameID >= gameCollection.GameList.Count)
                return unknownGameIcon;
            else
                return gameCollection.GameList[user.GameID].Texture;
        }

        /// <summary>
        /// Prepares a recipient for sending a private message.
        /// </summary>
        /// <param name="name"></param>
        public void InitPM(string name)
        {
            Visible = true;
            Enabled = true;

            // Check if we've already talked with the user during this session
            // and if so, open the old conversation
            int pmUserIndex = privateMessageUsers.FindIndex(
                pmUser => pmUser.IrcUser.Name == name);

            if (pmUserIndex > -1)
            {
                tabControl.SelectedTabIndex = MESSAGES_INDEX;
                lbUserList.SelectedIndex = FindItemIndexForName(name);
                WindowManager.SelectedControl = tbMessageInput;
                return;
            }

            if (cncnetUserData.IsFriend(name))
            {
                // If we haven't talked with the user, check if they are a friend and if so,
                // let's enter the friend list and talk to them there
                tabControl.SelectedTabIndex = FRIEND_LIST_VIEW_INDEX;
            }
            else
            {
                // If the user isn't a friend, switch to the "all players" view and
                // open the conversation there
                tabControl.SelectedTabIndex = ALL_PLAYERS_VIEW_INDEX;
            }

            lbUserList.SelectedIndex = FindItemIndexForName(name);

            if (lbUserList.SelectedIndex > -1)
            {
                WindowManager.SelectedControl = tbMessageInput;

                lbUserList.TopIndex = lbUserList.SelectedIndex > -1 ? lbUserList.SelectedIndex : 0;
            }

            if (lbUserList.LastIndex - lbUserList.TopIndex < lbUserList.NumberOfLinesOnList - 1)
                lbUserList.ScrollToBottom();
        }

        public void SwitchOn()
        {
            tabControl.SelectedTabIndex = MESSAGES_INDEX;
            notificationBox.Hide();

            WindowManager.SelectedControl = null;
            privateMessageHandler.ResetUnreadMessageCount();

            if (Visible)
            {
                if (!string.IsNullOrEmpty(lastReceivedPMSender))
                {
                    int index = FindItemIndexForName(lastReceivedPMSender);

                    if (index > -1)
                        lbUserList.SelectedIndex = index;
                }
            }
            else
            {
                Enable();

                if (!string.IsNullOrEmpty(lastConversationPartner))
                {
                    int index = FindItemIndexForName(lastConversationPartner);

                    if (index > -1)
                    {
                        lbUserList.SelectedIndex = index;
                        WindowManager.SelectedControl = tbMessageInput;
                    }
                }
            }
        }

        public void SetJoinUserAction(Action<IRCUser, IMessageView> joinUserAction)
        {
            JoinUserAction = joinUserAction;
        }

        public void SwitchOff() => Disable();

        public string GetSwitchName() => "Private Messaging".L10N("Client:Main:PrivateMessaging");

        /// <summary>
        /// A class for storing a private message in memory.
        /// </summary>
        class PrivateMessage
        {
            public PrivateMessage(IRCUser user, string message)
            {
                User = user;
                Message = message;
            }

            public IRCUser User;
            public string Message;
        }

        class RecentPlayerMessageView : IMessageView
        {
            private readonly WindowManager windowManager;

            public RecentPlayerMessageView(WindowManager windowManager)
            {
                this.windowManager = windowManager;
            }

            public void AddMessage(ChatMessage message)
                => XNAMessageBox.Show(windowManager, "Message".L10N("Client:Main:MessageTitle"), message.Message);
        }
    }
}
