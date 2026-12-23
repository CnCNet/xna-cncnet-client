using ClientCore;
using ClientGUI;
using DTAClient.Domain;
using Microsoft.Xna.Framework;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using Rampastring.Tools;
using System;
using System.Diagnostics;

namespace DTAClient.DXGUI.Generic
{
    public class ExtrasWindow : INItializableWindow
    {
        private StatisticsWindow statisticsWindow;

        public ExtrasWindow(WindowManager windowManager, StatisticsWindow statisticsWindow) : base(windowManager)
        {
            this.statisticsWindow = statisticsWindow;
        }

        public override void Initialize()
        {
            Name = "ExtrasWindow";
            ClientRectangle = new Rectangle(0, 0, 284, 190);
            BackgroundTexture = AssetLoader.LoadTexture("extrasMenu.png");

            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

            base.Initialize();

            FindChild<XNAClientButton>("btnExStatistics").LeftClick += BtnExStatistics_LeftClick;
            FindChild<XNAClientButton>("btnExMapEditor").LeftClick += BtnExMapEditor_LeftClick;
            FindChild<XNAClientButton>("btnExCredits").LeftClick += BtnExCredits_LeftClick;
            FindChild<XNAClientButton>("btnExCancel").LeftClick += BtnExCancel_LeftClick;

            CenterOnParent();
        }

        private void BtnExStatistics_LeftClick(object sender, EventArgs e)
        {
            Disable();
            statisticsWindow.Enable();
        }

        private void BtnExMapEditor_LeftClick(object sender, EventArgs e)
        {
            OSVersion osVersion = ClientConfiguration.Instance.GetOperatingSystemVersion();
            using var mapEditorProcess = new Process();

            if (osVersion != OSVersion.UNIX)
                mapEditorProcess.StartInfo.FileName = SafePath.CombineFilePath(ProgramConstants.GamePath, ClientConfiguration.Instance.MapEditorExePath);
            else
                mapEditorProcess.StartInfo.FileName = SafePath.CombineFilePath(ProgramConstants.GamePath, ClientConfiguration.Instance.UnixMapEditorExePath);

            mapEditorProcess.StartInfo.UseShellExecute = false;

            mapEditorProcess.Start();

            Disable();
        }

        private void BtnExCredits_LeftClick(object sender, EventArgs e)
        {
            ProcessLauncher.StartShellProcess(ClientConfiguration.Instance.CreditsURL);
        }

        private void BtnExCancel_LeftClick(object sender, EventArgs e)
        {
            Disable();
        }
    }
}
