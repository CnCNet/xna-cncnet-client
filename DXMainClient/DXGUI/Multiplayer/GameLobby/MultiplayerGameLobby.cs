using System;
using System.Collections.Generic;
using System.Linq;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using Microsoft.Xna.Framework;
using ClientCore;
using System.IO;
using Rampastring.Tools;
using ClientCore.Statistics;
using DTAClient.DXGUI.Generic;
using DTAClient.Domain.Multiplayer;
using ClientGUI;
using System.Text;
using DTAClient.Domain;
using Microsoft.Xna.Framework.Graphics;
using ClientCore.Extensions;
using ClientCore.Launch;
using DTAClient.DXGUI.Multiplayer.CnCNet;
using DTAClient.Domain.Multiplayer.CnCNet;
using System.Diagnostics;

namespace DTAClient.DXGUI.Multiplayer.GameLobby
{
    /// <summary>
    /// A generic base class for multiplayer game lobbies (CnCNet and LAN).
    /// </summary>
    public abstract class MultiplayerGameLobby : GameLobbyBase, ISwitchable
    {
        private const int MAX_DICE = 10;
        private const int MAX_DIE_SIDES = 100;
        private const int LAUNCH_COUNTDOWN_SECONDS = 5;

        public MultiplayerGameLobby(WindowManager windowManager, string iniName,
            TopBar topBar, MapLoader mapLoader, DiscordHandler discordHandler, PrivateMessagingWindow pmWindow, Random random)
            : base(windowManager, iniName, mapLoader, true, discordHandler, random)
        {
            TopBar = topBar;
            this.random = random;

            chatBoxCommands = new List<ChatBoxCommand>
            {
                new ChatBoxCommand("HIDEMAPS", "Hide map list (game host only)".L10N("Client:Main:ChatboxCommandHideMapsHelp"), true,
                    s => HideMapList()),
                new ChatBoxCommand("SHOWMAPS", "Show map list (game host only)".L10N("Client:Main:ChatboxCommandShowMapsHelp"), true,
                    s => ShowMapList()),
                new ChatBoxCommand("FRAMESENDRATE", string.Format("Change order lag / FrameSendRate (default {0}) (game host only)".L10N("Client:Main:ChatboxCommandFrameSendRateHelpV2"), ClientConfiguration.Instance.DefaultFrameSendRate), true,
                    s => SetFrameSendRate(s)),
                new ChatBoxCommand("MAXAHEAD", string.Format("Change MaxAhead (default {0}) (game host only)".L10N("Client:Main:ChatboxCommandMaxAheadHelpV2"), ClientConfiguration.Instance.DefaultMaxAhead), true,
                    s => SetMaxAhead(s)),
                new ChatBoxCommand("PROTOCOLVERSION", string.Format("Change ProtocolVersion (default {0}) (game host only)".L10N("Client:Main:ChatboxCommandProtocolVersionHelpV2"), ClientConfiguration.Instance.DefaultProtocolVersion), true,
                    s => SetProtocolVersion(s)),
                new ChatBoxCommand("LOADMAP", "Load a custom map with given filename from /Maps/Custom/ folder.".L10N("Client:Main:ChatboxCommandLoadMapHelp"), true, LoadCustomMap),
                new ChatBoxCommand("RANDOMSTARTS", "Enables completely random starting locations (Tiberian Sun based games only).".L10N("Client:Main:ChatboxCommandRandomStartsHelp"), true,
                    s => SetStartingLocationClearance(s)),
                new ChatBoxCommand("ROLL", "Roll dice, for example /roll 3d6".L10N("Client:Main:ChatboxCommandRollHelp"), false, RollDiceCommand),
                new ChatBoxCommand("SAVEOPTIONS", "Save game option preset so it can be loaded later".L10N("Client:Main:ChatboxCommandSaveOptionsHelp"), false, HandleGameOptionPresetSaveCommand),
                new ChatBoxCommand("LOADOPTIONS", "Load game option preset".L10N("Client:Main:ChatboxCommandLoadOptionsHelp"), true, HandleGameOptionPresetLoadCommand)
            };
        }

        protected XNAPlayerSlotIndicator[] StatusIndicators;

        protected ChatListBox lbChatMessages;
        protected XNAChatTextBox tbChatInput;
        protected XNAClientButton btnLockGame;
        protected XNAClientCheckBox chkAutoReady;
        protected XNAClientCheckBox chkAutoLaunch;

        private bool autoLaunchBlockedNoticeShown;
        private bool autoLaunchOverMapLimitNoticeShown;
        private int autoLaunchAnnouncedTarget = -1;
        private bool autoLaunchMapChangePending;
        private XNATimerControl autoLaunchDelayTimer;

        private XNATimerControl launchCountdownTimer;
        private int launchCountdownSecondsLeft;

        protected bool IsLaunchCountdownActive => launchCountdownSecondsLeft > 0;

        private Random random;

        protected bool IsHost = false;

        private bool locked = false;
        protected bool Locked
        {
            get => locked;
            set
            {
                bool oldLocked = locked;
                locked = value;
                if (oldLocked != value)
                {
                    if (!value)
                        CancelPendingLaunch(LaunchCancelReason.HostStopped);

                    CopyPlayerDataToUI();
                    UpdateDiscordPresence();
                }
            }
        }

        protected EnhancedSoundEffect sndJoinSound;
        protected EnhancedSoundEffect sndLeaveSound;
        protected EnhancedSoundEffect sndMessageSound;
        protected EnhancedSoundEffect sndGetReadySound;
        protected EnhancedSoundEffect sndReturnSound;

        protected Texture2D[] PingTextures;
        protected Texture2D[] NegotiationTextures;

        protected TopBar TopBar;

        protected int FrameSendRate { get; set; }

        /// <summary>
        /// Controls the MaxAhead parameter. The default value of 0 means that 
        /// the value is not written to spawn.ini, which allows the spawner the
        /// calculate and assign the MaxAhead value.
        /// </summary>
        protected int MaxAhead { get; set; }

        protected int ProtocolVersion { get; set; }

        protected List<ChatBoxCommand> chatBoxCommands;

        private FileSystemWatcher fsw;

        private bool gameSaved = false;

        private DateTime gameStartTime;

        protected bool LastMapChangeWasInvalid { get; set; } = false;

        /// <summary>
        /// Allows derived classes to add their own chat box commands.
        /// </summary>
        /// <param name="command">The command to add.</param>
        protected void AddChatBoxCommand(ChatBoxCommand command) => chatBoxCommands.Add(command);

