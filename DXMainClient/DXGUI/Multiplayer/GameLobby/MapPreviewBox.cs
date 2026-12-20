using ClientCore;
using DTAClient.Domain.Multiplayer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ClientGUI;
using ClientCore.Extensions;
using System.Diagnostics;
using Color = Microsoft.Xna.Framework.Color;
using Image = SixLabors.ImageSharp.Image;

namespace DTAClient.DXGUI.Multiplayer.GameLobby
{
    struct MapPreviewBoxExtraMapPreviewTexture
    {
        public Texture2D Texture;
        public Point ControlAreaPoint;
        public bool Toggleable;

        public MapPreviewBoxExtraMapPreviewTexture(Texture2D texture, Point point, bool toggleable)
        {
            Texture = texture;
            ControlAreaPoint = point;
            Toggleable = toggleable;
        }
    }

    /// <summary>
    /// The picture box for displaying the map preview.
    /// </summary>
    public class MapPreviewBox : XNAPanel, ICompositeControl
    {
        public IReadOnlyList<XNAControl> SubControls => [CoopBriefingBox, btnToggleFavoriteMap, btnToggleExtraTextures];

        private const int MAX_STARTING_LOCATIONS = 8;

        public delegate void LocalStartingLocationSelectedEventHandler(object sender,
            LocalStartingLocationEventArgs e);

        public event EventHandler<LocalStartingLocationEventArgs> LocalStartingLocationSelected;

        public event EventHandler StartingLocationApplied;

        private readonly MapLoader mapLoader;

        public MapPreviewBox(WindowManager windowManager, MapLoader mapLoader) : base(windowManager)
        {
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.STRETCHED;
            FontIndex = 1;

            CoopBriefingBox = new CoopBriefingBox(windowManager);
            CoopBriefingBox.DrawOrder = 100;  // not a magic number, just high enough so don't need to change it later
            CoopBriefingBox.UpdateOrder = 100;
            CoopBriefingBox.Disable();

            btnToggleFavoriteMap = new XNAClientToggleButton(windowManager);
            btnToggleFavoriteMap.ClientRectangle = new Rectangle(0, 0, CornerButtonSize, CornerButtonSize);
            btnToggleFavoriteMap.LeftClick += (sender, args) => ToggleFavorite?.Invoke(sender, args);

            btnToggleExtraTextures = new XNAClientToggleButton(windowManager);
            btnToggleExtraTextures.ClientRectangle = new Rectangle(0, 0, CornerButtonSize, CornerButtonSize);
            btnToggleExtraTextures.LeftClick += (sender, args) => ToggleExtraTextures();
            btnToggleExtraTextures.Disable();

            NameChanged += MapPreviewBox_NameChanged;

            this.mapLoader = mapLoader;
        }

        private void MapPreviewBox_NameChanged(object sender, EventArgs e)
        {
            CoopBriefingBox.Name = $"{Name}_CoopBriefingBox";
            btnToggleFavoriteMap.Name = $"{Name}_{nameof(btnToggleFavoriteMap)}";
            btnToggleExtraTextures.Name = $"{Name}_{nameof(btnToggleExtraTextures)}";
        }

