using System;

using ClientCore.Extensions;

using ClientGUI;

using DTAClient.Domain.Multiplayer.CnCNet;

using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace DTAClient.DXGUI.Multiplayer.CnCNet
{
    /// <summary>
    /// A window for selecting a CnCNet tunnel server and tunnel mode.
    /// </summary>
    class TunnelSelectionWindow : INItializableWindow
    {
        public TunnelSelectionWindow(WindowManager windowManager) : base(windowManager)
        {
        }

        public event EventHandler<TunnelSelectedEventArgs> TunnelSelected;

        private TunnelListBox lbTunnelList;
        private XNAPanel pnlTunnelListDisabledOverlay;
        private XNALabel lblDescription;
        private XNADropDown ddMode;
        private XNAClientButton btnApply;

        private CnCNetTunnel originalTunnel;
        private TunnelMode originalMode;

        public override void Initialize()
        {
            Name = "TunnelSelectionWindow";

            BackgroundTexture = AssetLoader.LoadTexture("gamecreationoptionsbg.png");
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.STRETCHED;

            base.Initialize();

            lblDescription = FindChild<XNALabel>(nameof(lblDescription));

            ddMode = FindChild<XNADropDown>(nameof(ddMode));
            ddMode.AddItem(new XNADropDownItem { Text = "Dynamic (V3)".L10N("Client:Main:TunnelSelModeDynamic"), Tag = TunnelMode.V3Dynamic });
            ddMode.AddItem(new XNADropDownItem { Text = "Static (V3)".L10N("Client:Main:TunnelSelModeStatic"), Tag = TunnelMode.V3Static });
            ddMode.AddItem(new XNADropDownItem { Text = "Legacy (V2)".L10N("Client:Main:TunnelSelModeLegacy"), Tag = TunnelMode.V2Legacy });
            ddMode.SelectedIndexChanged += DdMode_SelectedIndexChanged;

            lbTunnelList = FindChild<TunnelListBox>(nameof(lbTunnelList));
            lbTunnelList.SelectedIndexChanged += LbTunnelList_SelectedIndexChanged;

            pnlTunnelListDisabledOverlay = FindChild<XNAPanel>(nameof(pnlTunnelListDisabledOverlay));

            btnApply = FindChild<XNAClientButton>(nameof(btnApply));
            btnApply.LeftClick += BtnApply_LeftClick;

            FindChild<XNAClientButton>("btnCancel").LeftClick += BtnCancel_LeftClick;
        }

        protected override void SetUpChildControl(XNAControl child)
        {
            // Reserve space for the longest description that the window can be opened with
            if (child.Name == nameof(lblDescription))
                child.Text = "Line 1" + Environment.NewLine + "Line 2";
        }

        private TunnelMode GetSelectedMode() => (TunnelMode)(ddMode.SelectedItem?.Tag ?? TunnelMode.V3Dynamic);

        private void DdMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            var mode = GetSelectedMode();
            bool isDynamic = mode == TunnelMode.V3Dynamic;

            lbTunnelList.Enabled = !isDynamic;
            pnlTunnelListDisabledOverlay.Visible = isDynamic;
            lbTunnelList.TargetVersion = mode == TunnelMode.V2Legacy ? 2 : 3;

            UpdateApplyButton();
        }

        private void UpdateApplyButton()
        {
            var mode = GetSelectedMode();
            if (mode == TunnelMode.V3Dynamic)
            {
                btnApply.AllowClick = originalMode != TunnelMode.V3Dynamic;
            }
            else
            {
                bool modeChanged = mode != originalMode;
                bool tunnelChanged = originalTunnel == null ||
                    !lbTunnelList.IsTunnelSelected(originalTunnel.Address, originalTunnel.Port);
                btnApply.AllowClick = lbTunnelList.IsValidIndexSelected() && (modeChanged || tunnelChanged);
            }
        }

        private void BtnApply_LeftClick(object sender, EventArgs e)
        {
            Disable();

            var mode = GetSelectedMode();
            CnCNetTunnel tunnel = (mode == TunnelMode.V3Dynamic) ? null : lbTunnelList.GetSelectedTunnel();

            if (mode != TunnelMode.V3Dynamic && tunnel == null)
                return;

            TunnelSelected?.Invoke(this, new TunnelSelectedEventArgs(tunnel, mode));
        }

        private void BtnCancel_LeftClick(object sender, EventArgs e) => Disable();

        private void LbTunnelList_SelectedIndexChanged(object sender, EventArgs e) => UpdateApplyButton();

        /// <summary>
        /// Opens the window with the given description, pre-selecting the current tunnel and mode.
        /// </summary>
        public void Open(string description, CnCNetTunnel currentTunnel = null, TunnelMode currentMode = TunnelMode.V3Dynamic)
        {
            lblDescription.Text = description;
            originalTunnel = currentTunnel;
            originalMode = currentMode;

            ddMode.SelectedIndex = Math.Max(0, ddMode.Items.FindIndex(i => (TunnelMode)i.Tag == currentMode));

            DdMode_SelectedIndexChanged(this, EventArgs.Empty);

            if (GetSelectedMode() != TunnelMode.V3Dynamic && currentTunnel != null)
                lbTunnelList.SelectTunnel(currentTunnel.Address, currentTunnel.Port);
            else
                lbTunnelList.SelectedIndex = -1;

            if (lbTunnelList.SelectedIndex > -1)
            {
                lbTunnelList.SetTopIndex(0);

                int diff = lbTunnelList.SelectedIndex - lbTunnelList.LastIndex;
                if (diff > 0)
                    lbTunnelList.TopIndex = Math.Min(lbTunnelList.TopIndex + diff, lbTunnelList.ItemCount - 1);
            }

            btnApply.AllowClick = false;
            Enable();
        }
    }

}
