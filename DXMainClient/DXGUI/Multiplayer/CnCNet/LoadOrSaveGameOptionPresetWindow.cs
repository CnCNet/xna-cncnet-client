using System;
using System.Linq;
using ClientGUI;
using DTAClient.Domain.Multiplayer;
using DTAClient.Online.EventArguments;
using ClientCore.Extensions;
using Microsoft.Xna.Framework;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;

namespace DTAClient.DXGUI.Multiplayer.CnCNet
{
    public class LoadOrSaveGameOptionPresetWindow : INItializableWindow
    {
        private bool _isLoad;

        private XNALabel lblHeader;

        private XNADropDownItem ddiCreatePresetItem;

        private XNADropDownItem ddiSelectPresetItem;

        private XNAClientButton btnLoadSave;

        private XNAClientButton btnDelete;

        private XNAClientDropDown ddPresetSelect;

        private XNALabel lblNewPresetName;

        private XNATextBox tbNewPresetName;

        public EventHandler<GameOptionPresetEventArgs> PresetLoaded;

        public EventHandler<GameOptionPresetEventArgs> PresetSaved;

        public LoadOrSaveGameOptionPresetWindow(WindowManager windowManager) : base(windowManager)
        {
        }

        public override void Initialize()
        {
            Name = "LoadOrSaveGameOptionPresetWindow";
            ClientRectangle = new Rectangle(0, 0, 325, 185);
            PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.STRETCHED;
            BackgroundTexture = AssetLoader.CreateTexture(new Color(0, 0, 0, 255), 1, 1);

            base.Initialize();

            lblHeader = FindChild<XNALabel>(nameof(lblHeader));

            ddiCreatePresetItem = new XNADropDownItem();
            ddiCreatePresetItem.Text = "[Create New]".L10N("Client:Main:CreateNewPreset");

            ddiSelectPresetItem = new XNADropDownItem();
            ddiSelectPresetItem.Text = "[Select Preset]".L10N("Client:Main:SelectPreset");
            ddiSelectPresetItem.Selectable = false;

            ddPresetSelect = FindChild<XNAClientDropDown>(nameof(ddPresetSelect));
            ddPresetSelect.SelectedIndexChanged += DropDownPresetSelect_SelectedIndexChanged;

            lblNewPresetName = FindChild<XNALabel>(nameof(lblNewPresetName));

            tbNewPresetName = FindChild<XNATextBox>(nameof(tbNewPresetName));
            tbNewPresetName.TextChanged += (sender, args) => RefreshButtons();

            btnLoadSave = FindChild<XNAClientButton>(nameof(btnLoadSave));
            btnLoadSave.LeftClick += BtnLoadSave_LeftClick;

            btnDelete = FindChild<XNAClientButton>(nameof(btnDelete));
            btnDelete.LeftClick += BtnDelete_LeftClick;

            FindChild<XNAClientButton>("btnCancel").LeftClick += (sender, args) => Disable();
        }

        /// <summary>
        /// Show the window.
        /// </summary>
        /// <param name="isLoad">The "mode" for the window: load vs save.</param>
        public void Show(bool isLoad)
        {
            _isLoad = isLoad;
            lblHeader.Text = _isLoad ? "Load Preset".L10N("Client:Main:LoadPreset") : "Save Preset".L10N("Client:Main:SavePreset");
            btnLoadSave.Text = _isLoad ? "Load".L10N("Client:Main:ButtonLoad") : "Save".L10N("Client:Main:ButtonSave");

            if (_isLoad)
                ShowLoad();
            else
                ShowSave();

            RefreshButtons();
            CenterOnParent();
            Enable();
        }

        /// <summary>
        /// Callback when the Preset drop down selection has changed
        /// </summary>
        private void DropDownPresetSelect_SelectedIndexChanged(object sender, EventArgs eventArgs)
        {
            if (!_isLoad)
                DropDownPresetSelect_SelectedIndexChanged_IsSave();

            RefreshButtons();
        }

