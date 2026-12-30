using ClientCore;
using ClientGUI;
using DTAClient.Domain;
using DTAClient.Domain.LAN;
using DTAClient.Domain.Multiplayer;
using DTAClient.Domain.Multiplayer.CnCNet;
using DTAClient.Domain.Multiplayer.LAN;
using DTAClient.DXGUI.Multiplayer.GameLobby;
using DTAClient.Online;
using ClientCore.Extensions;
using Microsoft.Xna.Framework;
using Rampastring.Tools;
using Rampastring.XNAUI;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace DTAClient.DXGUI.Multiplayer
{
    class LANGameLoadingLobby : GameLoadingLobbyBase
    {
        private const double DROPOUT_TIMEOUT = 20.0;
        private const double GAME_BROADCAST_INTERVAL = 2.0;

        private const int HANDSHAKE_TIMEOUT_MS = 10000;

        private const string OPTIONS_COMMAND = "OPTS";
        private const string GAME_LAUNCH_COMMAND = "START";
        private const string READY_STATUS_COMMAND = "READY";
        private const string CHAT_COMMAND = "CHAT";
        private const string PLAYER_QUIT_COMMAND = "QUIT";
        private const string PLAYER_JOIN_COMMAND = "JOIN";
        private const string FILE_HASH_COMMAND = "FHASH";

        public LANGameLoadingLobby(
            WindowManager windowManager,
            LANColor[] chatColors,
            MapLoader mapLoader,
            DiscordHandler discordHandler
            ) : base(windowManager, discordHandler)
        {
            encoding = ProgramConstants.LAN_ENCODING;
            this.chatColors = chatColors;
            this.mapLoader = mapLoader;

            localGame = ClientConfiguration.Instance.LocalGame;

            hostCommandHandlers = new LANServerCommandHandler[]
            {
                new ServerStringCommandHandler(CHAT_COMMAND, Server_HandleChatMessage),
                new ServerStringCommandHandler(FILE_HASH_COMMAND, Server_HandleFileHashMessage),
                new ServerNoParamCommandHandler(READY_STATUS_COMMAND, Server_HandleReadyRequest),
            };

            playerCommandHandlers = new LANClientCommandHandler[]
            {
                new ClientStringCommandHandler(CHAT_COMMAND, Client_HandleChatMessage),
                new ClientStringCommandHandler(OPTIONS_COMMAND, Client_HandleOptionsMessage),
                new ClientNoParamCommandHandler(GAME_LAUNCH_COMMAND, Client_HandleStartCommand),
                new ClientNoParamCommandHandler(PLAYER_QUIT_COMMAND, HandleHostQuit),
            };

            WindowManager.GameClosing += WindowManager_GameClosing;
        }

        private void WindowManager_GameClosing(object sender, EventArgs e)
        {
            if (client != null && client.Connected)
                Clear();
        }

        public event EventHandler<LobbyNotificationEventArgs> LobbyNotification;
        public event EventHandler<GameBroadcastEventArgs> GameBroadcast;

        private TcpListener listener;
        private TcpClient client;

        private IPEndPoint hostEndPoint;
        private LANColor[] chatColors;
        private readonly MapLoader mapLoader;
        private int chatColorIndex;
        private Encoding encoding;

        private LANServerCommandHandler[] hostCommandHandlers;
        private LANClientCommandHandler[] playerCommandHandlers;

        private TimeSpan timeSinceGameBroadcast = TimeSpan.Zero;

        private TimeSpan timeSinceLastReceivedCommand = TimeSpan.Zero;

        private string overMessage = string.Empty;

        private string localGame;

        private string localFileHash;

        private IReadOnlyList<GameMode> gameModes => mapLoader.GameModes;

        private int loadedGameId;

        private bool started = false;
        private volatile bool leaving;
        private int sessionId;
        private readonly LANHandshakeLimiter handshakeLimiter = new LANHandshakeLimiter();

        public override void Initialize()
        {
            base.Initialize();

            // CnCNetGameLoadingLobby shares the INI file with this window, but there are no tunnels in LAN games
            FindChild<XNAClientButton>("btnChangeTunnel").Disable();
        }

        public bool SetUp(bool isHost,
            IPEndPoint hostEndPoint, TcpClient client,
            int loadedGameId)
        {
            if (isHost && !StartHosting())
                return false;

            leaving = false;
            sessionId++;
            Refresh(isHost);

            this.hostEndPoint = hostEndPoint;

            this.loadedGameId = loadedGameId;

            started = false;

            if (isHost)
            {
                Thread thread = new Thread(ListenForClients);
                thread.Start();

                byte[] buffer = encoding.GetBytes(PLAYER_JOIN_COMMAND +
                    ProgramConstants.LAN_DATA_SEPARATOR + ProgramConstants.PLAYERNAME +
                    ProgramConstants.LAN_DATA_SEPARATOR + loadedGameId);

                this.client.GetStream().Write(buffer, 0, buffer.Length);
                this.client.GetStream().Flush();

                var fhc = new FileHashCalculator();
                fhc.CalculateHashes();
                localFileHash = fhc.GetCompleteHash();
            }
            else
            {
                this.client = client;
            }

            new Thread(HandleServerCommunication).Start();

            if (IsHost)
                CopyPlayerDataToUI();

            WindowManager.SelectedControl = tbChatInput;
            return true;
        }

        public void PostJoin()
        {
            var fhc = new FileHashCalculator();
            fhc.CalculateHashes();
            SendMessageToHost(FILE_HASH_COMMAND + " " + fhc.GetCompleteHash());
            UpdateDiscordPresence(true);
        }

        #region Server code

        private bool StartHosting()
        {
            try
            {
                listener = new TcpListener(IPAddress.Any, ProgramConstants.LAN_GAME_LOBBY_PORT);
                listener.Start();

                this.client = new TcpClient();
                this.client.Connect("127.0.0.1", ProgramConstants.LAN_GAME_LOBBY_PORT);
                return true;
            }
            catch (SocketException ex)
            {
                Logger.Log("Failed to start hosting the LAN game loading lobby: " + ex.ToString());
                listener?.Stop();
                this.client?.Close();
                XNAMessageBox.Show(WindowManager, "Error".L10N("Client:Main:Error"),
                    string.Format("Unable to host the game because TCP port {0} could not be opened. It may already be in use by another program.".L10N("Client:Main:LANListenerStartFailed"),
                    ProgramConstants.LAN_GAME_LOBBY_PORT));
                return false;
            }
        }

        private void ListenForClients()
        {
            while (true)
            {
                TcpClient client;

                try
                {
                    client = listener.AcceptTcpClient();
                }
                catch (Exception ex)
                {
                    Logger.Log("Listener error: " + ex.ToString());
                    break;
                }

                Logger.Log("New client connected from " + ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString());

                if (!handshakeLimiter.TryBegin())
                {
                    Logger.Log("Dropping client because there are too many pending connections.");
                    client.Close();
                    continue;
                }

                LANPlayerInfo lpInfo = new LANPlayerInfo(encoding);
                lpInfo.SetClient(client);

                Thread thread = new Thread(() =>
                {
                    try
                    {
                        HandleClientConnection(lpInfo);
                    }
                    finally
                    {
                        handshakeLimiter.End();
                    }
                })
                {
                    IsBackground = true
                };
                thread.Start();
            }
        }

        private void HandleClientConnection(object clientInfo)
        {
            var lpInfo = (LANPlayerInfo)clientInfo;

            lpInfo.TcpClient.ReceiveTimeout = HANDSHAKE_TIMEOUT_MS;

            byte[] message = new byte[1024];

            while (true)
            {
                int bytesRead = 0;

                try
                {
                    bytesRead = lpInfo.TcpClient.GetStream().Read(message, 0, message.Length);
                }
                catch (Exception ex)
                {
                    Logger.Log("Socket error with client " + lpInfo.IPAddress + "; removing. Message: " + ex.ToString());
                    break;
                }

                if (bytesRead == 0)
                {
                    Logger.Log("Connect attempt from " + lpInfo.IPAddress + " failed! (0 bytes read)");

                    break;
                }

                string msg = encoding.GetString(message, 0, bytesRead);

                string[] command = msg.Split(ProgramConstants.LAN_MESSAGE_SEPARATOR);
                string[] parts = command[0].Split(ProgramConstants.LAN_DATA_SEPARATOR);

                if (parts.Length != 3)
                    break;

                string name = parts[1].Trim();
                int loadedGameId = Conversions.IntFromString(parts[2], -1);

                if (parts[0] == "JOIN" && NameValidator.IsValidLANPlayerName(name)
                    && loadedGameId == this.loadedGameId)
                {
                    lpInfo.Name = name;

                    // Remove the read timeout set when the client was waiting for JOIN. Now that players have joined, they might be silent for much longer.
                    lpInfo.TcpClient.ReceiveTimeout = 0;

                    AddCallback(new Action<LANPlayerInfo>(AddPlayer), lpInfo);

                    return;
                }

                break;
            }

            if (lpInfo.TcpClient.Connected)
                lpInfo.TcpClient.Close();
        }

        private void AddPlayer(LANPlayerInfo lpInfo)
        {
            if (Players.Find(p => p.Name == lpInfo.Name) != null ||
                Players.Count >= SGPlayers.Count ||
                SGPlayers.Find(p => p.Name == lpInfo.Name) == null)
            {
                lpInfo.TcpClient.Close();
                return;
            }

            if (Players.Count == 0)
                lpInfo.Ready = true;

            Players.Add(lpInfo);

            lpInfo.MessageReceived += LpInfo_MessageReceived;
            lpInfo.ConnectionLost += LpInfo_ConnectionLost;

            sndJoinSound.Play();

            AddNotice(string.Format("{0} connected from {1}".L10N("Client:Main:PlayerFromIP"), lpInfo.Name, lpInfo.IPAddress));
            lpInfo.StartReceiveLoop();

            CopyPlayerDataToUI();
            BroadcastOptions();
            UpdateDiscordPresence();
        }

        private void LpInfo_ConnectionLost(object sender, EventArgs e)
        {
            AddCallback(new Action<LANPlayerInfo>(HandleConnectionLost), (LANPlayerInfo)sender);
        }

        private void HandleConnectionLost(LANPlayerInfo lpInfo)
        {
            CleanUpPlayer(lpInfo);
            Players.Remove(lpInfo);

            AddNotice(string.Format("{0} has left the game.".L10N("Client:Main:PlayerLeftGame"), lpInfo.Name));

            sndLeaveSound.Play();

            CopyPlayerDataToUI();
            BroadcastOptions();
            UpdateDiscordPresence();
        }

        private void LpInfo_MessageReceived(object sender, NetworkMessageEventArgs e)
        {
            AddCallback(new Action<string, LANPlayerInfo>(HandleClientMessage),
                e.Message, (LANPlayerInfo)sender);
        }

        private void HandleClientMessage(string data, LANPlayerInfo lpInfo)
        {
            lpInfo.TimeSinceLastReceivedMessage = TimeSpan.Zero;

            foreach (var cmdHandler in hostCommandHandlers)
            {
                if (cmdHandler.Handle(lpInfo, data))
                    return;
            }

            Logger.Log("Unknown LAN command from " + lpInfo.ToString() + " : " + data);
        }

        private void CleanUpPlayer(LANPlayerInfo lpInfo)
        {
            lpInfo.MessageReceived -= LpInfo_MessageReceived;
            lpInfo.ConnectionLost -= LpInfo_ConnectionLost;
            lpInfo.TcpClient.Close();
        }

        #endregion

        private void HandleServerCommunication()
        {
            byte[] message = new byte[1024];

            var msg = string.Empty;

            int bytesRead = 0;

            int mySessionId = sessionId;

            if (!client.Connected)
                return;

            var stream = client.GetStream();

            while (true)
            {
                bytesRead = 0;

                try
                {
                    bytesRead = stream.Read(message, 0, message.Length);
                }
                catch (Exception ex)
                {
                    if (leaving)
                        break;

                    Logger.Log("Reading data from the server failed! Message: " + ex.ToString());
                    AddCallback(() =>
                    {
                        if (sessionId == mySessionId)
                            LeaveGame();
                    });
                    break;
                }

                if (bytesRead > 0)
                {
                    msg = encoding.GetString(message, 0, bytesRead);

                    msg = overMessage + msg;
                    List<string> commands = new List<string>();

                    while (true)
                    {
                        int index = msg.IndexOf(ProgramConstants.LAN_MESSAGE_SEPARATOR);

                        if (index == -1)
                        {
                            overMessage = msg;
                            break;
                        }
                        else
                        {
                            commands.Add(msg.Substring(0, index));
                            msg = msg.Substring(index + 1);
                        }
                    }

                    if (overMessage.Length > ProgramConstants.LAN_MAX_MESSAGE_BUFFER_LENGTH)
                    {
                        Logger.Log("The server sent an oversized message.");
                        overMessage = string.Empty;

                        AddCallback(() =>
                        {
                            if (sessionId == mySessionId)
                                LeaveGame();
                        });

                        break;
                    }

                    foreach (string cmd in commands)
                    {
                        string capturedCmd = cmd;
                        AddCallback(() =>
                        {
                            if (sessionId == mySessionId)
                                HandleMessageFromServer(capturedCmd);
                        });
                    }

                    continue;
                }

                if (leaving)
                    break;

                Logger.Log("Reading data from the server failed (0 bytes received)!");
                AddCallback(() => { if (sessionId == mySessionId) LeaveGame(); });
                break;
            }
        }

        private void HandleMessageFromServer(string message)
        {
            timeSinceLastReceivedCommand = TimeSpan.Zero;

            foreach (var cmdHandler in playerCommandHandlers)
            {
                if (cmdHandler.Handle(message))
                    return;
            }

            Logger.Log("Unknown LAN command from the server: " + message);
        }

        private void HandleHostQuit()
        {
            if (!IsHost && !leaving)
                LeaveGame();
        }

        protected override void LeaveGame()
        {
            if (leaving)
                return;

            Clear();
            Disable();

            base.LeaveGame();
        }

        private void Clear()
        {
            if (IsHost)
            {
                GameBroadcast?.Invoke(this, new GameBroadcastEventArgs("GAMECLOSED"));
                BroadcastMessage(PLAYER_QUIT_COMMAND);
                Players.ForEach(p => CleanUpPlayer((LANPlayerInfo)p));
                Players.Clear();
                listener.Stop();
            }
            else
            {
                SendMessageToHost(PLAYER_QUIT_COMMAND);
            }

            leaving = true;

            if (this.client.Connected)
                this.client.Close();
        }

        protected override void AddNotice(string message, Color color)
        {
            lbChatMessages.AddMessage(null, message, color);
        }

        protected override void BroadcastOptions()
        {
            if (Players.Count > 0)
                Players[0].Ready = true;

            var sb = new ExtendedStringBuilder(OPTIONS_COMMAND + " ", true);
            sb.Separator = ProgramConstants.LAN_DATA_SEPARATOR;

            sb.Append(ddSavedGame.SelectedIndex);

            foreach (PlayerInfo pInfo in Players)
            {
                sb.Append(pInfo.Name);
                sb.Append(Convert.ToInt32(pInfo.Ready));
                sb.Append(pInfo.IPAddress);
            }

            BroadcastMessage(sb.ToString());
        }

        protected override void HostStartGame()
        {
            BroadcastMessage(GAME_LAUNCH_COMMAND);
        }

        protected override void RequestReadyStatus()
        {
            SendMessageToHost(READY_STATUS_COMMAND);
        }

        protected override void SendChatMessage(string message)
        {
            SendMessageToHost(CHAT_COMMAND + " " + chatColorIndex +
                ProgramConstants.LAN_DATA_SEPARATOR + message);

            sndMessageSound.Play();
        }

        #region Server's command handlers

        private void Server_HandleChatMessage(LANPlayerInfo sender, string data)
        {
            string[] parts = data.Split(ProgramConstants.LAN_DATA_SEPARATOR);

            if (parts.Length < 2)
                return;

            int colorIndex = Conversions.IntFromString(parts[0], -1);

            if (colorIndex < 0 || colorIndex >= chatColors.Length)
                return;

            BroadcastMessage(CHAT_COMMAND + " " + sender +
                ProgramConstants.LAN_DATA_SEPARATOR + colorIndex +
                ProgramConstants.LAN_DATA_SEPARATOR + data);
        }

        private void Server_HandleFileHashMessage(LANPlayerInfo sender, string hash)
        {
            if (hash != localFileHash)
                AddNotice(string.Format("{0} - modified files detected! They could be cheating!".L10N("Client:Main:PlayerCheating"), sender.Name), Color.Red);
            sender.HashReceived = true;
        }

        private void Server_HandleReadyRequest(LANPlayerInfo sender)
        {
            if (!sender.Ready)
            {
                sender.Ready = true;
                CopyPlayerDataToUI();
                BroadcastOptions();
            }
        }

        #endregion

        #region Client's command handlers

        private void Client_HandleChatMessage(string data)
        {
            string[] parts = data.Split(ProgramConstants.LAN_DATA_SEPARATOR);

            if (parts.Length < 3)
                return;

            string playerName = parts[0];

            int colorIndex = Conversions.IntFromString(parts[1], -1);

            if (colorIndex < 0 || colorIndex >= chatColors.Length)
                return;

            lbChatMessages.AddMessage(new ChatMessage(playerName,
                chatColors[colorIndex].XNAColor, DateTime.Now, parts[2]));

            sndMessageSound.Play();
        }

        private void Client_HandleOptionsMessage(string data)
        {
            if (IsHost)
                return;

            string[] parts = data.Split(ProgramConstants.LAN_DATA_SEPARATOR);
            const int PLAYER_INFO_PARTS = 3;
            int pCount = (parts.Length - 1) / PLAYER_INFO_PARTS;

            if (pCount * PLAYER_INFO_PARTS + 1 != parts.Length)
                return;

            int savedGameIndex = Conversions.IntFromString(parts[0], -1);
            if (savedGameIndex < 0 || savedGameIndex >= ddSavedGame.Items.Count)
            {
                return;
            }

            ddSavedGame.SelectedIndex = savedGameIndex;

            Players.Clear();

            for (int i = 0; i < pCount; i++)
            {
                int baseIndex = 1 + i * PLAYER_INFO_PARTS;
                string pName = parts[baseIndex];
                bool ready = Conversions.IntFromString(parts[baseIndex + 1], -1) > 0;
                string ipAddress = parts[baseIndex + 2];

                if (!IPAddress.TryParse(ipAddress, out _))
                    return;

                LANPlayerInfo pInfo = new LANPlayerInfo(encoding);
                pInfo.Name = pName;
                pInfo.Ready = ready;
                pInfo.IPAddress = ipAddress;
                Players.Add(pInfo);
            }

            if (Players.Count > 0) // Set IP of host
                Players[0].IPAddress = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();

            CopyPlayerDataToUI();
        }

        private void Client_HandleStartCommand()
        {
            started = true;

            LoadGame();
        }

        #endregion

        /// <summary>
        /// Broadcasts a command to all players in the game as the game host.
        /// </summary>
        /// <param name="message">The command to send.</param>
        private void BroadcastMessage(string message)
        {
            if (!IsHost)
                return;

            foreach (PlayerInfo pInfo in Players)
            {
                var lpInfo = (LANPlayerInfo)pInfo;
                lpInfo.SendMessage(message);
            }
        }

        private void SendMessageToHost(string message)
        {
            if (!client.Connected)
                return;

            byte[] buffer = encoding.GetBytes(
                message + ProgramConstants.LAN_MESSAGE_SEPARATOR);

            NetworkStream ns = client.GetStream();

            try
            {
                ns.Write(buffer, 0, buffer.Length);
                ns.Flush();
            }
            catch
            {
                Logger.Log("Sending message to game host failed!");
            }
        }

        public void SetChatColorIndex(int colorIndex)
        {
            chatColorIndex = colorIndex;
        }

        public override string GetSwitchName()
        {
            return "Load Game".L10N("Client:Main:LoadGameSwitchName");
        }

        public override void Update(GameTime gameTime)
        {
            if (IsHost)
            {
                for (int i = 1; i < Players.Count; i++)
                {
                    LANPlayerInfo lpInfo = (LANPlayerInfo)Players[i];
                    if (!lpInfo.Update(gameTime))
                    {
                        CleanUpPlayer(lpInfo);
                        Players.RemoveAt(i);
                        AddNotice(string.Format("{0} - connection timed out".L10N("Client:Main:PlayerTimeout"), lpInfo.Name));
                        CopyPlayerDataToUI();
                        BroadcastOptions();
                        UpdateDiscordPresence();
                        i--;
                    }
                }

                timeSinceGameBroadcast += gameTime.ElapsedGameTime;

                if (timeSinceGameBroadcast > TimeSpan.FromSeconds(GAME_BROADCAST_INTERVAL))
                {
                    BroadcastGame();
                    timeSinceGameBroadcast = TimeSpan.Zero;
                }
            }
            else
            {
                timeSinceLastReceivedCommand += gameTime.ElapsedGameTime;

                if (timeSinceLastReceivedCommand > TimeSpan.FromSeconds(DROPOUT_TIMEOUT))
                {
                    LobbyNotification?.Invoke(this,
                        new LobbyNotificationEventArgs("Connection to the game host timed out.".L10N("Client:Main:HostConnectTimeOut")));
                    LeaveGame();
                }
            }

            base.Update(gameTime);
        }

        private void BroadcastGame()
        {
            var sb = new ExtendedStringBuilder("GAME ", true);
            sb.Separator = ProgramConstants.LAN_DATA_SEPARATOR;
            sb.Append(ProgramConstants.LAN_PROTOCOL_REVISION);
            sb.Append(ProgramConstants.GAME_VERSION);
            sb.Append(localGame);
            sb.Append((string)lblMapNameValue.Tag);
            sb.Append((string)lblGameModeValue.Tag);
            sb.Append(0); // LoadedGameID
            var sbPlayers = new StringBuilder();
            SGPlayers.ForEach(p => sbPlayers.Append(p.Name + ","));
            sbPlayers.Remove(sbPlayers.Length - 1, 1);
            sb.Append(sbPlayers.ToString());
            sb.Append(Convert.ToInt32(started || Players.Count == SGPlayers.Count));
            sb.Append(1); // IsLoadedGame
            sb.Append(string.Empty); // MapHash
            sb.Append(CoopDifficulty);

            GameBroadcast?.Invoke(this, new GameBroadcastEventArgs(sb.ToString()));
        }

        protected override void HandleGameProcessExited()
        {
            base.HandleGameProcessExited();

            LeaveGame();
        }

        protected override void UpdateDiscordPresence(bool resetTimer = false)
        {
            if (discordHandler == null)
                return;

            PlayerInfo player = Players.Find(p => p.Name == ProgramConstants.PLAYERNAME);
            if (player == null)
                return;
            string currentState = ProgramConstants.IsInGame ? "In Game" : "In Lobby"; // not UI strings

            discordHandler.UpdatePresence(
                (string)lblMapNameValue.Tag, (string)lblGameModeValue.Tag, currentState, "LAN",
                Players.Count, SGPlayers.Count,
                "LAN Game", IsHost, resetTimer);
        }
    }
}