        public override void Initialize()
        {
            Name = nameof(MultiplayerGameLobby);

            base.Initialize();

            // Init default game network settings
            FrameSendRate = ClientConfiguration.Instance.DefaultFrameSendRate;
            ProtocolVersion = ClientConfiguration.Instance.DefaultProtocolVersion;
            MaxAhead = ClientConfiguration.Instance.DefaultMaxAhead;

            PingTextures = new Texture2D[5]
            {
                AssetLoader.LoadTexture("ping0.png"),
                AssetLoader.LoadTexture("ping1.png"),
                AssetLoader.LoadTexture("ping2.png"),
                AssetLoader.LoadTexture("ping3.png"),
                AssetLoader.LoadTexture("ping4.png")
            };

            NegotiationTextures = new Texture2D[2]
            {
                AssetLoader.LoadTexture("negotiating.png"),
                AssetLoader.LoadTexture("negotiationFailed.png")
            };

            InitPlayerOptionDropdowns();

            StatusIndicators = new XNAPlayerSlotIndicator[MAX_PLAYER_COUNT];

            int statusIndicatorX = ConfigIni.GetIntValue(Name, "PlayerStatusIndicatorX", 0);
            int statusIndicatorY = ConfigIni.GetIntValue(Name, "PlayerStatusIndicatorY", 0);

            for (int i = 0; i < MAX_PLAYER_COUNT; i++)
            {
                var indicatorPlayerReady = new XNAPlayerSlotIndicator(WindowManager);
                indicatorPlayerReady.Name = "playerStatusIndicator" + i;
                indicatorPlayerReady.ClientRectangle = new Rectangle(statusIndicatorX, ddPlayerTeams[i].Y + statusIndicatorY,
                    0, 0);

                PlayerOptionsPanel.AddChild(indicatorPlayerReady);

                StatusIndicators[i] = indicatorPlayerReady;

                const string spectatorName = "Spectator";
                AddSideToDropDown(ddPlayerSides[i], spectatorName, spectatorName.L10N("Client:Sides:SpectatorSide"), AssetLoader.LoadTexture("spectatoricon.png"));
            }

            lbChatMessages = FindChild<ChatListBox>(nameof(lbChatMessages));

            tbChatInput = FindChild<XNAChatTextBox>(nameof(tbChatInput));
            tbChatInput.MaximumTextLength = 150;
            tbChatInput.EnterPressed += TbChatInput_EnterPressed;

            btnLockGame = FindChild<XNAClientButton>(nameof(btnLockGame));
            btnLockGame.LeftClick += BtnLockGame_LeftClick;

            chkAutoReady = FindChild<XNAClientCheckBox>(nameof(chkAutoReady));
            chkAutoReady.CheckedChanged += ChkAutoReady_CheckedChanged;
            chkAutoReady.Disable();

            chkAutoLaunch = FindChild<XNAClientCheckBox>(nameof(chkAutoLaunch), optional: true);

            if (chkAutoLaunch != null)
            {
                chkAutoLaunch.CheckedChanged += ChkAutoLaunch_CheckedChanged;
                chkAutoLaunch.Disable();
            }

            MapPreviewBox.LocalStartingLocationSelected += MapPreviewBox_LocalStartingLocationSelected;
            MapPreviewBox.StartingLocationApplied += MapPreviewBox_StartingLocationApplied;

            sndJoinSound = new EnhancedSoundEffect("joingame.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundGameLobbyJoinCooldown);
            sndLeaveSound = new EnhancedSoundEffect("leavegame.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundGameLobbyLeaveCooldown);
            sndMessageSound = new EnhancedSoundEffect("message.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundMessageCooldown);
            sndGetReadySound = new EnhancedSoundEffect("getready.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundGameLobbyGetReadyCooldown);
            sndReturnSound = new EnhancedSoundEffect("return.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundGameLobbyReturnCooldown);

            // The timers are not children of the lobby, because they also have to run while it is hidden.
            launchCountdownTimer = new XNATimerControl(WindowManager);
            launchCountdownTimer.AutoReset = true;
            launchCountdownTimer.Interval = TimeSpan.FromSeconds(1);
            launchCountdownTimer.TimeElapsed += LaunchCountdownTimer_TimeElapsed;
            WindowManager.AddAndInitializeControl(launchCountdownTimer);

            autoLaunchDelayTimer = new XNATimerControl(WindowManager);
            autoLaunchDelayTimer.Interval = TimeSpan.FromSeconds(5);
            autoLaunchDelayTimer.TimeElapsed += AutoLaunchDelayTimer_TimeElapsed;
            WindowManager.AddAndInitializeControl(autoLaunchDelayTimer);

            if (SavedGameManager.AreSavedGamesAvailable())
            {
                fsw = new FileSystemWatcher(SafePath.CombineDirectoryPath(ProgramConstants.GamePath, "Saved Games"), "*.NET");
                fsw.Created += fsw_Created;
                fsw.Changed += fsw_Created;
                fsw.Renamed += fsw_Created;
                fsw.EnableRaisingEvents = false;
            }
            else
            {
                Logger.Log("MultiplayerGameLobby: Saved games are not available!");
            }

            ParseHostPlayerControls();
        }

        /// <summary>
        /// Reads INI for host/player variations of controls and restores it back.
        /// </summary>
        /// <remarks>
        /// Needed for translation notification mechanism to work correctly.
        /// </remarks>
        private void ParseHostPlayerControls()
        {
            string temp = lbChatMessages.Name;

            lbChatMessages.Name = "lbChatMessages_Host";
            ReadINIForControl(lbChatMessages);
            lbChatMessages.Name = "lbChatMessages_Player";
            ReadINIForControl(lbChatMessages);
            lbChatMessages.Name = temp;
            ReadINIForControl(lbChatMessages);

            temp = tbChatInput.Name;

            tbChatInput.Name = "tbChatInput_Host";
            ReadINIForControl(tbChatInput);
            tbChatInput.Name = "tbChatInput_Player";
            ReadINIForControl(tbChatInput);
            tbChatInput.Name = temp;
            ReadINIForControl(tbChatInput);
        }

        /// <summary>
        /// Performs initialization that is necessary after derived
        /// classes have performed their own initialization.
        /// </summary>
        protected void PostInitialize()
        {
            CenterOnParent();
            LoadDefaultGameModeMap();
        }

        private void fsw_Created(object sender, FileSystemEventArgs e)
        {
            AddCallback(new Action<FileSystemEventArgs>(FSWEvent), e);
        }

        private void FSWEvent(FileSystemEventArgs e)
        {
            Logger.Log("FSW Event: " + e.FullPath);

            string fileName = Path.GetFileName(e.FullPath);

            if (fileName == "SAVEGAME.NET")
                HandleUnrenamedSave();
            else if (SavedMatchStore.IsMultiplayerSaveFile(fileName))
                SavedMatchStore.PromotePending();
        }

        /// <summary>
        /// Gives a save the game wrote as SAVEGAME.NET its numbered name, clearing the previous
        /// match's saves first if this is the match's first save.
        /// </summary>
        private void HandleUnrenamedSave()
        {
            if (!SafePath.GetFile(ProgramConstants.GamePath, "Saved Games", "SAVEGAME.NET").Exists)
                return;

            if (!gameSaved)
            {
                bool success = SavedGameManager.InitSavedGames();

                if (!success)
                    return;
            }

            gameSaved = true;

            SavedGameManager.RenameSavedGame();
        }

        protected override void StartGame()
        {
            StopLaunchCountdown();

            if (fsw != null)
                fsw.EnableRaisingEvents = true;

            if (UserINISettings.Instance.StopGameLobbyMessageAudio)
                sndMessageSound.Enabled = false;

            DisarmAutoLaunch();

            gameStartTime = DateTime.Now;
            base.StartGame();
        }

        protected override void GameProcessExited()
        {
            if (fsw != null)
                fsw.EnableRaisingEvents = false;

            FileInfo unrenamedSave = SafePath.GetFile(ProgramConstants.GamePath, "Saved Games", "SAVEGAME.NET");

            if (unrenamedSave.Exists && unrenamedSave.LastWriteTime >= gameStartTime)
                HandleUnrenamedSave();

            gameSaved = false;

            PlayerInfo pInfo = Players.Find(p => p.Name == ProgramConstants.PLAYERNAME);
            pInfo.IsInGame = false;

            if (UserINISettings.Instance.StopGameLobbyMessageAudio)
                sndMessageSound.Enabled = true;

            base.GameProcessExited();

            if (IsHost)
            {
                GenerateGameID();
                DdGameModeMapFilter_SelectedIndexChanged(null, EventArgs.Empty); // Refresh ranks
            }
            else if (chkAutoReady.Checked)
            {
                RequestReadyStatus();
            }
        }

        private void GenerateGameID()
        {
            int i = 0;

            while (i < 20)
            {
                string s = DateTime.Now.Day.ToString() +
                    DateTime.Now.Month.ToString() +
                    DateTime.Now.Hour.ToString() +
                    DateTime.Now.Minute.ToString();

                UniqueGameID = int.Parse(i.ToString() + s);

                if (StatisticsManager.Instance.GetMatchWithGameID(UniqueGameID) == null)
                    break;

                i++;
            }
        }

        private void BtnLockGame_LeftClick(object sender, EventArgs e)
        {
            HandleLockGameButtonClick();
        }

        protected virtual void HandleLockGameButtonClick()
        {
            if (Locked)
                UnlockGame(true);
            else
                LockGame();
        }

        protected abstract void LockGame();

        protected abstract void UnlockGame(bool manual);

        private void TbChatInput_EnterPressed(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(tbChatInput.Text))
                return;

            if (tbChatInput.Text.StartsWith("/"))
            {
                string text = tbChatInput.Text;
                string command;
                string parameters;

                int spaceIndex = text.IndexOf(' ');

                if (spaceIndex == -1)
                {
                    command = text.Substring(1).ToUpper();
                    parameters = string.Empty;
                }
                else
                {
                    command = text.Substring(1, spaceIndex - 1);
                    parameters = text.Substring(spaceIndex + 1);
                }

                tbChatInput.Text = string.Empty;

                foreach (var chatBoxCommand in chatBoxCommands)
                {
                    if (command.ToUpper() == chatBoxCommand.Command)
                    {
                        if (!IsHost && chatBoxCommand.HostOnly)
                        {
                            AddNotice(string.Format("/{0} is for game hosts only.".L10N("Client:Main:ChatboxCommandHostOnly"), chatBoxCommand.Command));
                            return;
                        }

                        chatBoxCommand.Action(parameters);
                        return;
                    }
                }

                StringBuilder sb = new StringBuilder("To use a command, start your message with /<command>. Possible chat box commands:".L10N("Client:Main:ChatboxCommandTipText") + " ");
                foreach (var chatBoxCommand in chatBoxCommands)
                {
                    sb.Append(Environment.NewLine);
                    sb.Append(Environment.NewLine);
                    sb.Append($"{chatBoxCommand.Command}: {chatBoxCommand.Description}");
                }
                XNAMessageBox.Show(WindowManager, "Chat Box Command Help".L10N("Client:Main:ChatboxCommandTipTitle"), sb.ToString());
                return;
            }

            SendChatMessage(tbChatInput.Text);
            tbChatInput.Text = string.Empty;
        }

        private void ChkAutoReady_CheckedChanged(object sender, EventArgs e)
        {
            UpdateLaunchGameButtonStatus();
            RequestReadyStatus();
        }

        private void ChkAutoLaunch_CheckedChanged(object sender, EventArgs e)
        {
            autoLaunchBlockedNoticeShown = false;
            autoLaunchOverMapLimitNoticeShown = false;
            autoLaunchAnnouncedTarget = -1;

            OnAutoLaunchArmedChanged();

            if (!chkAutoLaunch.Checked)
                CancelPendingLaunch(LaunchCancelReason.HostStopped);

            CheckAutoStartGame();
        }

        /// <summary>
        /// Whether this lobby supports automatically starting the game
        /// when the room is full and all players are ready.
        /// </summary>
        protected virtual bool SupportsAutoLaunch => false;

        /// <summary>
        /// Whether the lobby is carrying out work that has to be completed
        /// before the game can be launched, such as tunnel negotiations.
        /// </summary>
        protected virtual bool IsLaunchPreparationInProgress => false;

        /// <summary>
        /// Called when the host turns auto-launch on or off.
        /// </summary>
        protected virtual void OnAutoLaunchArmedChanged() { }

        /// <summary>
        /// The number of players that take part in the game, excluding spectators.
        /// </summary>
        private int GamePlayerCount => Players.Count(p => !IsPlayerSpectator(p)) + AIPlayers.Count;

        /// <summary>
        /// Whether the selected map refuses to launch with more players than
        /// its maximum player count.
        /// </summary>
        private bool IsMapPlayerLimitEnforced
            => GameModeMap != null && GameModeMap.EnforceMaxPlayers && GameModeMap.MaxPlayers > 0;

        /// <summary>
        /// The number of players that has to be reached for auto-launch to start
        /// the game: the player limit of the game room, or the maximum player
        /// count of the selected map if the map enforces it and it is lower.
        /// </summary>
        private int AutoLaunchPlayerTarget
        {
            get
            {
                int target = MaxPlayerCount;

                if (IsMapPlayerLimitEnforced && GameModeMap.MaxPlayers < target)
                    target = GameModeMap.MaxPlayers;

                return target;
            }
        }

        /// <summary>
        /// Automatically starts the game if the host has enabled auto-launch,
        /// the game room has the players it is waiting for and all players are
        /// ready. Locks the room first if it is not locked already.
        /// Auto-launch is one-shot: it disarms itself when the launch succeeds or fails,
        /// so the host has to enable it again for another attempt. It stays on during
        /// the countdown and tries again if the countdown is cancelled.
        /// </summary>
        protected void CheckAutoStartGame()
        {
            if (!SupportsAutoLaunch || !IsHost || chkAutoLaunch == null || !chkAutoLaunch.Checked)
                return;

            AnnounceAutoLaunchTarget();

            // Give the other players time to report that they do not have
            // a newly selected map, or to react to a cancelled countdown.
            // The check is run again when the delay ends.
            if (autoLaunchMapChangePending)
                return;

            if (ProgramConstants.IsInGame || IsLaunchCountdownActive || !btnLaunchGame.Enabled)
                return;

            // Do not spend the launch attempt on a state that resolves on its own.
            // The check is run again once the preparations are done.
            if (IsLaunchPreparationInProgress)
                return;

            bool overMapPlayerLimit = IsMapPlayerLimitEnforced && GamePlayerCount > GameModeMap.MaxPlayers;

            if (!overMapPlayerLimit)
                autoLaunchOverMapLimitNoticeShown = false;

            if (GamePlayerCount < AutoLaunchPlayerTarget)
            {
                NotifyIfAutoLaunchBlocked();
                return;
            }

            // The selected map enforces a maximum player count that is lower than
            // the number of players in the room, so the launch would be refused.
            // Keep waiting for a player to leave or spectate, or for the host
            // to select a map that fits.
            if (overMapPlayerLimit)
            {
                NotifyIfAutoLaunchOverMapLimit();
                return;
            }

            if (Players.Exists(p => p.Name != ProgramConstants.PLAYERNAME && !IsPlayerReady(p)))
                return;

            if (!Locked)
            {
                AddNotice("The game room has been locked.".L10N("Client:Main:AutoLaunchGameRoomLocked"));
                LockGame();
            }

            BtnLaunchGame_LeftClick(this, EventArgs.Empty);

            if (!IsLaunchCountdownActive)
                OnLaunchPreparationAborted();
        }

        /// <summary>
        /// Turns auto-launch off and notifies the host if it is on when a launch fails.
        /// </summary>
        protected void OnLaunchPreparationAborted()
        {
            if (chkAutoLaunch?.Checked != true)
                return;

            chkAutoLaunch.Checked = false;

            AddNotice("Auto Launch could not start the game and has been turned off."
                .L10N("Client:Main:AutoLaunchFailed"), Color.Yellow);
            AlertHostOfAutoLaunchProblem();
        }

        /// <summary>
        /// Notifies the host once if the game room can not take in the players
        /// that auto-launch is waiting for, which happens when spectators occupy
        /// the remaining slots of the room.
        /// </summary>
        private void NotifyIfAutoLaunchBlocked()
        {
            if (Players.Count + AIPlayers.Count < MaxPlayerCount)
            {
                autoLaunchBlockedNoticeShown = false;
                return;
            }

            if (autoLaunchBlockedNoticeShown)
                return;

            autoLaunchBlockedNoticeShown = true;

            AddNotice("Auto Launch is waiting for more players, but the game room is already full."
                .L10N("Client:Main:AutoLaunchRoomFull"), Color.Yellow);
            AlertHostOfAutoLaunchProblem();
        }

        /// <summary>
        /// Notifies the host once if there are more players in the game room
        /// than the selected map allows.
        /// </summary>
        private void NotifyIfAutoLaunchOverMapLimit()
        {
            if (autoLaunchOverMapLimitNoticeShown)
                return;

            autoLaunchOverMapLimitNoticeShown = true;

            AddNotice(string.Format(("Auto Launch is waiting: {0} can be played with at most {1} players, but there are {2}. " +
                "A player needs to leave or become a spectator, or a different map needs to be selected.")
                .L10N("Client:Main:AutoLaunchTooManyPlayers"), GameModeMap.ToString(), GameModeMap.MaxPlayers, GamePlayerCount), Color.Yellow);
            AlertHostOfAutoLaunchProblem();
        }

        /// <summary>
        /// Tells the host how many players auto-launch is waiting for,
        /// whenever that number changes while it is on.
        /// </summary>
        private void AnnounceAutoLaunchTarget()
        {
            int target = AutoLaunchPlayerTarget;

            if (target == autoLaunchAnnouncedTarget)
                return;

            autoLaunchAnnouncedTarget = target;

            AddNotice(string.Format("Auto Launch will start the game when {0} players are in the room and everyone is ready. Spectators do not count."
                .L10N("Client:Main:AutoLaunchTarget"), target));
        }

        /// <summary>
        /// Holds auto-launch back for a few seconds after a change in the lobby or a cancelled
        /// countdown, so that other players can react to it, for example if they do not have
        /// the selected map. Each further call restarts the delay.
        /// </summary>
        private void DelayAutoLaunchAfterMapChange()
        {
            if (!IsHost || !SupportsAutoLaunch)
                return;

            autoLaunchMapChangePending = true;
            autoLaunchDelayTimer.Start();
        }

        private void AutoLaunchDelayTimer_TimeElapsed(object sender, EventArgs e)
        {
            autoLaunchMapChangePending = false;
            CheckAutoStartGame();
        }

        /// <summary>
        /// Draws the attention of the host to an auto-launch problem. The sound
        /// distinguishes it from the window flash that a joining player causes.
        /// </summary>
        private void AlertHostOfAutoLaunchProblem()
        {
            sndGetReadySound.Play();
#if WINFORMS
            WindowManager.FlashWindow();
#endif
        }

        protected void ResetAutoLaunchCheckbox()
        {
            if (chkAutoLaunch == null)
                return;

            DisarmAutoLaunch();

            if (IsHost && SupportsAutoLaunch)
                chkAutoLaunch.Enable();
            else
                chkAutoLaunch.Disable();
        }

        /// <summary>
        /// Turns auto-launch off without running the code that reacts to the
        /// host turning it on or off.
        /// </summary>
        private void DisarmAutoLaunch()
        {
            if (chkAutoLaunch == null)
                return;

            chkAutoLaunch.CheckedChanged -= ChkAutoLaunch_CheckedChanged;
            chkAutoLaunch.Checked = false;
            chkAutoLaunch.CheckedChanged += ChkAutoLaunch_CheckedChanged;

            autoLaunchBlockedNoticeShown = false;
            autoLaunchOverMapLimitNoticeShown = false;
            autoLaunchAnnouncedTarget = -1;
        }

        protected void ResetAutoReadyCheckbox()
        {
            chkAutoReady.CheckedChanged -= ChkAutoReady_CheckedChanged;
            chkAutoReady.Checked = false;
            chkAutoReady.CheckedChanged += ChkAutoReady_CheckedChanged;
            UpdateLaunchGameButtonStatus();
        }

        private void SetFrameSendRate(string value)
        {
            bool success = int.TryParse(value, out int intValue);

            if (!success)
            {
                AddNotice("Command syntax: /FrameSendRate <number>".L10N("Client:Main:ChatboxCommandFrameSendRateSyntax"));
                return;
            }

            FrameSendRate = intValue;
            AddNotice(string.Format("FrameSendRate has been changed to {0}".L10N("Client:Main:FrameSendRateChanged"), intValue));

            OnGameOptionChanged();
            ClearReadyStatuses();
        }

        private void SetMaxAhead(string value)
        {
            bool success = int.TryParse(value, out int intValue);

            if (!success)
            {
                AddNotice("Command syntax: /MaxAhead <number>".L10N("Client:Main:ChatboxCommandMaxAheadSyntax"));
                return;
            }

            MaxAhead = intValue;
            AddNotice(string.Format("MaxAhead has been changed to {0}".L10N("Client:Main:MaxAheadChanged"), intValue));

            OnGameOptionChanged();
            ClearReadyStatuses();
        }

        private void SetProtocolVersion(string value)
        {
            bool success = int.TryParse(value, out int intValue);

            if (!success)
            {
                AddNotice("Command syntax: /ProtocolVersion <number>.".L10N("Client:Main:ChatboxCommandProtocolVersionSyntax"));
                return;
            }

            if (!(intValue == 0 || intValue == 2))
            {
                AddNotice("ProtocolVersion only allows values 0 and 2.".L10N("Client:Main:ChatboxCommandProtocolVersionInvalid"));
                return;
            }

            ProtocolVersion = intValue;
            AddNotice(string.Format("ProtocolVersion has been changed to {0}".L10N("Client:Main:ProtocolVersionChanged"), intValue));

            OnGameOptionChanged();
            ClearReadyStatuses();
        }

        private void SetStartingLocationClearance(string value)
        {
            bool removeStartingLocations = Conversions.BooleanFromString(value, RemoveStartingLocations);

            SetRandomStartingLocations(removeStartingLocations);

            OnGameOptionChanged();
            ClearReadyStatuses();
        }

        /// <summary>
        /// Enables or disables completely random starting locations and informs
        /// the user accordingly.
        /// </summary>
        /// <param name="newValue">The new value of completely random starting locations.</param>
        protected void SetRandomStartingLocations(bool newValue)
        {
            if (newValue != RemoveStartingLocations)
            {
                RemoveStartingLocations = newValue;
                if (RemoveStartingLocations)
                    AddNotice("The game host has enabled completely random starting locations (only works for regular maps).".L10N("Client:Main:HostEnabledRandomStartLocation"));
                else
                    AddNotice("The game host has disabled completely random starting locations.".L10N("Client:Main:HostDisabledRandomStartLocation"));
            }
        }

        /// <summary>
        /// Parses the difficulty index sent by the game host as text and applies it.
        /// </summary>
        protected void SetDifficultyFromHost(string value) =>
            SetDifficultyFromHost(Conversions.IntFromString(value, ddDifficulty.SelectedIndex));

        /// <summary>
        /// Applies the difficulty index sent by the game host, ignoring indexes the drop-down doesn't have.
        /// </summary>
        protected void SetDifficultyFromHost(int index)
        {
            if (index < 0 || index >= ddDifficulty.Items.Count)
                return;

            ddDifficulty.SelectedIndex = index;
            AddNotice(string.Format("The game host has set {0} to {1}".L10N("Client:Main:HostSetOption"), "Difficulty".L10N("Client:Main:DifficultyOptionName"), ddDifficulty.SelectedItem.Text));
        }

        /// <summary>
        /// Handles the dice rolling command.
        /// </summary>
        /// <param name="dieType">The parameters given for the command by the user.</param>
        private void RollDiceCommand(string dieType)
        {
            int dieSides = 6;
            int dieCount = 1;

            if (!string.IsNullOrEmpty(dieType))
            {
                string[] parts = dieType.Split('d');
                if (parts.Length == 2)
                {
                    if (!int.TryParse(parts[0], out dieCount) || !int.TryParse(parts[1], out dieSides))
                    {
                        AddNotice("Invalid dice specified. Expected format: /roll <die count>d<die sides>".L10N("Client:Main:ChatboxCommandRollInvalidAndSyntax"));
                        return;
                    }
                }
            }

            if (dieCount > MAX_DICE || dieCount < 1)
            {
                AddNotice("You can only have between 1 to 10 dice at once.".L10N("Client:Main:ChatboxCommandRollInvalid2"));
                return;
            }

            if (dieSides > MAX_DIE_SIDES || dieSides < 2)
            {
                AddNotice("You can only have between 2 and 100 sides in a die.".L10N("Client:Main:ChatboxCommandRollInvalid3"));
                return;
            }

            int[] results = new int[dieCount];
            for (int i = 0; i < dieCount; i++)
            {
                results[i] = random.Next(1, dieSides + 1);
            }

            BroadcastDiceRoll(dieSides, results);
        }

        /// <summary>
        /// Handles custom map load command.
        /// </summary>
        /// <param name="mapName">Name of the map given as a parameter, without file extension.</param>
        private void LoadCustomMap(string mapName)
        {
            Map map = MapLoader.LoadCustomMap($"Maps/Custom/{mapName}", out string resultMessage);
            if (map != null)
            {
                AddNotice(resultMessage);
                ListMaps();
            }
            else
            {
                AddNotice(resultMessage, Color.Red);
            }
        }

        /// <summary>
        /// Override in derived classes to broadcast the results of rolling dice to other players.
        /// </summary>
        /// <param name="dieSides">The number of sides in the dice.</param>
        /// <param name="results">The results of the dice roll.</param>
        protected abstract void BroadcastDiceRoll(int dieSides, int[] results);

        /// <summary>
        /// Parses and lists the results of rolling dice.
        /// </summary>
        /// <param name="senderName">The player that rolled the dice.</param>
        /// <param name="result">The results of rolling dice, with each die separated by a comma
        /// and the number of sides in the die included as the first number.</param>
        /// <example>
        /// HandleDiceRollResult("Rampastring", "6,3,5,1") would mean that
        /// Rampastring rolled three six-sided dice and got 3, 5 and 1.
        /// </example>
        protected void HandleDiceRollResult(string senderName, string result)
        {
            if (string.IsNullOrEmpty(result))
                return;

            string[] parts = result.Split(',');
            if (parts.Length < 2 || parts.Length > MAX_DICE + 1)
                return;

            int[] intArray = Array.ConvertAll(parts, (s) => { return Conversions.IntFromString(s, -1); });
            int dieSides = intArray[0];
            if (dieSides < 1 || dieSides > MAX_DIE_SIDES)
                return;
            int[] results = new int[intArray.Length - 1];
            Array.ConstrainedCopy(intArray, 1, results, 0, results.Length);

            for (int i = 1; i < intArray.Length; i++)
            {
                if (intArray[i] < 1 || intArray[i] > dieSides)
                    return;
            }

            PrintDiceRollResult(senderName, dieSides, results);
        }

        /// <summary>
        /// Prints the result of rolling dice.
        /// </summary>
        /// <param name="senderName">The player who rolled dice.</param>
        /// <param name="dieSides">The number of sides in the die.</param>
        /// <param name="results">The results of the roll.</param>
        protected void PrintDiceRollResult(string senderName, int dieSides, int[] results)
        {
            AddNotice(String.Format("{0} rolled {1}d{2} and got {3}".L10N("Client:Main:PrintDiceRollResult"),
                senderName, results.Length, dieSides, string.Join(", ", results)
            ));
        }

        protected abstract void SendChatMessage(string message);

        /// <summary>
        /// Changes the game lobby's UI depending on whether the local player is the host.
        /// </summary>
        /// <param name="isHost">Determines whether the local player is the host of the game.</param>
        protected void Refresh(bool isHost)
        {
            IsHost = isHost;
            Locked = false;
            CopyPlayerDataToUI();

            UpdateMapPreviewBoxEnabledStatus();
            PlayerExtraOptionsPanel?.SetIsHost(isHost);
            //MapPreviewBox.EnableContextMenu = IsHost;

            btnLaunchGame.Text = IsHost ? BTN_LAUNCH_GAME : BTN_LAUNCH_READY;

            if (IsHost)
            {
                ShowMapList();
                btnSaveLoadGameOptions?.Enable();

                btnLockGame.Text = "Lock Game".L10N("Client:Main:ButtonLockGame");
                btnLockGame.Enabled = true;
                btnLockGame.Visible = true;
                chkAutoReady.Disable();

                ResetAutoLaunchCheckbox();

                foreach (GameLobbyDropDown dd in DropDowns)
                {
                    dd.InputEnabled = true;
                    dd.SelectedIndex = dd.UserSelectedIndex;
                }

                foreach (GameLobbyCheckBox checkBox in CheckBoxes)
                {
                    checkBox.AllowChanges = true;
                    checkBox.Checked = checkBox.UserChecked;
                }

                GenerateGameID();
            }
            else
            {
                HideMapList();
                btnSaveLoadGameOptions?.Disable();

                btnLockGame.Enabled = false;
                btnLockGame.Visible = false;
                ReadINIForControl(chkAutoReady);

                ResetAutoLaunchCheckbox();

                foreach (GameLobbyDropDown dd in DropDowns)
                    dd.InputEnabled = false;

                foreach (GameLobbyCheckBox checkBox in CheckBoxes)
                    checkBox.AllowChanges = false;
            }

            LoadDefaultGameModeMap();

            lbChatMessages.Clear();
            lbChatMessages.TopIndex = 0;

            lbChatMessages.AddItem("Type / to view a list of available chat commands.".L10N("Client:Main:ChatCommandTip"), Color.Silver, true);

            if (SavedGameManager.GetSaveGameCount() > 0)
            {
                lbChatMessages.AddItem(("Multiplayer saved games from a previous match have been detected. " +
                    "The saved games of the previous match will be deleted if you create new saves during this match.").L10N("Client:Main:SavedGameDetected"),
                    Color.Yellow, true);
            }
        }

        private void HideMapList()
        {
            lbChatMessages.Name = "lbChatMessages_Player";
            tbChatInput.Name = "tbChatInput_Player";
            MapPreviewBox.Name = "MapPreviewBox";
            lblMapName.Name = "lblMapName";
            lblMapAuthor.Name = "lblMapAuthor";
            lblGameMode.Name = "lblGameMode";
            lblMapSize.Name = "lblMapSize";

            ReadINIForControl(btnPickRandomMap);
            ReadINIForControl(lbChatMessages);
            ReadINIForControl(tbChatInput);
            ReadINIForControl(lbGameModeMapList);
            ReadINIForControl(lblMapName);
            ReadINIForControl(lblMapAuthor);
            ReadINIForControl(lblGameMode);
            ReadINIForControl(lblMapSize);
            ReadINIForControl(btnMapSortAlphabetically);

            ddGameModeMapFilter.Disable();
            lblGameModeSelect.Disable();
            lbGameModeMapList.Disable();
            tbMapSearch.Disable();
            btnPickRandomMap.Disable();
            btnMapSortAlphabetically.Disable();

            if (ddDifficulty != null)
                ddDifficulty.Disable();
            if (lblDifficulty != null)
                lblDifficulty.Disable();

            SetMapLabels();
        }

        private void ShowMapList()
        {
            lbChatMessages.Name = "lbChatMessages_Host";
            tbChatInput.Name = "tbChatInput_Host";
            MapPreviewBox.Name = "MapPreviewBox";
            lblMapName.Name = "lblMapName";
            lblMapAuthor.Name = "lblMapAuthor";
            lblGameMode.Name = "lblGameMode";
            lblMapSize.Name = "lblMapSize";

            ddGameModeMapFilter.Enable();
            lblGameModeSelect.Enable();
            lbGameModeMapList.Enable();
            tbMapSearch.Enable();
            btnPickRandomMap.Enable();
            btnMapSortAlphabetically.Enable();

            ReadINIForControl(btnPickRandomMap);
            ReadINIForControl(lbChatMessages);
            ReadINIForControl(tbChatInput);
            ReadINIForControl(lbGameModeMapList);
            ReadINIForControl(lblMapName);
            ReadINIForControl(lblMapAuthor);
            ReadINIForControl(lblGameMode);
            ReadINIForControl(lblMapSize);
            ReadINIForControl(btnMapSortAlphabetically);

            if (ddDifficulty != null)
                ddDifficulty.Enable();
            if (lblDifficulty != null)
                lblDifficulty.Enable();

            SetMapLabels();
        }

        private void MapPreviewBox_LocalStartingLocationSelected(object sender, LocalStartingLocationEventArgs e)
        {
            int mTopIndex = Players.FindIndex(p => p.Name == ProgramConstants.PLAYERNAME);

            if (mTopIndex == -1 || Players[mTopIndex].SideId == ddPlayerSides[0].Items.Count - 1)
                return;

            ddPlayerStarts[mTopIndex].SelectedIndex = e.StartingLocationIndex;
        }

        private void MapPreviewBox_StartingLocationApplied(object sender, EventArgs e)
        {
            ClearReadyStatuses();
            CopyPlayerDataToUI();
            BroadcastPlayerOptions();
        }

        /// <summary>
        /// Handles the user's click on the "Launch Game" / "I'm Ready" button.
        /// If the local player is the game host, checks if the game can be launched and then
        /// starts the launch countdown if it's allowed, or cancels the countdown if there is one.
        /// If the local player isn't the game host, sends a ready request.
        /// </summary>
        protected override void BtnLaunchGame_LeftClick(object sender, EventArgs e)
        {
            if (!IsHost)
            {
                RequestReadyStatus();
                return;
            }

            if (IsLaunchCountdownActive)
            {
                // Auto-launch would start the countdown again.
                if (chkAutoLaunch != null)
                    chkAutoLaunch.Checked = false;

                CancelPendingLaunch(LaunchCancelReason.HostStopped);

                return;
            }

            if (ValidateGameLaunch())
            {
                BroadcastLaunchCountdown();
                StartLaunchCountdown();
            }
        }

        /// <summary>
        /// Checks if the game can be launched and notifies about the first problem that prevents it.
        /// </summary>
        protected virtual bool ValidateGameLaunch()
        {
            if (!Locked)
            {
                LockGameNotification();
                return false;
            }

            var teamMappingsError = GetTeamMappingsError();
            if (!string.IsNullOrEmpty(teamMappingsError))
            {
                AddNotice(teamMappingsError);
                return false;
            }

            List<int> occupiedColorIds = new List<int>();
            foreach (PlayerInfo player in Players)
            {
                if (occupiedColorIds.Contains(player.ColorId) && player.ColorId > 0)
                {
                    SharedColorsNotification();
                    return false;
                }

                occupiedColorIds.Add(player.ColorId);
            }

            if (AIPlayers.Count(pInfo => pInfo.SideId == ddPlayerSides[0].Items.Count - 1) > 0)
            {
                AISpectatorsNotification();
                return false;
            }

            if (GameModeMap.EnforceMaxPlayers)
            {
                foreach (PlayerInfo pInfo in Players)
                {
                    if (pInfo.StartingLocation == 0)
                        continue;

                    if (Players.Concat(AIPlayers).ToList().Find(
                        p => p.StartingLocation == pInfo.StartingLocation &&
                        p.Name != pInfo.Name) != null)
                    {
                        SharedStartingLocationNotification();
                        return false;
                    }
                }

                for (int aiId = 0; aiId < AIPlayers.Count; aiId++)
                {
                    int startingLocation = AIPlayers[aiId].StartingLocation;

                    if (startingLocation == 0)
                        continue;

                    int index = AIPlayers.FindIndex(aip => aip.StartingLocation == startingLocation);

                    if (index > -1 && index != aiId)
                    {
                        SharedStartingLocationNotification();
                        return false;
                    }
                }
            }

            int totalPlayerCount = Players.Count(p => p.SideId < ddPlayerSides[0].Items.Count - 1)
                + AIPlayers.Count;

            if (GameModeMap.EnforceMinPlayers)
            {
                int minPlayers = GameModeMap.MinPlayers;
                if (totalPlayerCount < minPlayers)
                {
                    InsufficientPlayersNotification();
                    return false;
                }
            }

            if (GameModeMap.EnforceMaxPlayers && totalPlayerCount > GameModeMap.MaxPlayers)
            {
                TooManyPlayersNotification();
                return false;
            }

            int iId = 0;
            foreach (PlayerInfo player in Players)
            {
                iId++;

                if (player.Name == ProgramConstants.PLAYERNAME)
                    continue;

                if (!player.HashReceived)
                {
                    NotVerifiedNotification(iId - 1);
                    return false;
                }


                if (player.IsInGame)
                {
                    StillInGameNotification(iId - 1);
                    return false;
                }

                if (!IsPlayerReady(player))
                {
                    GetReadyNotification();
                    return false;
                }

            }

            return true;
        }

        /// <summary>
        /// Starts the launch countdown in the chat of the local player.
        /// </summary>
        protected void StartLaunchCountdown()
        {
            launchCountdownSecondsLeft = LAUNCH_COUNTDOWN_SECONDS;
            launchCountdownTimer.Start();

            sndGetReadySound.Play();
#if WINFORMS
            WindowManager.FlashWindow();
#endif
            UpdateLaunchGameButtonStatus();
            AddLaunchCountdownNotice();

            if (IsHost)
            {
                btnLaunchGame.Text = BTN_LAUNCH_CANCEL;
                return;
            }

            // The player options that show the player as ready can arrive after the countdown has started.
            btnLaunchGame.Text = BTN_LAUNCH_NOT_READY;

            // Tell the host that this player can't take part in the match, which cancels the launch.
            if (Map == null || GameMode == null)
                RequestReadyStatus();
        }

        private void StopLaunchCountdown()
        {
            launchCountdownSecondsLeft = 0;
            launchCountdownTimer.Pause();
            UpdateLaunchGameButtonStatus();

            if (IsHost)
                btnLaunchGame.Text = BTN_LAUNCH_GAME;
        }

        private void AddLaunchCountdownNotice() =>
            AddNotice(string.Format("Game starting in {0}...".L10N("Client:Main:LaunchCountdown"), launchCountdownSecondsLeft));

        private void LaunchCountdownTimer_TimeElapsed(object sender, EventArgs e)
        {
            if (launchCountdownSecondsLeft > 1)
            {
                launchCountdownSecondsLeft--;
                UpdateLaunchGameButtonStatus();
                AddLaunchCountdownNotice();

                return;
            }

            StopLaunchCountdown();

            if (!IsHost)
                AddNotice("Waiting for the host to start the game...".L10N("Client:Main:LaunchCountdownWaitingForHost"));
            else if (RevalidateGameLaunch())
                HostLaunchGame();
        }

        /// <summary>
        /// Checks if the game can still be launched after waiting for something,
        /// and cancels the launch for all players if it can't.
        /// </summary>
        protected bool RevalidateGameLaunch()
        {
            if (GameModeMap != null && ValidateGameLaunch())
                return true;

            FailLaunch();

            return false;
        }

        /// <summary>
        /// Cancels the countdown for all players if the local player is the game host.
        /// Does nothing if there is no countdown.
        /// </summary>
        protected void CancelPendingLaunch(LaunchCancelReason reason)
        {
            if (!IsHost || !IsLaunchCountdownActive)
                return;

            CancelLaunch(reason);
            DelayAutoLaunchAfterMapChange();
        }

        /// <summary>
        /// Tells all players that the game could not be launched, and turns auto-launch off.
        /// </summary>
        protected void FailLaunch()
        {
            // The lobby can be closed while the connections of the players are checked.
            if (!IsHost || Players.Count == 0)
                return;

            CancelLaunch(LaunchCancelReason.LaunchFailed);
            OnLaunchPreparationAborted();
        }

        private void CancelLaunch(LaunchCancelReason reason)
        {
            BroadcastLaunchCancellation(reason);
            HandleLaunchCancellation((int)reason);

            // The countdown has made the ready button of all players say "Not Ready".
            BroadcastPlayerOptions();
        }

        /// <summary>
        /// Stops the countdown and tells the local player why the launch was cancelled.
        /// </summary>
        /// <param name="reason">The <see cref="LaunchCancelReason"/> received from the game host.</param>
        protected void HandleLaunchCancellation(int reason)
        {
            StopLaunchCountdown();

            string message = (LaunchCancelReason)reason switch
            {
                LaunchCancelReason.LobbyChanged => "Launch cancelled: the game lobby was changed.".L10N("Client:Main:LaunchCancelledLobbyChanged"),
                LaunchCancelReason.PlayerNotReady => "Launch cancelled: a player is no longer ready.".L10N("Client:Main:LaunchCancelledPlayerNotReady"),
                LaunchCancelReason.PlayerLeft => "Launch cancelled: a player has left the game.".L10N("Client:Main:LaunchCancelledPlayerLeft"),
                LaunchCancelReason.HostStopped => "Launch cancelled: the game host stopped it.".L10N("Client:Main:LaunchCancelledHostStopped"),
                _ => "Launch cancelled: the game could not be started.".L10N("Client:Main:LaunchCancelledLaunchFailed")
            };

            AddNotice(message, Color.Yellow);
        }

        protected abstract void BroadcastLaunchCountdown();

        protected abstract void BroadcastLaunchCancellation(LaunchCancelReason reason);

        protected virtual void LockGameNotification() =>
            AddNotice("The host needs to lock the game room before launching the game.".L10N("Client:Main:LockGameNotificationV2"));

        protected virtual void SharedColorsNotification() =>
            AddNotice("Multiple human players cannot share the same color.".L10N("Client:Main:SharedColorsNotification"));

        protected virtual void AISpectatorsNotification() =>
            AddNotice("AI players don't enjoy spectating matches. They want some action!".L10N("Client:Main:AISpectatorsNotification"));

        protected virtual void SharedStartingLocationNotification() =>
            AddNotice("Multiple players cannot share the same starting location on this map.".L10N("Client:Main:SharedStartingLocationNotification"));

        protected virtual void NotVerifiedNotification(int playerIndex)
        {
            if (playerIndex > -1 && playerIndex < Players.Count)
                AddNotice(string.Format("Unable to launch game. Player {0} hasn't been verified.".L10N("Client:Main:NotVerifiedNotification"), Players[playerIndex].Name));
        }

        protected virtual void StillInGameNotification(int playerIndex)
        {
            if (playerIndex > -1 && playerIndex < Players.Count)
            {
                AddNotice(String.Format("Unable to launch game. Player {0} is still playing the game you started previously.".L10N("Client:Main:StillInGameNotification"),
                    Players[playerIndex].Name));
            }
        }

        protected virtual void GetReadyNotification()
        {
            AddNotice("The host wants to start the game but cannot because not all players are ready!".L10N("Client:Main:GetReadyNotification"));

            if (!IsHost && FindLocalPlayer() is PlayerInfo localPlayer && !IsPlayerReady(localPlayer))
                sndGetReadySound.Play();
        }

        /// <summary>
        /// Checks whether the specified player counts as ready.
        /// </summary>
        protected virtual bool IsPlayerReady(PlayerInfo player) => player.Ready;

        protected virtual void InsufficientPlayersNotification()
        {
            if (GameModeMap == null)
                return;

            AddNotice(string.Format("Unable to launch game: {0} cannot be played with fewer than {1} players".L10N("Client:Main:InsufficientPlayersNotificationV2"),
                GameModeMap.ToString(), GameModeMap.MinPlayers));
        }

        protected virtual void TooManyPlayersNotification()
        {
            if (GameModeMap == null)
                return;

            AddNotice(string.Format("Unable to launch game: {0} cannot be played with more than {1} players.".L10N("Client:Main:TooManyPlayersNotificationV2"),
                GameModeMap.ToString(), GameModeMap.MaxPlayers));
        }

        public virtual void Clear()
        {
            StopLaunchCountdown();
            autoLaunchMapChangePending = false;
            autoLaunchDelayTimer.Pause();

            if (!IsHost)
                AIPlayers.Clear();

            Players.Clear();
        }

        protected override void OnGameOptionChanged()
        {
            base.OnGameOptionChanged();

            ClearReadyStatuses();
            CopyPlayerDataToUI();
        }

        protected override void ClearReadyStatuses(bool resetAutoReady = false)
        {
            base.ClearReadyStatuses(resetAutoReady);

            CancelPendingLaunch(LaunchCancelReason.LobbyChanged);
        }

        protected abstract void HostLaunchGame();

        protected override void CopyPlayerDataFromUI(object sender, EventArgs e)
        {
            if (PlayerUpdatingInProgress)
                return;

            if (IsHost)
            {
                base.CopyPlayerDataFromUI(sender, e);
                BroadcastPlayerOptions();
                return;
            }

            int mTopIndex = Players.FindIndex(p => p.Name == ProgramConstants.PLAYERNAME);

            if (mTopIndex == -1)
                return;

            int requestedSide = ddPlayerSides[mTopIndex].SelectedIndex;
            int requestedColor = ddPlayerColors[mTopIndex].SelectedIndex;
            int requestedStart = ddPlayerStarts[mTopIndex].SelectedIndex;
            int requestedTeam = ddPlayerTeams[mTopIndex].SelectedIndex;

            RequestPlayerOptions(requestedSide, requestedColor, requestedStart, requestedTeam);
        }

        protected override void CopyPlayerDataToUI()
        {
            if (Players.Count + AIPlayers.Count > MAX_PLAYER_COUNT)
                return;

            base.CopyPlayerDataToUI();

            ClearPingIndicators();

            if (IsHost)
            {
                for (int pId = 1; pId < Players.Count; pId++)
                    ddPlayerNames[pId].AllowDropDown = true;
            }

            // Player statuses
            for (int pId = 0; pId < Players.Count; pId++)
            {
                /* if (pId != 0 && !Players[pId].HashReceived) // If player is not verified (not counting the host)
                {
                    StatusIndicators[pId].SwitchTexture("error");
                }
                else */
                if (Players[pId].IsInGame) // If player is ingame
                {
                    StatusIndicators[pId].SwitchTexture(PlayerSlotState.InGame);
                }
                else if (pId == 0) // If player is host
                {
                    StatusIndicators[pId].SwitchTexture(Locked ? PlayerSlotState.Ready : PlayerSlotState.NotReady); // Display room lock
                }
                else
                {
                    StatusIndicators[pId].SwitchTexture(IsPlayerReady(Players[pId]) ? PlayerSlotState.Ready : PlayerSlotState.NotReady);
                }

                UpdatePlayerPingIndicator(Players[pId]);
            }

            // AI statuses
            for (int aiId = 0; aiId < AIPlayers.Count; aiId++)
            {
                StatusIndicators[aiId + Players.Count].SwitchTexture(
                    IsPlayerSpectator(AIPlayers[aiId]) ? PlayerSlotState.Error : PlayerSlotState.AI);

                if (IsPlayerSpectator(AIPlayers[aiId]))
                    StatusIndicators[aiId + Players.Count].ToolTip.Text += Environment.NewLine + "AI players can't be spectators.".L10N("Client:ClientGUI:AICantSpec");
            }

            // Empty slot statuses
            for (int i = AIPlayers.Count + Players.Count; i < MAX_PLAYER_COUNT; i++)
            {
                StatusIndicators[i].SwitchTexture(PlayerSlotState.Empty);
            }
        }

        protected override void UpdateDifficultyDropdown()
        {
            base.UpdateDifficultyDropdown();

            if (!IsHost && ddDifficulty != null)
                ddDifficulty.AllowDropDown = false;
        }

        protected virtual void ClearPingIndicators()
        {
            foreach (XNAClientDropDown dd in ddPlayerNames)
            {
                dd.Items[0].Texture = null;
                dd.ToolTip.Text = string.Empty;
            }
        }

        /// <summary>
        /// Updates the ping indicator for a player.
        /// </summary>
        /// <param name="pInfo">The player to update</param>
        protected virtual void UpdatePlayerPingIndicator(PlayerInfo pInfo)
        {
            UpdatePlayerPingIndicator(pInfo, null, null);
        }

        /// <summary>
        /// Updates the ping indicator and tooltip for a player, optionally showing negotiation status.
        /// </summary>
        /// <param name="pInfo">The player to update</param>
        /// <param name="negotiationStatus">Optional negotiation status to override ping display</param>
        /// <param name="tooltipText">Optional custom tooltip text</param>
        protected virtual void UpdatePlayerPingIndicator(PlayerInfo pInfo,
            NegotiationStatus? negotiationStatus = null,
            string? tooltipText = null)
        {
            XNAClientDropDown ddPlayerName = ddPlayerNames[pInfo.Index];

            Texture2D texture;
            if (negotiationStatus.HasValue)
            {
                texture = negotiationStatus.Value switch
                {
                    NegotiationStatus.InProgress => NegotiationTextures[0], // negotiating.png
                    NegotiationStatus.Failed => NegotiationTextures[1],     // negotiationFailed.png
                    NegotiationStatus.Succeeded => GetTextureForPing(pInfo.Ping), // Show ping icon on success
                    _ => GetTextureForPing(pInfo.Ping) // NotStarted or unknown
                };
            }
            else
            {
                texture = GetTextureForPing(pInfo.Ping);
            }

            ddPlayerName.Items[0].Texture = texture;
            ddPlayerName.ToolTip.Text = tooltipText ?? ("Ping:".L10N("Client:Main:PlayerInfoPing") + " " + pInfo.Ping.ToString());
        }

        private Texture2D blankPingTexture;

        /// <summary>
        /// Replaces a player's ping icon with a transparent placeholder of the same size,
        /// keeping the player's name aligned with rows that do show a ping icon.
        /// Used for the local player in V3 dynamic mode, where there is no connection
        /// to yourself to show a ping for.
        /// </summary>
        protected void HidePlayerPingIndicator(PlayerInfo pInfo)
        {
            blankPingTexture ??= AssetLoader.CreateTexture(Color.Transparent, PingTextures[0].Width, PingTextures[0].Height);

            XNAClientDropDown ddPlayerName = ddPlayerNames[pInfo.Index];
            ddPlayerName.Items[0].Texture = blankPingTexture;
            ddPlayerName.ToolTip.Text = string.Empty;
        }

        protected virtual Texture2D GetTextureForPing(PingValue ping) => PingQualityVisuals.GetTexture(PingTextures, ping);

        protected abstract void BroadcastPlayerOptions();

        protected abstract void BroadcastPlayerExtraOptions();

        protected abstract void RequestPlayerOptions(int side, int color, int start, int team);

        protected abstract void RequestReadyStatus();

        // this public as it is used by the main lobby to notify the user of invitation failure
        public void AddWarning(string message)
        {
            AddNotice(message, Color.Yellow);
        }

        protected override bool AllowPlayerOptionsChange() => IsHost;

        protected override void ChangeMap(GameModeMap gameModeMap)
        {
            base.ChangeMap(gameModeMap);

            bool resetAutoReady = gameModeMap?.GameMode == null || gameModeMap?.Map == null;

            ClearReadyStatuses(resetAutoReady);

            if ((LastMapChangeWasInvalid || resetAutoReady) && chkAutoReady.Checked)
                RequestReadyStatus();

            LastMapChangeWasInvalid = resetAutoReady;

            DelayAutoLaunchAfterMapChange();

            //if (IsHost)
            //    OnGameOptionChanged();
        }

        protected override void ToggleFavoriteMap()
        {
            base.ToggleFavoriteMap();

            if ((GameModeMap != null && GameModeMap.IsFavorite) || !IsHost)
                return;

            RefreshForFavoriteMapRemoved();
        }

        protected override MatchNetwork GetMatchNetwork() => new()
        {
            FrameSendRate = FrameSendRate,
            MaxAhead = MaxAhead,
            Protocol = ProtocolVersion,
            Session = GetMatchSession(),
        };

        /// <summary>
        /// Returns how the local player's game joins the match, or null if it can't.
        /// </summary>
        protected abstract MatchSession GetMatchSession();

        protected override int GetDefaultMapRankIndex(GameModeMap gameModeMap)
        {
            if (gameModeMap.MaxPlayers > 3)
                return StatisticsManager.Instance.GetCoopRankForDefaultMap(gameModeMap.Map.UntranslatedName, gameModeMap.MaxPlayers);

            if (StatisticsManager.Instance.HasWonMapInPvP(gameModeMap.Map.UntranslatedName, gameModeMap.GameMode.UntranslatedUIName, gameModeMap.MaxPlayers))
                return 2;

            return -1;
        }

        public void SwitchOn() => Enable();

        public void SwitchOff() => Disable();

        public abstract string GetSwitchName();

        protected override void UpdateMapPreviewBoxEnabledStatus()
        {
            if (Map != null && GameMode != null)
            {
                bool disablestartlocs = GameModeMap.ForceRandomStartLocations || GetPlayerExtraOptions().IsForceRandomStarts;
                MapPreviewBox.EnableContextMenu = disablestartlocs ? false : IsHost;
                MapPreviewBox.EnableStartLocationSelection = !disablestartlocs;
            }
            else
            {
                MapPreviewBox.EnableContextMenu = IsHost;
                MapPreviewBox.EnableStartLocationSelection = true;
            }
        }

        protected override bool UpdateLaunchGameButtonStatus()
        {
            // The button is disabled in the first second of the countdown,
            // so that a double click on it doesn't cancel the launch right away.
            if (IsHost)
                btnLaunchGame.Enabled = base.UpdateLaunchGameButtonStatus() && GameMode != null && Map != null && launchCountdownSecondsLeft != LAUNCH_COUNTDOWN_SECONDS;
            else
                btnLaunchGame.Enabled = base.UpdateLaunchGameButtonStatus() && !chkAutoReady.Checked;

            return btnLaunchGame.Enabled;
        }
    }
}
