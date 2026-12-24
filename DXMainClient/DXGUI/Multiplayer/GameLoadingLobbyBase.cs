using ClientCore;
using ClientCore.Statistics;
using ClientGUI;
using DTAClient.Domain;
using DTAClient.Domain.Multiplayer;
using ClientCore.Extensions;
using ClientCore.Launch;
using ClientCore.Launch.Spawner;
using Microsoft.Xna.Framework;
using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DTAClient.DXGUI.Multiplayer
{
    /// <summary>
    /// An abstract base class for a multiplayer game loading lobby.
    /// </summary>
    public abstract class GameLoadingLobbyBase : INItializableWindow, ISwitchable
    {
        public GameLoadingLobbyBase(WindowManager windowManager, DiscordHandler discordHandler) : base(windowManager)
        {
            this.discordHandler = discordHandler;
        }

        public event EventHandler GameLeft;

        /// <summary>
        /// The list of players in the current saved game.
        /// </summary>
        protected List<SavedGamePlayer> SGPlayers = new List<SavedGamePlayer>();

        /// <summary>
        /// The list of players in the game lobby.
        /// </summary>
        protected List<PlayerInfo> Players = new List<PlayerInfo>();

        protected bool IsHost = false;

        protected DiscordHandler discordHandler;

        protected XNAClientDropDown ddSavedGame;

        protected ChatListBox lbChatMessages;
        protected XNATextBox tbChatInput;

        protected EnhancedSoundEffect sndGetReadySound;
        protected EnhancedSoundEffect sndJoinSound;
        protected EnhancedSoundEffect sndLeaveSound;
        protected EnhancedSoundEffect sndMessageSound;

        protected XNALabel[] lblPlayerNames;

        protected XNALabel lblMapNameValue;
        protected XNALabel lblGameModeValue;

        protected XNAClientButton btnLoadGame;
        protected XNAClientButton btnLeaveGame;

        protected int CoopDifficulty;

        private List<MultiplayerColor> MPColors = new List<MultiplayerColor>();

        private string loadedGameID;

        protected string savedMapSHA1 = string.Empty;
        protected string savedBroadcastOptionValues = string.Empty;

        private bool isSettingUp = false;
        private FileSystemWatcher fsw;

        private int uniqueGameId = 0;
        private DateTime gameLoadTime;
        private bool gameLaunched;

        public override void Initialize()
        {
            CoopDifficulty = -1;

            Name = "GameLoadingLobby";
            ClientRectangle = new Rectangle(0, 0, 590, 510);
            BackgroundTexture = AssetLoader.LoadTexture("loadmpsavebg.png");
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

            base.Initialize();

            lblPlayerNames = new XNALabel[8];
            for (int i = 0; i < 8; i++)
                lblPlayerNames[i] = FindChild<XNALabel>("lblPlayerName" + i);

            lblMapNameValue = FindChild<XNALabel>(nameof(lblMapNameValue));
            lblGameModeValue = FindChild<XNALabel>(nameof(lblGameModeValue));

            ddSavedGame = FindChild<XNAClientDropDown>(nameof(ddSavedGame));
            ddSavedGame.SelectedIndexChanged += DdSavedGame_SelectedIndexChanged;

            lbChatMessages = FindChild<ChatListBox>(nameof(lbChatMessages));

            tbChatInput = FindChild<XNATextBox>(nameof(tbChatInput));
            tbChatInput.EnterPressed += TbChatInput_EnterPressed;

            btnLoadGame = FindChild<XNAClientButton>(nameof(btnLoadGame));
            btnLoadGame.LeftClick += BtnLoadGame_LeftClick;

            btnLeaveGame = FindChild<XNAClientButton>(nameof(btnLeaveGame));
            btnLeaveGame.LeftClick += BtnLeaveGame_LeftClick;

            sndJoinSound = new EnhancedSoundEffect("joingame.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundGameLobbyJoinCooldown);
            sndLeaveSound = new EnhancedSoundEffect("leavegame.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundGameLobbyLeaveCooldown);
            sndMessageSound = new EnhancedSoundEffect("message.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundMessageCooldown);
            sndGetReadySound = new EnhancedSoundEffect("getready.wav", 0.0, 0.0, ClientConfiguration.Instance.SoundGameLobbyGetReadyCooldown);

            MPColors = MultiplayerColor.LoadColors();

            WindowManager.CenterControlOnScreen(this);

            if (SavedGameManager.AreSavedGamesAvailable())
            {
                fsw = new FileSystemWatcher(SafePath.CombineDirectoryPath(ProgramConstants.GamePath, "Saved Games"), "*.NET");
                fsw.EnableRaisingEvents = false;
                fsw.Created += fsw_Created;
                fsw.Changed += fsw_Created;
            }
        }

        /// <summary>
        /// Updates Discord Rich Presence with actual information.
        /// </summary>
        /// <param name="resetTimer">Whether to restart the "Elapsed" timer or not</param>
        protected abstract void UpdateDiscordPresence(bool resetTimer = false);

        /// <summary>
        /// Resets Discord Rich Presence to default state.
        /// </summary>
        protected void ResetDiscordPresence() => discordHandler.UpdatePresence();

        private void BtnLeaveGame_LeftClick(object sender, EventArgs e) => LeaveGame();

        protected virtual void LeaveGame()
        {
            GameLeft?.Invoke(this, EventArgs.Empty);
            ResetDiscordPresence();
        }

        private void fsw_Created(object sender, FileSystemEventArgs e) =>
            AddCallback(new Action<FileSystemEventArgs>(HandleFSWEvent), e);

        private void HandleFSWEvent(FileSystemEventArgs e)
        {
            Logger.Log("FSW Event: " + e.FullPath);

            if (Path.GetFileName(e.FullPath) == "SAVEGAME.NET")
            {
                SavedGameManager.RenameSavedGame();
            }
        }

        private void BtnLoadGame_LeftClick(object sender, EventArgs e)
        {
            if (!IsHost)
            {
                RequestReadyStatus();
                return;
            }

            if (Players.Find(p => !p.Ready) != null)
            {
                GetReadyNotification();
                return;
            }

            if (Players.Count != SGPlayers.Count)
            {
                NotAllPresentNotification();
                return;
            }

            HostStartGame();
        }

        protected abstract void RequestReadyStatus();

        protected virtual void GetReadyNotification()
        {
            AddNotice("The game host wants to load the game but cannot because not all players are ready!".L10N("Client:Main:GetReadyPlease"));

            if (!IsHost && Players.Find(p => p.Name == ProgramConstants.PLAYERNAME)?.Ready == false)
                sndGetReadySound.Play();
#if WINFORMS

            WindowManager.FlashWindow();
#endif
        }

        protected virtual void NotAllPresentNotification() =>
            AddNotice("You cannot load the game before all players are present.".L10N("Client:Main:NotAllPresent"));

        protected abstract void HostStartGame();

        protected void LoadGame()
        {
            if (ProgramConstants.IsInGame || GameSessionManager.IsGameRunning)
            {
                Logger.Log("LoadGame: Ignoring game start while a game is already running.");
                return;
            }

            PlayerInfo localPlayer = Players.Find(p => p.Name == ProgramConstants.PLAYERNAME);

            if (localPlayer == null)
                return;

            MatchLaunchRequest savedMatch = SavedMatchStore.LoadRequest();

            if (savedMatch == null)
            {
                AddNotice("The saved match can't be read, so it can't be loaded.".L10N("Client:Main:SavedMatchUnreadable"));
                return;
            }

            int sgIndex = (ddSavedGame.Items.Count - 1) - ddSavedGame.SelectedIndex;

            var request = new SavedMatchLaunchRequest
            {
                Match = savedMatch,
                SaveGameName = string.Format("SVGM_{0}.NET", sgIndex.ToString("D3")),
                LocalPort = localPlayer.Port,
                Players = Players.Select(p => new PlayerEndpoint(p.Name,
                    p == localPlayer ? string.Empty : p.IPAddress, p.Port)).ToList(),
                Tunnel = GetTunnelEndpoint(),
            };

            gameLoadTime = DateTime.Now;

            LaunchResult result = GameSessionManager.Launcher.Launch(request);
            gameLaunched = result.Succeeded;

            if (result.Succeeded)
            {
                result.Session.WhenEnded(_ => SharedUILogic_GameProcessExited());

                if (fsw != null)
                    fsw.EnableRaisingEvents = true;
            }
            else
            {
                LaunchErrorMessage.Show(WindowManager, result);

                // A game that didn't start is cleaned up as if it had exited.
                SharedUILogic_GameProcessExited();
            }

            UpdateDiscordPresence(true);
        }

        private void SharedUILogic_GameProcessExited() =>
            AddCallback(new Action(HandleGameProcessExited), null);

        protected virtual void HandleGameProcessExited()
        {
            if (fsw != null)
                fsw.EnableRaisingEvents = false;

            var matchStatistics = StatisticsManager.Instance.GetMatchWithGameID(uniqueGameId);

            if (gameLaunched && matchStatistics != null)
            {
                int oldLength = matchStatistics.LengthInSeconds;
                int newLength = matchStatistics.LengthInSeconds +
                    (int)(DateTime.Now - gameLoadTime).TotalSeconds;

                matchStatistics.ParseStatistics(ProgramConstants.GamePath,
                    ClientConfiguration.Instance.LocalGame, true);

                matchStatistics.LengthInSeconds = newLength;

                StatisticsManager.Instance.SaveDatabase();
            }
            UpdateDiscordPresence(true);
        }

        /// <summary>
        /// Returns where the game sends its traffic, or null to keep what the saved spawn.ini says.
        /// </summary>
        protected virtual TunnelEndpoint GetTunnelEndpoint() => null;

        /// <summary>
        /// Converts a co-op AI handicap level into an index into <see cref="ProgramConstants.DIFFICULTY_NAMES"/>,
        /// the same value the game lobbies broadcast, or -1 when there is none.
        /// </summary>
        private static int GetDifficultyIndex(int coopDifficultyLevel)
        {
            int difficultyIndex = ProgramConstants.DIFFICULTY_NAMES.Count - 1 - coopDifficultyLevel;

            if (coopDifficultyLevel < 0 || difficultyIndex < 0)
                return -1;

            return difficultyIndex;
        }

        protected void AddNotice(string notice) => AddNotice(notice, Color.White);

        protected abstract void AddNotice(string message, Color color);

        /// <summary>
        /// Refreshes the UI  based on the latest saved game
        /// and information in the saved spawn.ini file, as well
        /// as information on whether the local player is the host of the game.
        /// </summary>
        public virtual void Refresh(bool isHost)
        {
            isSettingUp = true;
            IsHost = isHost;

            SGPlayers.Clear();
            Players.Clear();
            ddSavedGame.Items.Clear();
            lbChatMessages.Clear();
            lbChatMessages.TopIndex = 0;

            ddSavedGame.AllowDropDown = isHost;
            btnLoadGame.Text = isHost ? "Load Game".L10N("Client:Main:ButtonLoadGame") : "I'm Ready".L10N("Client:Main:ButtonGetReady");

            SavedMatchInfo savedMatch = SavedMatchStore.LoadInfo();

            loadedGameID = savedMatch.GetGameID("0");
            savedMapSHA1 = savedMatch.MapSHA1;
            savedBroadcastOptionValues = savedMatch.BroadcastedGameOptionValues;
            lblMapNameValue.Tag = savedMatch.UIMapName;
            lblMapNameValue.Text = ((string)lblMapNameValue.Tag).L10N($"INI:Maps:{savedMatch.MapID}:Description");
            lblGameModeValue.Tag = savedMatch.UIGameMode;
            lblGameModeValue.Text = ((string)lblGameModeValue.Tag).L10N($"INI:GameModes:{(string)lblGameModeValue.Tag}:UIName");

            uniqueGameId = savedMatch.GetGameIDNumber(-1);

            int playerCount = savedMatch.GetPlayerCount(0);
            CoopDifficulty = GetDifficultyIndex(savedMatch.CoopDifficultyLevel);

            if (CoopDifficulty >= 0)
                lblMapNameValue.Text += $" ({ProgramConstants.DIFFICULTY_NAMES[CoopDifficulty]})";

            SavedGamePlayer localPlayer = new SavedGamePlayer();
            localPlayer.Name = ProgramConstants.PLAYERNAME;
            localPlayer.ColorIndex = MPColors.FindIndex(
                c => c.GameColorIndex == savedMatch.LocalPlayerColor);

            SGPlayers.Add(localPlayer);

            for (int i = 1; i < playerCount; i++)
            {
                SavedGamePlayer sgPlayer = new SavedGamePlayer();
                sgPlayer.Name = savedMatch.GetOtherPlayerName(i, "Unknown player".L10N("Client:Main:UnknownPlayer"));
                sgPlayer.ColorIndex = MPColors.FindIndex(
                    c => c.GameColorIndex == savedMatch.GetOtherPlayerColor(i));

                SGPlayers.Add(sgPlayer);
            }

            for (int i = 0; i < SGPlayers.Count; i++)
            {
                lblPlayerNames[i].Enabled = true;
                lblPlayerNames[i].Visible = true;
            }

            for (int i = SGPlayers.Count; i < 8; i++)
            {
                lblPlayerNames[i].Enabled = false;
                lblPlayerNames[i].Visible = false;
            }

            List<string> timestamps = SavedGameManager.GetSaveGameTimestamps();
            timestamps.Reverse(); // Most recent saved game first

            timestamps.ForEach(ts => ddSavedGame.AddItem(ts));

            if (ddSavedGame.Items.Count > 0)
                ddSavedGame.SelectedIndex = 0;

            CopyPlayerDataToUI();
            isSettingUp = false;
        }

        protected void CopyPlayerDataToUI()
        {
            for (int i = 0; i < SGPlayers.Count; i++)
            {
                SavedGamePlayer sgPlayer = SGPlayers[i];

                PlayerInfo pInfo = Players.Find(p => p.Name == SGPlayers[i].Name);

                XNALabel playerLabel = lblPlayerNames[i];

                if (pInfo == null)
                {
                    playerLabel.RemapColor = Color.Gray;
                    playerLabel.Text = sgPlayer.Name + " " + "(Not present)".L10N("Client:Main:NotPresentSuffix");
                    continue;
                }

                playerLabel.RemapColor = sgPlayer.ColorIndex > -1 ? MPColors[sgPlayer.ColorIndex].XnaColor
                    : Color.White;
                playerLabel.Text = pInfo.Ready ? sgPlayer.Name : sgPlayer.Name + " " + "(Not Ready)".L10N("Client:Main:NotReadySuffix");
            }
        }

        protected virtual string GetIPAddressForPlayer(PlayerInfo pInfo) => "0.0.0.0";

        private void DdSavedGame_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!IsHost)
                return;

            for (int i = 1; i < Players.Count; i++)
                Players[i].Ready = false;

            CopyPlayerDataToUI();

            if (!isSettingUp)
                BroadcastOptions();
            UpdateDiscordPresence();
        }

        private void TbChatInput_EnterPressed(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(tbChatInput.Text))
                return;

            SendChatMessage(tbChatInput.Text);
            tbChatInput.Text = string.Empty;
        }

        /// <summary>
        /// Override in a derived class to broadcast player ready statuses and the selected
        /// saved game to players.
        /// </summary>
        protected abstract void BroadcastOptions();

        protected abstract void SendChatMessage(string message);

        public override void Draw(GameTime gameTime)
        {
            Renderer.FillRectangle(new Rectangle(0, 0, WindowManager.RenderResolutionX, WindowManager.RenderResolutionY),
                new Color(0, 0, 0, 255));

            base.Draw(gameTime);
        }

        public void SwitchOn() => Enable();

        public void SwitchOff() => Disable();

        public abstract string GetSwitchName();
    }
}