        public void SetFields(List<PlayerInfo> players, List<PlayerInfo> aiPlayers, List<MultiplayerColor> mpColors, string[] sides, IniFile gameOptionsIni)
        {
            this.players = players;
            this.aiPlayers = aiPlayers;
            this.mpColors = mpColors;
            this.sides = sides;
            this.gameOptionsIni = gameOptionsIni;

            Color nameBackgroundColor = AssetLoader.GetRGBAColorFromString(
                ClientConfiguration.Instance.MapPreviewNameBackgroundColor);

            Color nameBorderColor = AssetLoader.GetRGBAColorFromString(
                ClientConfiguration.Instance.MapPreviewNameBorderColor);

            double angularVelocity = gameOptionsIni.GetDoubleValue("General", "StartingLocationAngularVelocity", 0.015);
            double reservedAngularVelocity = gameOptionsIni.GetDoubleValue("General", "ReservedStartingLocationAngularVelocity", -0.0075);

            Color hoverRemapColor = AssetLoader.GetRGBAColorFromString(ClientConfiguration.Instance.MapPreviewStartingLocationHoverRemapColor);

            startingLocationIndicators = new PlayerLocationIndicator[MAX_STARTING_LOCATIONS];
            // Init starting location indicators
            for (int i = 0; i < MAX_STARTING_LOCATIONS; i++)
            {
                PlayerLocationIndicator indicator = new PlayerLocationIndicator(WindowManager, mpColors,
                    nameBackgroundColor, nameBorderColor, contextMenu);
                indicator.FontIndex = FontIndex;
                indicator.Visible = false;
                indicator.Enabled = false;
                indicator.AngularVelocity = angularVelocity;
                indicator.HoverRemapColor = hoverRemapColor;
                indicator.ReversedAngularVelocity = reservedAngularVelocity;
                indicator.WaypointTexture = AssetLoader.LoadTexture(string.Format("slocindicator{0}.png", i + 1));
                indicator.Tag = i;
                indicator.LeftClick += Indicator_LeftClick;
                indicator.RightClick += Indicator_RightClick;

                startingLocationIndicators[i] = indicator;

                AddChild(indicator);
            }

            ClientRectangleUpdated += (s, e) => UpdateMap();
        }


        private GameModeMap _gameModeMap;
        public GameModeMap GameModeMap
        {
            get => _gameModeMap;
            set
            {
                _gameModeMap = value;
                if (previewGenerationStatus != null) previewGenerationStatus.Text = "";
                UpdateMap();
                previewRequestNeeded = true;
            }
        }

        // Set when the shown map or preview mode changes; the request is made from Update,
        // which does not run while this preview's lobby is hidden.
        private bool previewRequestNeeded;

        public int FontIndex { get; set; }

        /// <summary>
        /// How the buttons in the top-right corner (favorite, extra icons toggle) are arranged.
        /// </summary>
        public CornerButtonLayout ButtonLayout { get; set; } = CornerButtonLayout.Row;

        private const int CornerButtonMargin = 4;
        private const int CornerButtonSize = 18;

        public enum CornerButtonLayout
        {
            /// <summary>Along the top edge.</summary>
            Row,

            /// <summary>Down the right edge.</summary>
            Column,

            /// <summary>Where their own INI sections put them.</summary>
            None
        }

        /// <summary>
        /// Controls whether the context menu is enabled for this map preview box.
        /// Skirmish games and online games where the local player is the host should
        /// set have this set to true.
        /// </summary>
        public bool EnableContextMenu { get; set; }
        public bool EnableStartLocationSelection { get; set; }

        private readonly string[] teamIds = new[] { string.Empty }
            .Concat(ProgramConstants.TEAMS.Select(team => $"[{team}]")).ToArray();

        private string[] sides;

        public int RandomSelectorCount { get; set; }

        private PlayerLocationIndicator[] startingLocationIndicators;

        private List<MultiplayerColor> mpColors;
        private List<PlayerInfo> players;
        private List<PlayerInfo> aiPlayers;

        private XNAContextMenu mainContextMenu;
        private XNAContextMenu contextMenu;
        private XNALabel previewGenerationStatus;
        private MapPreviewModeButton btnToggleRenderedPreview;
        private Point lastContextMenuPoint;

        private XNAContextMenu mapContextMenu;
        private XNAContextMenuItem toggleFavoriteMapItem;
        private XNAContextMenuItem toggleExtraTexturesItem;
        private XNAContextMenuItem showInFolderItem;
        private readonly XNAClientToggleButton btnToggleFavoriteMap;
        private readonly XNAClientToggleButton btnToggleExtraTextures;

        private CoopBriefingBox CoopBriefingBox;

        private Rectangle textureRectangle;

        /// <summary>
        /// Indicates whether `mapPreviewTexture` needs to be disposed before loading the next texture.
        /// </summary>
        private bool mapPreviewTextureNeedsDispose = false;
        private Texture2D mapPreviewTexture = null;

