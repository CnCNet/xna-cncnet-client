using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

using ClientCore;
using ClientCore.Extensions;
using ClientCore.I18N;

using DTAClient.Domain.Multiplayer;
using DTAClient.Domain.Multiplayer.CnCNet;
using DTAClient.DXGUI.Multiplayer.GameLobby;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace DTAClient.DXGUI.Multiplayer
{
    /// <summary>
    /// A UI panel that displays information about a hosted CnCNet or LAN game.
    /// </summary>
    public class GameInformationPanel : XNAPanel
    {
        private const int MAX_PLAYERS = 8;

        public GameInformationPanel(WindowManager windowManager, MapLoader mapLoader, GameLobbyBase gameLobby = null)
            : base(windowManager)
        {
            this.mapLoader = mapLoader;
            this.gameLobby = gameLobby;
            DrawMode = ControlDrawMode.UNIQUE_RENDER_TARGET;
        }

        private MapLoader mapLoader;
        private GameLobbyBase gameLobby;

        private XNALabel lblGameInformation;
        private XNALabel lblGameMode;
        private XNALabel lblMap;
        private XNALabel lblGameVersion;
        private XNALabel lblHost;
        private XNALabel lblPing;
        private XNALabel lblPlayers;
        private XNALabel lblSkillLevel;

        private XNALabel[] lblPlayerNames;
        private XNAPanel pnlIconLegend;
        private XNAPanel pnlGameOptions;

        private GenericHostedGame game = null;

        /// <summary>
        /// Indicates whether `mapPreviewTexture` needs to be disposed before loading the next texture. This is true if the current `mapPreviewTexture` was created from a map preview image and not assigned from the shared `noMapPreviewTexture`.
        /// </summary>
        private bool mapPreviewTextureNeedsDispose = false;
        private Texture2D mapPreviewTexture = null;

        private Texture2D noMapPreviewTexture = null;

        private Texture2D txLockedGame;
        private Texture2D txIncompatibleGame;
        private Texture2D txPasswordedGame;

        private const int leftColumnPositionX = 10;
        private int rightColumnPositionX = 0;
        private int mapPreviewPositionY = 0;
        private const int columnMargin = 10;
        private const int topStartingPositionY = 30;
        private const int rowHeight = 24;
        private const int initialPanelHeight = 260;
        private const int columnWidth = 235;
        private const int maxPreviewHeight = 150;
        private const int mapPreviewMargin = 15;

        private const int playerNameRowHeight = 20;
        private const int playerColumn2OffsetX = 115;

        private const int legendTopSpacing = 15;
        private const int legendIconHeight = 18;
        private const int legendPadding = 5;
        private const int legendIconPadding = 2;

        private const int gameInfoLabelTopPadding = 6;

        private const int mapPreviewHorizontalMargin = 10;
        private const int mapPreviewVerticalMargin = 20;

        private string[] skillLevelOptions;

        public override void Initialize()
        {
            ClientRectangle = new Rectangle(0, 0, columnWidth * 2, initialPanelHeight);
            BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 255), 1, 1);
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.STRETCHED;

            lblGameInformation = new XNALabel(WindowManager);
            lblGameInformation.Name = "lblGameInfoTitle";
            lblGameInformation.FontIndex = 1;
            lblGameInformation.Text = "GAME INFORMATION".L10N("Client:Main:GameInfo");

            if (AssetLoader.AssetExists("noMapPreview.png"))
                noMapPreviewTexture = AssetLoader.LoadTexture("noMapPreview.png");

            txLockedGame = AssetLoader.LoadTexture("lockedgame.png");
            txIncompatibleGame = AssetLoader.LoadTexture("incompatible.png");
            txPasswordedGame = AssetLoader.LoadTexture("passwordedgame.png");

            rightColumnPositionX = Width / 2 - columnMargin;
            mapPreviewPositionY = topStartingPositionY + (rowHeight * 2 + mapPreviewMargin); // 2 Labels down, incase map name spills to next line

            // Right Column
            // Includes Game mode, Map name, and the Map preview (See RenderMapPreview for that)
            lblGameMode = new XNALabel(WindowManager);
            lblGameMode.Name = "lblGameInfoGameMode";
            lblGameMode.ClientRectangle = new Rectangle(rightColumnPositionX, topStartingPositionY, 0, 0);

            lblMap = new XNALabel(WindowManager);
            lblMap.Name = "lblGameInfoMap";
            lblMap.ClientRectangle = new Rectangle(rightColumnPositionX, topStartingPositionY + rowHeight, 0, 0);


            // Left Column
            // Includes Host, Ping, Version, and Players
            lblHost = new XNALabel(WindowManager);
            lblHost.Name = "lblGameInfoHost";
            lblHost.ClientRectangle = new Rectangle(leftColumnPositionX, topStartingPositionY, 0, 0);

            lblPing = new XNALabel(WindowManager);
            lblPing.Name = "lblGameInfoPing";
            lblPing.ClientRectangle = new Rectangle(leftColumnPositionX, topStartingPositionY + rowHeight, 0, 0);

            lblGameVersion = new XNALabel(WindowManager);
            lblGameVersion.Name = "lblGameInfoVersion";
            lblGameVersion.ClientRectangle = new Rectangle(leftColumnPositionX, topStartingPositionY + (rowHeight * 2), 0, 0);

            lblSkillLevel = new XNALabel(WindowManager);
            lblSkillLevel.Name = "lblGameInfoSkillLevel";
            lblSkillLevel.ClientRectangle = new Rectangle(leftColumnPositionX, topStartingPositionY + (rowHeight * 3), 0, 0);

            lblPlayers = new XNALabel(WindowManager);
            lblPlayers.Name = "lblGameInfoPlayers";
            lblPlayers.ClientRectangle = new Rectangle(leftColumnPositionX, topStartingPositionY + (rowHeight * 4), 0, 0);

            lblPlayerNames = new XNALabel[MAX_PLAYERS];
            for (int i = 0; i < lblPlayerNames.Length / 2; i++)
            {
                XNALabel lblPlayerName1 = new XNALabel(WindowManager);
                lblPlayerName1.Name = "lblGameInfoPlayerName" + i;
                lblPlayerName1.ClientRectangle = new Rectangle(lblPlayers.X, lblPlayers.Y + rowHeight + i * playerNameRowHeight, 0, 0);
                lblPlayerName1.RemapColor = UISettings.ActiveSettings.AltColor;

                XNALabel lblPlayerName2 = new XNALabel(WindowManager);
                lblPlayerName2.Name = "lblGameInfoPlayerName" + ((lblPlayerNames.Length / 2) + i);
                lblPlayerName2.ClientRectangle = new Rectangle(lblPlayers.X + playerColumn2OffsetX, lblPlayerName1.Y, 0, 0);
                lblPlayerName2.RemapColor = UISettings.ActiveSettings.AltColor;

                AddChild(lblPlayerName1);
                AddChild(lblPlayerName2);

                lblPlayerNames[i] = lblPlayerName1;
                lblPlayerNames[(lblPlayerNames.Length / 2) + i] = lblPlayerName2;
            }

            pnlIconLegend = new XNAPanel(WindowManager);
            pnlIconLegend.Name = "pnlGameInfoIconLegend";
            int legendY = lblPlayers.Y + rowHeight + (MAX_PLAYERS / 2 * playerNameRowHeight) + legendTopSpacing;
            pnlIconLegend.ClientRectangle = new Rectangle(0, legendY, columnWidth, 0);
            pnlIconLegend.DrawBorders = false;

            pnlGameOptions = new XNAPanel(WindowManager);
            pnlGameOptions.Name = "pnlGameInfoGameOptions";
            pnlGameOptions.ClientRectangle = new Rectangle(0, legendY, columnWidth * 2, 0);
            pnlGameOptions.DrawBorders = false;

            AddChild(lblGameMode);
            AddChild(lblMap);
            AddChild(lblGameVersion);
            AddChild(lblHost);
            AddChild(lblPing);
            AddChild(lblPlayers);
            AddChild(lblGameInformation);
            AddChild(lblSkillLevel);
            AddChild(pnlGameOptions);
            AddChild(pnlIconLegend);

            lblGameInformation.CenterOnParent();
            lblGameInformation.ClientRectangle = new Rectangle(lblGameInformation.X, gameInfoLabelTopPadding,
                lblGameInformation.Width, lblGameInformation.Height);

            skillLevelOptions = ClientConfiguration.Instance.GetSkillLevelOptions();

            base.Initialize();
        }

        public void SetInfo(GenericHostedGame game)
        {
            ClearInfo();

            this.game = game;

            string translatedMapName = "Unknown".L10N("Client:Main:Unknown");

            if (!string.IsNullOrEmpty(game.MapHash) && mapLoader != null)
            {
                Map map = mapLoader.FindMapByHash(game.MapHash);

                if (map != null)
                    translatedMapName = map.Name ?? map.UntranslatedName;
                else if (!string.IsNullOrEmpty(game.Map))
                    translatedMapName = game.Map; // fallback to broadcasted name
            }
            else if (!string.IsNullOrEmpty(game.Map))
            {
                translatedMapName = game.Map;
            }

            string translatedGameModeName = string.IsNullOrEmpty(game.GameMode)
                ? "Unknown".L10N("Client:Main:Unknown") : game.GameMode.L10N($"INI:GameModes:{game.GameMode}:UIName", TranslationNotificationLevel.Verbose);

            if (game.Difficulty >= 0 && game.Difficulty < ProgramConstants.DIFFICULTY_NAMES.Count)
                translatedGameModeName += $" ({ProgramConstants.DIFFICULTY_NAMES[game.Difficulty]})";

            lblGameMode.Text = Renderer.GetStringWithLimitedWidth("Game mode:".L10N("Client:Main:GameInfoGameMode") + " " + Renderer.GetSafeString(translatedGameModeName, lblGameMode.FontIndex),
               lblGameMode.FontIndex, Width - lblGameMode.X);
            lblGameMode.Visible = true;

            lblMap.Text = Renderer.GetStringWithLimitedWidth("Map:".L10N("Client:Main:GameInfoMap") + " " + Renderer.GetSafeString(translatedMapName, lblMap.FontIndex),
                            lblMap.FontIndex, Width - lblMap.X);
            lblMap.Visible = true;

            lblMap.Text = Renderer.FixText(lblMap.Text, lblMap.FontIndex, columnWidth).Text;
            lblMap.Visible = true;

            lblGameVersion.Text = "Game version:".L10N("Client:Main:GameInfoGameVersion") + " " + Renderer.GetSafeString(game.GameVersion, lblGameVersion.FontIndex);
            lblGameVersion.Visible = true;

            lblHost.Text = "Host:".L10N("Client:Main:GameInfoHost") + " " + Renderer.GetSafeString(game.HostName, lblHost.FontIndex);
            lblHost.Visible = true;

            string pingText;

            if (game is HostedCnCNetGame hostedGame)
            {
                if (hostedGame.TunnelServer == null)
                    pingText = "Ping: Dynamic".L10N("Client:Main:GameInfoPingDynamic");
                else
                    pingText = "Ping:".L10N("Client:Main:GameInfoPing") + " " + hostedGame.TunnelServer.Ping.ToString();
            }
            else
            {
                pingText = "Ping:".L10N("Client:Main:GameInfoPing") + " " + game.Ping.ToString();
            }

            lblPing.Text = pingText;

            lblPing.Visible = true;

            lblPlayers.Visible = true;
            lblPlayers.Text = "Players".L10N("Client:Main:GameInfoPlayers") + " (" + game.Players.Length + " / " + game.MaxPlayers + "):";

            for (int i = 0; i < game.Players.Length && i < MAX_PLAYERS; i++)
            {
                lblPlayerNames[i].Visible = true;
                lblPlayerNames[i].Text = Renderer.GetSafeString(game.Players[i], lblPlayerNames[i].FontIndex);
            }

            for (int i = game.Players.Length; i < MAX_PLAYERS; i++)
            {
                lblPlayerNames[i].Visible = false;
            }

            int skillLevelIndex = game.SkillLevel;
            string skillLevel = skillLevelOptions[skillLevelIndex];
            string localizedSkillLevel = skillLevel.L10N($"INI:ClientDefinitions:SkillLevel:{skillLevelIndex}");
            lblSkillLevel.Text = "Preferred Skill Level:".L10N("Client:Main:GameInfoSkillLevel") + " " + localizedSkillLevel;
            lblSkillLevel.Visible = true;

            lblGameInformation.Visible = true;

            if (mapLoader != null && !string.IsNullOrEmpty(game.MapHash))
            {
                Debug.Assert(!mapPreviewTextureNeedsDispose, "Previous texture must be disposed before loading a new texture. ClearInfo() should have done that. What's wrong here?");

                Map map = mapLoader.FindMapByHash(game.MapHash);
                mapPreviewTexture = mapLoader.GetPreviewTextureFromMap(map, syncLoadOnCacheMiss: false);
                if (mapPreviewTexture != null)
                {
                    mapPreviewTextureNeedsDispose = true;
                }
                else
                {
                    // Try loading noMapPreviewTexture
                    if (noMapPreviewTexture != null)
                    {
                        Debug.Assert(!noMapPreviewTexture.IsDisposed, "noMapPreviewTexture should never be disposed.");
                        mapPreviewTexture = noMapPreviewTexture;
                        mapPreviewTextureNeedsDispose = false;
                    }
                    else
                    {
                        mapPreviewTexture = null;
                        mapPreviewTextureNeedsDispose = false;
                    }
                }
            }
            else
            {
                Debug.Assert(!mapPreviewTextureNeedsDispose, "Previous texture must be disposed before. ClearInfo() should have done that. What's wrong here?");

                if (mapPreviewTextureNeedsDispose &&
                    mapPreviewTexture != null &&
                    !mapPreviewTexture.IsDisposed)
                {
                    mapPreviewTexture.Dispose();
                }

                mapPreviewTexture = null;
                mapPreviewTextureNeedsDispose = false;
            }
            SetGameOptionsInfo(game);
            SetLegendInfo(game);
        }

        private void SetGameOptionsInfo(GenericHostedGame game)
        {
            foreach (XNAControl xnaControl in pnlGameOptions.Children.ToList())
                pnlGameOptions.RemoveChild(xnaControl);

            if (gameLobby == null || !(game is HostedCnCNetGame cncnetGame) ||
                cncnetGame.BroadcastedGameOptionValues == null)
            {
                pnlGameOptions.Visible = false;
                return;
            }

            var broadcastableSettings = gameLobby.GetBroadcastableSettings();
            var optionIconsWithText = new List<(Texture2D icon, string text, int sortOrder)>();
            var optionIconsOnly = new List<(Texture2D icon, int sortOrder)>();

            for (int i = 0; i < broadcastableSettings.Count && i < cncnetGame.BroadcastedGameOptionValues.Length; i++)
            {
                var setting = broadcastableSettings[i];
                int value = cncnetGame.BroadcastedGameOptionValues[i];

                if (setting is GameLobbyCheckBox checkbox && checkbox.ShowInGameInformationPanel)
                {
                    bool isChecked = value != 0;
                    string iconName = isChecked ? checkbox.EnabledIcon : checkbox.DisabledIcon;
                    if (!string.IsNullOrEmpty(iconName))
                    {
                        Texture2D icon = AssetLoader.LoadTexture(iconName);
                        if (icon != null)
                        {
                            if (checkbox.ShowInGameInformationPanelAsIconOnly)
                            {
                                // Show icon only
                                optionIconsOnly.Add((icon, checkbox.SortOrder));
                            }
                            else
                            {
                                // Show with text
                                string text = $"{checkbox.Text}: {(isChecked ? "On".L10N("Client:Main:On") : "Off".L10N("Client:Main:Off"))}";
                                optionIconsWithText.Add((icon, text, checkbox.SortOrder));
                            }
                        }
                    }
                }
                else if (setting is GameLobbyDropDown dropdown && dropdown.ShowInGameInformationPanel)
                {
                    if (value >= 0 && value < dropdown.Items.Count)
                    {
                        Texture2D icon = dropdown.Items[value].Texture;
                        if (icon != null)
                        {
                            if (dropdown.ShowInGameInformationPanelAsIconOnly)
                            {
                                // Show icon only
                                optionIconsOnly.Add((icon, dropdown.SortOrder));
                            }
                            else
                            {
                                // Show with text
                                string text = $"{dropdown.OptionName}: {dropdown.Items[value].Text}";
                                optionIconsWithText.Add((icon, text, dropdown.SortOrder));
                            }
                        }
                    }
                }
            }

            if (optionIconsWithText.Count == 0 && optionIconsOnly.Count == 0)
            {
                pnlGameOptions.Visible = false;
                return;
            }

            int gameOptionsY = lblPlayers.Y + rowHeight + (MAX_PLAYERS / 2 * playerNameRowHeight) + legendTopSpacing;
            pnlGameOptions.ClientRectangle = new Rectangle(0, gameOptionsY, columnWidth * 2, 0);

            var divider = CreateDivider(0);
            pnlGameOptions.AddChild(divider);

            int currentY = divider.Bottom + legendPadding;

            // First show icons in a row
            if (optionIconsOnly.Count > 0)
            {
                var sortedIconsOnly = optionIconsOnly.OrderBy(x => x.sortOrder).ToList();
                int iconX = leftColumnPositionX;
                const int iconSpacing = 4;
                int maxIconHeight = sortedIconsOnly.Max(x => x.icon.Height);

                foreach (var (icon, _) in sortedIconsOnly)
                {
                    var iconPanel = new GameInformationIconOnlyPanel(WindowManager, icon);
                    iconPanel.ClientRectangle = new Rectangle(iconX, currentY, icon.Width, icon.Height);
                    pnlGameOptions.AddChild(iconPanel);
                    iconX += icon.Width + iconSpacing;
                }

                currentY += maxIconHeight + legendPadding;
            }

            // Then show icons with text (two columns)
            if (optionIconsWithText.Count > 0)
            {
                var sortedIconsWithText = optionIconsWithText.OrderBy(x => x.sortOrder).ToList();
                int maxIconWidth = sortedIconsWithText.Max(option => option.icon.Width);

                int itemIndex = 0;
                int leftY = currentY;
                int rightY = currentY;

                foreach (var (icon, label, _) in sortedIconsWithText)
                {
                    bool isLeftColumn = (itemIndex % 2 == 0);
                    int xPosition = isLeftColumn ? leftColumnPositionX : rightColumnPositionX;
                    int yPosition = isLeftColumn ? leftY : rightY;

                    var iconPanel = new GameInformationIconPanel(WindowManager, icon, label, maxIconWidth);
                    iconPanel.ClientRectangle = new Rectangle(xPosition, yPosition, columnWidth, legendIconHeight);
                    pnlGameOptions.AddChild(iconPanel);

                    if (isLeftColumn)
                        leftY += legendIconHeight + legendIconPadding;
                    else
                        rightY += legendIconHeight + legendIconPadding;

                    itemIndex++;
                }

                currentY = Math.Max(leftY, rightY);
            }

            pnlGameOptions.Height = currentY + legendPadding;
            pnlGameOptions.Visible = true;

            pnlIconLegend.ClientRectangle = new Rectangle(pnlIconLegend.X, pnlGameOptions.Bottom, pnlIconLegend.Width, pnlIconLegend.Height);
        }

        private void SetLegendInfo(GenericHostedGame game)
        {
            ClearLegendIconPanel();

            var icons = new List<(Texture2D, string)>();
            if (game.Locked) icons.Add((txLockedGame, "Game is locked".L10N("Client:Main:LockedGame")));
            if (game.Passworded) icons.Add((txPasswordedGame, "Game is passworded".L10N("Client:Main:PasswordedGame")));
            if (game.Incompatible) icons.Add((txIncompatibleGame, "Incompatible client version".L10N("Client:Main:IncompatibleGame")));

            if (icons.Count == 0)
            {
                pnlIconLegend.Visible = false;
                UpdatePanelHeight();
                return;
            }

            var divider = CreateDivider(0);
            pnlIconLegend.AddChild(divider);

            int currentY = divider.Bottom + legendPadding;

            foreach (var (icon, label) in icons)
            {
                var iconPanel = new GameInformationIconPanel(WindowManager, icon, label);
                iconPanel.ClientRectangle = new Rectangle(leftColumnPositionX, currentY, pnlIconLegend.Width, legendIconHeight);
                pnlIconLegend.AddChild(iconPanel);
                currentY += legendIconHeight;
            }

            pnlIconLegend.Height = currentY + legendPadding;
            pnlIconLegend.Visible = true;

            UpdatePanelHeight();
        }

        private void UpdatePanelHeight()
        {
            int bottomMostY = initialPanelHeight;

            if (pnlGameOptions.Visible && pnlGameOptions.Bottom > bottomMostY)
                bottomMostY = pnlGameOptions.Bottom;

            if (pnlIconLegend.Visible && pnlIconLegend.Bottom > bottomMostY)
                bottomMostY = pnlIconLegend.Bottom;

            ClientRectangle = new Rectangle(ClientRectangle.X, ClientRectangle.Y, ClientRectangle.Width, bottomMostY);
        }

        private XNAPanel CreateDivider(int y, int height = 1)
        {
            var dividerPanel = new XNAPanel(WindowManager);
            dividerPanel.DrawBorders = true;
            dividerPanel.ClientRectangle = new Rectangle(0, y, ClientRectangle.Width, height);
            return dividerPanel;
        }

        private void ClearLegendIconPanel()
        {
            foreach (XNAControl xnaControl in pnlIconLegend.Children.ToList())
                pnlIconLegend.RemoveChild(xnaControl);
        }

        public void ClearInfo()
        {
            lblGameMode.Visible = false;
            lblMap.Visible = false;
            lblGameVersion.Visible = false;
            lblHost.Visible = false;
            lblPing.Visible = false;
            lblPlayers.Visible = false;
            lblGameInformation.Visible = false;
            lblSkillLevel.Visible = false;

            foreach (XNALabel label in lblPlayerNames)
                label.Visible = false;

            if (mapPreviewTexture != null && mapPreviewTextureNeedsDispose)
            {
                Debug.Assert(!mapPreviewTexture.IsDisposed, "mapPreviewTexture should not be disposed before this call");
                mapPreviewTexture.Dispose();
                mapPreviewTexture = null;
                mapPreviewTextureNeedsDispose = false;
            }
        }

        public override void Draw(GameTime gameTime)
        {
            if (Alpha > 0.0f)
            {
                base.Draw(gameTime);

                if (game != null && mapPreviewTexture != null)
                    RenderMapPreview();
            }
        }

        private void RenderMapPreview()
        {
            // Calculate map preview area based on right half of ClientRectangle
            double xRatio = (ClientRectangle.Width / 2 - mapPreviewHorizontalMargin) / (double)mapPreviewTexture.Width;
            double yRatio = (ClientRectangle.Height - mapPreviewVerticalMargin) / (double)mapPreviewTexture.Height;

            double ratio = Math.Min(xRatio, yRatio); // Choose the smaller ratio for scaling
            int textureWidth = (int)(mapPreviewTexture.Width * ratio);
            int textureHeight = (int)(mapPreviewTexture.Height * ratio);

            // Apply max height constraint
            if (textureHeight > maxPreviewHeight)
            {
                ratio = maxPreviewHeight / (double)mapPreviewTexture.Height;
                textureHeight = maxPreviewHeight;
                textureWidth = (int)(mapPreviewTexture.Width * ratio); // Recalculate width to maintain aspect ratio
            }

            int texturePositionX = rightColumnPositionX + (ClientRectangle.Width / 2 - textureWidth) / 2; // Center in the right column
            int texturePositionY = mapPreviewPositionY;

            DrawTexture(
                mapPreviewTexture,
                new Rectangle(texturePositionX, texturePositionY, textureWidth, textureHeight),
                Color.White
            );
        }
    }
}