        /// <summary>
        /// Callback when the Preset drop down selection has changed during "save" mode
        /// </summary>
        private void DropDownPresetSelect_SelectedIndexChanged_IsSave()
        {
            if (IsCreatePresetSelected)
            {
                // show the field to specify a new name when "create" option is selected in drop down
                tbNewPresetName.Enable();
                lblNewPresetName.Enable();
            }
            else
            {
                // hide the field to specify a new name when an existing preset is selected
                tbNewPresetName.Disable();
                lblNewPresetName.Disable();
            }
        }

        /// <summary>
        /// Refresh the state of the load/save button
        /// </summary>
        private void RefreshButtons()
        {
            if (_isLoad)
                btnLoadSave.Enabled = !IsSelectPresetSelected;
            else
                btnLoadSave.Enabled = !IsCreatePresetSelected || !IsNewPresetNameFieldEmpty;

            btnDelete.Enabled = !IsCreatePresetSelected && !IsSelectPresetSelected;
        }

        private bool IsCreatePresetSelected => ddPresetSelect.SelectedItem == ddiCreatePresetItem;
        private bool IsSelectPresetSelected => ddPresetSelect.SelectedItem == ddiSelectPresetItem;
        private bool IsNewPresetNameFieldEmpty => string.IsNullOrWhiteSpace(tbNewPresetName.Text);

        /// <summary>
        /// Populate the preset drop down from saved presets
        /// </summary>
        private void LoadPresets()
        {
            ddPresetSelect.Items.Clear();
            ddPresetSelect.Items.Add(_isLoad ? ddiSelectPresetItem : ddiCreatePresetItem);
            ddPresetSelect.SelectedIndex = 0;

            ddPresetSelect.Items.AddRange(GameOptionPresets.Instance
                .GetPresetNames()
                .OrderBy(name => name)
                .Select(name => new XNADropDownItem()
                {
                    Text = name
                }));
        }

        /// <summary>
        /// Show the current window in the "load" mode context
        /// </summary>
        private void ShowLoad()
        {
            LoadPresets();

            // do not show fields to specify a preset name during "load" mode
            lblNewPresetName.Disable();
            tbNewPresetName.Disable();
        }

        /// <summary>
        /// Show the current window in the "save" mode context
        /// </summary>
        private void ShowSave()
        {
            LoadPresets();

            // show fields to specify a preset name during "save" mode
            lblNewPresetName.Enable();
            tbNewPresetName.Enable();
            tbNewPresetName.Text = string.Empty;
        }

        private void BtnLoadSave_LeftClick(object sender, EventArgs e)
        {
            var selectedItem = ddPresetSelect.Items[ddPresetSelect.SelectedIndex];
            if (_isLoad)
            {
                PresetLoaded?.Invoke(this, new GameOptionPresetEventArgs(selectedItem.Text));
            }
            else
            {
                var presetName = IsCreatePresetSelected ? tbNewPresetName.Text : selectedItem.Text;
                PresetSaved?.Invoke(this, new GameOptionPresetEventArgs(presetName));
            }

            Disable();
        }

        private void BtnDelete_LeftClick(object sender, EventArgs e)
        {
            var selectedItem = ddPresetSelect.Items[ddPresetSelect.SelectedIndex];
            var messageBox = XNAMessageBox.ShowYesNoDialog(WindowManager,
                "Confirm Preset Delete".L10N("Client:Main:ConfirmPresetDeleteTitle"),
                "Are you sure you want to delete this preset?".L10N("Client:Main:ConfirmPresetDeleteText") + "\n\n" + selectedItem.Text);
            messageBox.YesClickedAction = box =>
            {
                GameOptionPresets.Instance.DeletePreset(selectedItem.Text);
                ddPresetSelect.Items.Remove(selectedItem);
                ddPresetSelect.SelectedIndex = 0;
            };
        }
    }
}