        private bool useNearestNeighbour = false;

        private IniFile gameOptionsIni;

        private EnhancedSoundEffect sndClickSound;

        private EnhancedSoundEffect sndDropdownSound;

        private List<MapPreviewBoxExtraMapPreviewTexture> extraTextures = new List<MapPreviewBoxExtraMapPreviewTexture>(0);

        public EventHandler ToggleFavorite;

        public override void Initialize()
        {
            EnableStartLocationSelection = true;

            BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 128), 1, 1);

            mainContextMenu = new XNAContextMenu(WindowManager);
            mainContextMenu.Name = nameof(mainContextMenu);
            mainContextMenu.ClientRectangle = new Rectangle(0, 0, 150, 2);
            mainContextMenu.Disable();
            AddChild(mainContextMenu);

            contextMenu = new XNAContextMenu(WindowManager);
            contextMenu.Tag = -1;
            contextMenu.ClientRectangle = new Rectangle(0, 0, 150, 2);
            AddChild(contextMenu);
            contextMenu.Disable();

            toggleFavoriteMapItem = new XNAContextMenuItem()
            {
                Text = "Add Favorite".L10N("Client:Main:AddFavorite"),
                SelectAction = ToggleFavoriteMap,
                SelectableChecker = () => GameModeMap != null
            };
            toggleExtraTexturesItem = new XNAContextMenuItem()
            {
                Text = "Hide Extra Icons".L10N("Client:Main:HideExtraIcons"),
                SelectAction = ToggleExtraTextures,
                SelectableChecker = () => GameModeMap != null,
                VisibilityChecker = () => extraTextures.Any(x => x.Toggleable)
            };
            showInFolderItem = new XNAContextMenuItem()
            {
                Text = "Show in Folder".L10N("Client:Main:ShowInFolder"),
                SelectAction = ShowInFolder,
                SelectableChecker = () => GameModeMap != null
            };
            mapContextMenu = new XNAContextMenu(WindowManager);
            var regeneratePreviewItem = new XNAContextMenuItem
            {
                Text = "Regenerate HD Preview".L10N("Client:Main:RegenerateMapPreview"),
                SelectAction = () => { _ = MapPreviewGenerationService.Request(this, GameModeMap?.Map, true); },
                SelectableChecker = () => GameModeMap != null && MapPreviewGenerationService.Selected,
                VisibilityChecker = () => MapPreviewGenerationService.Configured
            };
            int mapContextMenuWidth = MapPreviewGenerationService.Configured
                ? Math.Max(120, (int)Renderer.GetTextDimensions(regeneratePreviewItem.Text, mapContextMenu.FontIndex).X + 8)
                : 120;
            mapContextMenu.ClientRectangle = new Rectangle(0, 0, mapContextMenuWidth, 2);
            mapContextMenu.AddItem(toggleFavoriteMapItem);
            mapContextMenu.AddItem(toggleExtraTexturesItem);
            mapContextMenu.AddItem(showInFolderItem);
            mapContextMenu.AddItem(regeneratePreviewItem);
            previewGenerationStatus = new XNALabel(WindowManager) { Name = "lblRenderedPreviewStatus", Text = "", ClientRectangle = new Rectangle(4, 4, 0, 0), DrawOrder = 500 };
            AddChild(previewGenerationStatus);
            MapPreviewGenerationService.Progress += (map, generating) => WindowManager.AddCallback(new Action(() => {
                if (GameModeMap?.Map.SHA1 == map.SHA1 && MapPreviewGenerationService.Selected)
                    previewGenerationStatus.Text = generating ? "Generating hi-res map preview…".L10N("Client:Main:GeneratingMapPreview") : "";
            }), null);
            MapPreviewGenerationService.Completed += (map, changed, error) => WindowManager.AddCallback(new Action(() => {
                if (GameModeMap?.Map.SHA1 != map.SHA1 || !MapPreviewGenerationService.Selected) return;
                if (changed) UpdateMap();
                if (error != null) previewGenerationStatus.Text = "Preview unavailable; keeping original image".L10N("Client:Main:MapPreviewFailed");
            }), null);
            btnToggleRenderedPreview = new MapPreviewModeButton(WindowManager);
            btnToggleRenderedPreview.Refresh();
            AddChild(btnToggleRenderedPreview);
            MapPreviewGenerationService.ModeChanged += () => WindowManager.AddCallback(new Action(() => {
                previewGenerationStatus.Text = "";
                UpdateMap();
                previewRequestNeeded = true;
            }), null);

