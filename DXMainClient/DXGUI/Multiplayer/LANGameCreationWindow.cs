using System;

using ClientCore;
using ClientCore.Launch;

using ClientGUI;

using Microsoft.Xna.Framework;

using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace DTAClient.DXGUI.Multiplayer
{
    /// <summary>
    /// A window that makes it possible for a LAN player who's hosting a game
    /// to pick between hosting a new game and hosting a loaded game.
    /// </summary>
    class LANGameCreationWindow : INItializableWindow
    {
        public LANGameCreationWindow(WindowManager windowManager) : base(windowManager)
        {
        }

        public event EventHandler NewGame;
        public event EventHandler<GameLoadEventArgs> LoadGame;

        private XNAButton btnLoadGame;

        public override void Initialize()
        {
            Name = "LANGameCreationWindow";
            BackgroundTexture = AssetLoader.LoadTexture("gamecreationoptionsbg.png");
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;
            ClientRectangle = new Rectangle(0, 0, 447, 77);

            base.Initialize();

            btnLoadGame = FindChild<XNAButton>(nameof(btnLoadGame));
            btnLoadGame.LeftClick += BtnLoadGame_LeftClick;

            FindChild<XNAButton>("btnNewGame").LeftClick += BtnNewGame_LeftClick;
            FindChild<XNAButton>("btnCancel").LeftClick += BtnCancel_LeftClick;

            CenterOnParent();
        }

        private void BtnNewGame_LeftClick(object sender, EventArgs e)
        {
            Disable();
            NewGame?.Invoke(this, EventArgs.Empty);
        }

        private void BtnLoadGame_LeftClick(object sender, EventArgs e)
        {
            Disable();

            LoadGame?.Invoke(this, new GameLoadEventArgs(SavedMatchStore.LoadInfo().GetGameIDNumber(-1)));
        }

        private void BtnCancel_LeftClick(object sender, EventArgs e)
        {
            Disable();
        }

        public void Open()
        {
            btnLoadGame.AllowClick = AllowLoadingGame();
            Enable();
        }

        private bool AllowLoadingGame()
        {
            if (!SavedMatchStore.Exists)
                return false;

            SavedMatchInfo savedMatch = SavedMatchStore.LoadInfo();
            if (savedMatch.LocalPlayerName != ProgramConstants.PLAYERNAME)
                return false;

            if (!savedMatch.IsHost)
                return false;

            // Don't allow loading CnCNet games in LAN mode
            if (savedMatch.UsedTunnel)
                return false;

            return true;
        }
    }

    public class GameLoadEventArgs : EventArgs
    {
        public GameLoadEventArgs(int loadedGameId)
        {
            LoadedGameID = loadedGameId;
        }

        public int LoadedGameID { get; private set; }
    }
}