            SetDefaultToggleTextures(btnToggleFavoriteMap, "favActive", "favInactive");
            btnToggleFavoriteMap.SetToolTipText("Toggle Favorite Map".L10N("Client:Main:ToggleFavoriteMap"));

            SetDefaultToggleTextures(btnToggleExtraTextures, "pvTexturesActive", "pvTexturesInactive");
            btnToggleExtraTextures.SetToolTipText("Toggle Extra Icons".L10N("Client:Main:ToggleExtraIcons"));

            AddChild(mapContextMenu);
            mapContextMenu.Disable();

            // this is needed for the control composition to work properly, as otherwise
            // the controls will be initialized twice via INItializableWindow system
            AddChildWithoutInitialize(CoopBriefingBox);
            AddChildWithoutInitialize(btnToggleFavoriteMap);
            AddChildWithoutInitialize(btnToggleExtraTextures);

            sndClickSound = new EnhancedSoundEffect("button.wav");

            sndDropdownSound = new EnhancedSoundEffect("dropdown.wav");

            base.Initialize();

            ClientRectangleUpdated += (s, e) => UpdateMap();

            RightClick += MapPreviewBox_RightClick;
        }

        private static void SetDefaultToggleTextures(XNAClientToggleButton button, string checkedName, string uncheckedName)
        {
            button.CheckedTexture = AssetLoader.LoadTexture(checkedName + ".png");
            button.UncheckedTexture = AssetLoader.LoadTexture(uncheckedName + ".png");
            button.CheckedHoverTexture = LoadTextureIfExists(checkedName + "_c.png");
            button.UncheckedHoverTexture = LoadTextureIfExists(uncheckedName + "_c.png");
        }

        private static Texture2D LoadTextureIfExists(string name)
            => AssetLoader.AssetExists(name) ? AssetLoader.LoadTexture(name) : null;

        /// <summary>
        /// Places the visible buttons from the top-right corner, leftwards for a row or downwards for a column.
        /// </summary>
        private void LayoutCornerButtons(params XNAControl[] buttons)
        {
            if (ButtonLayout == CornerButtonLayout.None)
                return;

            int x = Width - CornerButtonMargin;
            int y = CornerButtonMargin;

            foreach (XNAControl button in buttons)
            {
                if (!button.Visible)
                    continue;

                if (ButtonLayout == CornerButtonLayout.Column)
                {
                    button.ClientRectangle = new Rectangle(x - button.Width, y, button.Width, button.Height);
                    y += button.Height + CornerButtonMargin;
                }
                else
                {
                    x -= button.Width;
                    button.ClientRectangle = new Rectangle(x, y, button.Width, button.Height);
                    x -= CornerButtonMargin;
                }
            }
        }

        protected override void ParseControlINIAttribute(IniFile iniFile, string key, string value)
        {
            switch (key)
            {
                case "CornerButtonLayout":
                    if (Enum.TryParse(value, true, out CornerButtonLayout layout))
                        ButtonLayout = layout;
                    else
                        Logger.Log($"MapPreviewBox: Unknown CornerButtonLayout '{value}', expected Row, Column or None.");
                    return;
            }

            base.ParseControlINIAttribute(iniFile, key, value);
        }

        private void MapPreviewBox_RightClick(object sender, EventArgs e)
        {
            if (GameModeMap == null)
                return;

            toggleFavoriteMapItem.Text = GameModeMap.IsFavorite ? "Remove Favorite".L10N("Client:Main:RemoveFavorite") : "Add Favorite".L10N("Client:Main:AddFavorite");
            toggleExtraTexturesItem.Text = UserINISettings.Instance.DisplayToggleableExtraTextures ?
                "Hide Extra Icons".L10N("Client:Main:HideExtraIcons") : "Show Extra Icons".L10N("Client:Main:ShowExtraIcons");

            mapContextMenu.Open(GetCursorPoint());
        }

        private void ToggleFavoriteMap()
        {
            ToggleFavorite?.Invoke(null, null);
        }

        private void ToggleExtraTextures()
        {
            UserINISettings.Instance.DisplayToggleableExtraTextures.Value =
                !UserINISettings.Instance.DisplayToggleableExtraTextures;
            UserINISettings.Instance.SaveSettings();

            RefreshExtraTexturesBtn();
        }

        private void ShowInFolder() => GameModeMap?.Map.OpenContainingFolder();

        private void ContextMenu_OptionSelected(int index)
        {
            SoundPlayer.Play(sndDropdownSound);

            if (GameModeMap.EnforceMaxPlayers)
            {
                foreach (PlayerInfo pInfo in players.Concat(aiPlayers))
                {
                    if (pInfo.StartingLocation == (int)contextMenu.Tag + 1)
                        pInfo.StartingLocation = 0;
                }
            }

            PlayerInfo player;

            if (index >= players.Count)
            {
                int aiIndex = index - players.Count;
                if (aiIndex >= aiPlayers.Count)
                    return;

                player = aiPlayers[aiIndex];
            }
            else
                player = players[index];

            player.StartingLocation = (int)contextMenu.Tag + 1;

            StartingLocationApplied?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Allows the user to select their starting location by clicking on one of them
        /// in the map preview.
        /// </summary>
        private void Indicator_LeftClick(object sender, EventArgs e)
        {
            if (!EnableStartLocationSelection) return;

            var indicator = (PlayerLocationIndicator)sender;

            SoundPlayer.Play(sndClickSound);

            if (!EnableContextMenu)
            {
                if (GameModeMap.EnforceMaxPlayers)
                {
                    foreach (PlayerInfo pInfo in players.Concat(aiPlayers))
                    {
                        if (pInfo.StartingLocation == (int)indicator.Tag + 1)
                            return;
                    }
                }

                LocalStartingLocationSelected?.Invoke(this, new LocalStartingLocationEventArgs((int)indicator.Tag + 1));
                return;
            }

            //if (contextMenu.Visible)
            //{
            //    contextMenu.Visible = false;
            //    contextMenu.Enabled = false;
            //    return;
            //}

            //if (Map.EnforceMaxPlayers)
            //{
            //    foreach (PlayerInfo pInfo in players.Concat(aiPlayers))
            //    {
            //        if (pInfo.StartingLocation == (int)indicator.Tag + 1)
            //            return;
            //    }
            //}

            int x = indicator.Right;
            int y = indicator.Y;

            if (x + contextMenu.Width > Width)
                x = indicator.X - contextMenu.Width;

            if (y + contextMenu.Height > Height)
                y = Height - contextMenu.Height;

            contextMenu.Tag = indicator.Tag;

            int index = 0;
            foreach (PlayerInfo pInfo in players.Concat(aiPlayers))
            {
                contextMenu.Items[index].Selectable = pInfo.StartingLocation != (int)indicator.Tag + 1 &&
                    pInfo.SideId < sides.Length + RandomSelectorCount;
                index++;
            }
            lastContextMenuPoint = new Point(x, y);
            contextMenu.Open(lastContextMenuPoint);
        }

        private void Indicator_RightClick(object sender, EventArgs e)
        {
            var indicator = (PlayerLocationIndicator)sender;

            if (!EnableContextMenu)
            {
                PlayerInfo pInfo = players.Find(p => p.Name == ProgramConstants.PLAYERNAME);

                if (pInfo.StartingLocation == (int)indicator.Tag + 1)
                {
                    LocalStartingLocationSelected?.Invoke(this, new LocalStartingLocationEventArgs(0));
                }

                return;
            }

            foreach (PlayerInfo pInfo in players.Union(aiPlayers))
            {
                if (pInfo.StartingLocation == (int)indicator.Tag + 1)
                    pInfo.StartingLocation = 0;
            }

            StartingLocationApplied?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Updates the map preview texture's position inside
        /// this control's display rectangle and the 
        /// starting location indicators' positions.
        /// </summary>
        private void UpdateMap()
        {
            if (mapPreviewTextureNeedsDispose && mapPreviewTexture != null && !mapPreviewTexture.IsDisposed)
            {
                mapPreviewTexture.Dispose();
                mapPreviewTextureNeedsDispose = false;
            }

            extraTextures.Clear();

            if (GameModeMap == null)
            {
                mapPreviewTexture = null;
                CoopBriefingBox.Disable();

                contextMenu.Disable();

                foreach (var indicator in startingLocationIndicators)
                    indicator.Disable();

                return;
            }

            Debug.Assert(!mapPreviewTextureNeedsDispose, "previous texture must be disposed before loading a new texture");

            mapPreviewTexture = (mapLoader.GetPreviewTextureFromMap(GameModeMap.Map,
                syncLoadOnCacheMiss: true, preferGenerated: MapPreviewGenerationService.Selected, out bool isGeneratedPreview)
                // This null case indicates a "hidden preview", where the map itself intends not to show a preview, so we just show a black box instead of no texture at all.
                // Use the same `- 2` to let xRatio and yRatio get calculated as 1.
                ?? AssetLoader.CreateTexture(Color.Black, Width - 2, Height - 2))
                // `mapPreviewTexture` may be null if the engine fails to load the texture.
                ?? throw new Exception($"Failed to load map preview texture. Map: {GameModeMap.Map.PreviewPath}.");
            mapPreviewTextureNeedsDispose = true;

            if (!string.IsNullOrEmpty(GameModeMap.Map.Briefing))
            {
                CoopBriefingBox.SetText(GameModeMap.Map.Briefing);
                CoopBriefingBox.Enable();
                if (IsActive)
                    CoopBriefingBox.SetAlpha(0f);
            }
            else
                CoopBriefingBox.Disable();

            double xRatio = (Width - 2) / (double)mapPreviewTexture.Width;
            double yRatio = (Height - 2) / (double)mapPreviewTexture.Height;

            double ratio;

            int texturePositionX = 1;
            int texturePositionY = 1;
            int textureHeight = 0;
            int textureWidth = 0;

            if (xRatio > yRatio)
            {
                ratio = yRatio;
                textureHeight = Height - 2;
                textureWidth = (int)(mapPreviewTexture.Width * ratio);
                texturePositionX = (int)(Width - 2 - textureWidth) / 2;
            }
            else
            {
                ratio = xRatio;
                textureWidth = Width - 2;
                textureHeight = (int)(mapPreviewTexture.Height * ratio);
                texturePositionY = (Height - 2 - textureHeight) / 2 + 1;
            }

            useNearestNeighbour = !isGeneratedPreview && ratio < 1.0;

            textureRectangle = new Rectangle(texturePositionX, texturePositionY,
                textureWidth, textureHeight);

            var previewSize = new Point(mapPreviewTexture.Width, mapPreviewTexture.Height);
            List<Point> startingLocations = isGeneratedPreview
                ? GameModeMap.Map.CalculateStartingLocationPreviewCoords(previewSize)
                : GameModeMap.Map.GetStartingLocationPreviewCoords(previewSize);

            // Disable all indicators to be able updated after changing
            // locations when 2 or more of them have same location (RA1 specifics)
            foreach (var indicator in startingLocationIndicators)
            {
                indicator.Disable();
            }

            for (int i = 0; i < MAX_STARTING_LOCATIONS; i++)
            {
                bool showLocation = i < startingLocations.Count && GameModeMap.AllowedStartingLocations.Contains(i + 1);
                if (showLocation)
                {
                    PlayerLocationIndicator indicator = startingLocationIndicators[i];

                    Point location = new Point(
                        texturePositionX + (int)(startingLocations[i].X * ratio),
                        texturePositionY + (int)(startingLocations[i].Y * ratio));

                    indicator.SetPosition(location);
                    indicator.Enabled = true;
                    indicator.Visible = true;
                }
                else
                {
                    startingLocationIndicators[i].Disable();
                }
            }

            foreach (ExtraMapPreviewTexture mapExtraTexture in GameModeMap.Map.GetExtraMapPreviewTextures())
            {
                // LoadTexture makes use of a texture cache 
                // so we don't need to cache the textures manually
                Texture2D extraTexture = AssetLoader.LoadTexture(mapExtraTexture.TextureName);
                Point location = PreviewTexturePointToControlAreaPoint(
                    GameModeMap.Map.MapPointToMapPreviewPoint(mapExtraTexture.Point,
                    new Point(mapPreviewTexture.Width - (extraTexture.Width / 2),
                              mapPreviewTexture.Height - (extraTexture.Height / 2)), mapExtraTexture.Level),
                              ratio);

                extraTextures.Add(new MapPreviewBoxExtraMapPreviewTexture(extraTexture, location, mapExtraTexture.Toggleable));
            }

            if (extraTextures.Any(x => x.Toggleable))
                btnToggleExtraTextures.Enable();
            else
                btnToggleExtraTextures.Disable();

            btnToggleRenderedPreview.Refresh();

            // A row keeps the original order, with the extra icons toggle in the corner.
            // A column keeps the favorite button in the corner, so it does not move when the toggle appears.
            if (ButtonLayout == CornerButtonLayout.Column)
                LayoutCornerButtons(btnToggleFavoriteMap, btnToggleExtraTextures, btnToggleRenderedPreview);
            else
                LayoutCornerButtons(btnToggleExtraTextures, btnToggleFavoriteMap, btnToggleRenderedPreview);

            RefreshExtraTexturesBtn();
            RefreshFavoriteBtn();
        }

        public void RefreshFavoriteBtn()
        {
            btnToggleFavoriteMap.Checked = UserINISettings.Instance.IsFavoriteMap(GameModeMap?.Map.SHA1, GameModeMap?.Map.UntranslatedName, GameModeMap?.GameMode.Name);
        }


        public void RefreshExtraTexturesBtn()
        {
            btnToggleExtraTextures.Checked = UserINISettings.Instance.DisplayToggleableExtraTextures;
        }

        private Point PreviewTexturePointToControlAreaPoint(Point previewTexturePoint, double scaleRatio)
        {
            return new Point(textureRectangle.X + (int)(previewTexturePoint.X * scaleRatio),
                textureRectangle.Y + (int)(previewTexturePoint.Y * scaleRatio));
        }

        public void UpdateStartingLocationTexts()
        {
            foreach (PlayerLocationIndicator indicator in startingLocationIndicators)
                indicator.Players.Clear();

            foreach (PlayerInfo pInfo in players)
            {
                if (pInfo.StartingLocation > 0)
                    startingLocationIndicators[pInfo.StartingLocation - 1].Players.Add(pInfo);
            }

            foreach (PlayerInfo aiInfo in aiPlayers)
            {
                if (aiInfo.StartingLocation > 0)
                    startingLocationIndicators[aiInfo.StartingLocation - 1].Players.Add(aiInfo);
            }

            foreach (PlayerLocationIndicator indicator in startingLocationIndicators)
                indicator.Refresh();

            contextMenu.ClearItems();

            int id = 1;
            var playerList = players.Concat(aiPlayers).ToList();

            for (int i = 0; i < playerList.Count; i++)
            {
                PlayerInfo pInfo = playerList[i];

                string text = pInfo.Name;

                if (pInfo.TeamId > 0)
                {
                    text = teamIds[pInfo.TeamId] + " " + text;
                }

                int index = i;
                XNAContextMenuItem item = new XNAContextMenuItem()
                {
                    Text = id + ". " + text,
                    TextColor = pInfo.ColorId > 0 ? mpColors[pInfo.ColorId - 1].XnaColor : Color.White,
                    SelectAction = () => ContextMenu_OptionSelected(index),
                };
                contextMenu.AddItem(item);

                id++;
            }

            if (EnableContextMenu && contextMenu.Enabled && contextMenu.Visible)
            {
                contextMenu.Disable();
                contextMenu.Open(lastContextMenuPoint);
            }
        }

        public override void OnMouseEnter()
        {
            foreach (PlayerLocationIndicator indicator in startingLocationIndicators)
                indicator.BackgroundShown = true;

            if (GameModeMap != null && !string.IsNullOrEmpty(GameModeMap.Map.Briefing))
            {
                CoopBriefingBox.SetFadeVisibility(false);
            }
            else
                CoopBriefingBox.Disable();

            base.OnMouseEnter();
        }

        public override void OnMouseLeave()
        {
            foreach (PlayerLocationIndicator indicator in startingLocationIndicators)
                indicator.BackgroundShown = false;

            if (GameModeMap != null && !string.IsNullOrEmpty(GameModeMap.Map.Briefing))
            {
                CoopBriefingBox.SetText(GameModeMap.Map.Briefing);
                CoopBriefingBox.SetFadeVisibility(true);
            }

            base.OnMouseLeave();
        }

        public override void OnLeftClick(InputEventArgs inputEventArgs)
        {
            inputEventArgs.Handled = true;

            if (Keyboard.IsKeyHeldDown(Keys.LeftControl))
            {
                FileInfo previewFileInfo = SafePath.GetFile(ProgramConstants.GamePath, GameModeMap.Map.PreviewPath);

                if (previewFileInfo.Exists)
                    ProcessLauncher.StartShellProcess(previewFileInfo.FullName);
            }

            base.OnLeftClick(inputEventArgs);
        }

        public override void Update(GameTime gameTime)
        {
            if (previewRequestNeeded)
            {
                previewRequestNeeded = false;
                _ = MapPreviewGenerationService.Request(this, GameModeMap?.Map);
            }

            base.Update(gameTime);
        }

        public override void Draw(GameTime gameTime)
        {
            DrawPanel();

            if (mapPreviewTexture != null)
            {
                Point renderPoint = GetRenderPoint();

                if (useNearestNeighbour)
                {
                    Renderer.PushSettings(new SpriteBatchSettings(SpriteSortMode.Deferred, null, SamplerState.PointClamp, null, null, null));
                    DrawPreviewTexture(renderPoint);
                    Renderer.PopSettings();
                }
                else
                {
                    DrawPreviewTexture(renderPoint);
                }

                if (DrawBorders)
                    DrawPanelBorders();

                foreach (var extraTexture in extraTextures)
                {
                    if (!extraTexture.Toggleable || UserINISettings.Instance.DisplayToggleableExtraTextures)
                    {
                        Renderer.DrawTexture(extraTexture.Texture,
                            new Rectangle(renderPoint.X + extraTexture.ControlAreaPoint.X,
                            renderPoint.Y + extraTexture.ControlAreaPoint.Y,
                            extraTexture.Texture.Width, extraTexture.Texture.Height), Color.White);
                    }
                }
            }
            else if (DrawBorders)
            {
                DrawPanelBorders();
            }

            DrawChildren(gameTime);
        }

        private void DrawPreviewTexture(Point renderPoint)
        {
            Renderer.DrawTexture(mapPreviewTexture,
                new Rectangle(renderPoint.X + textureRectangle.X,
                renderPoint.Y + textureRectangle.Y,
                textureRectangle.Width, textureRectangle.Height),
                Color.White);
        }
    }

    public class LocalStartingLocationEventArgs : EventArgs
    {
        public LocalStartingLocationEventArgs(int startingLocationIndex)
        {
            StartingLocationIndex = startingLocationIndex;
        }

        public int StartingLocationIndex { get; set; }
    }
}
