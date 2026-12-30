using ClientCore;
using ClientCore.Extensions;
using ClientGUI;
using ClientUpdater;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;

namespace DTAClient.DXGUI.Generic.OptionPanels
{
    class UpdaterOptionsPanel : XNAOptionsPanel
    {
        public UpdaterOptionsPanel(WindowManager windowManager, UserINISettings iniSettings)
            : base(windowManager, iniSettings)
        {
        }

        public event EventHandler OnForceUpdate;

        private XNAListBox lbUpdateServerList;
        private XNAClientCheckBox chkAutoCheck;
        private XNAClientButton btnForceUpdate;

        public override void Initialize()
        {
            base.Initialize();

            lbUpdateServerList = FindChild<XNAListBox>("lblUpdateServerList");

            FindChild<XNAClientButton>("btnMoveUp").LeftClick += btnMoveUp_LeftClick;
            FindChild<XNAClientButton>("btnMoveDown").LeftClick += btnMoveDown_LeftClick;

            chkAutoCheck = FindChild<XNAClientCheckBox>(nameof(chkAutoCheck));

            btnForceUpdate = FindChild<XNAClientButton>(nameof(btnForceUpdate));
            btnForceUpdate.LeftClick += BtnForceUpdate_LeftClick;
        }

        private void BtnForceUpdate_LeftClick(object sender, EventArgs e)
        {
            var msgBox = new XNAMessageBox(WindowManager, "Force Update Confirmation".L10N("Client:DTAConfig:ForceUpdateConfirmTitle"),
                    ("WARNING: Force update will result in files being re-verified\n" +
                    "and re-downloaded. While this may fix problems with game\n" +
                    "files, this also may delete some custom modifications\n" +
                    "made to this installation. Use at your own risk!\n\n" +
                    "If you proceed, the options window will close and the\n" +
                    "client will proceed to checking for updates.\n\n" +
                    "Do you really want to force update?").L10N("Client:DTAConfig:ForceUpdateConfirmText") + "\n", XNAMessageBoxButtons.YesNo);
            msgBox.Show();
            msgBox.YesClickedAction = ForceUpdateMsgBox_YesClicked;
        }

        private void ForceUpdateMsgBox_YesClicked(XNAMessageBox obj)
        {
            Updater.ClearVersionInfo();
            OnForceUpdate?.Invoke(this, EventArgs.Empty);
        }

        private void btnMoveUp_LeftClick(object sender, EventArgs e)
        {
            int selectedIndex = lbUpdateServerList.SelectedIndex;

            if (selectedIndex < 1)
                return;

            var tmp = lbUpdateServerList.Items[selectedIndex - 1];
            lbUpdateServerList.Items[selectedIndex - 1] = lbUpdateServerList.Items[selectedIndex];
            lbUpdateServerList.Items[selectedIndex] = tmp;

            lbUpdateServerList.SelectedIndex--;

            Updater.MoveMirrorUp(selectedIndex);
        }

        private void btnMoveDown_LeftClick(object sender, EventArgs e)
        {
            int selectedIndex = lbUpdateServerList.SelectedIndex;

            if (selectedIndex > lbUpdateServerList.Items.Count - 2 || selectedIndex < 0)
                return;

            var tmp = lbUpdateServerList.Items[selectedIndex + 1];
            lbUpdateServerList.Items[selectedIndex + 1] = lbUpdateServerList.Items[selectedIndex];
            lbUpdateServerList.Items[selectedIndex] = tmp;

            lbUpdateServerList.SelectedIndex++;

            Updater.MoveMirrorDown(selectedIndex);
        }

        public override void Load()
        {
            base.Load();

            lbUpdateServerList.Clear();

            foreach (var updaterMirror in Updater.UpdateMirrors)
            {

                string name = updaterMirror.Name.L10N($"INI:UpdateMirrors:{updaterMirror.Name}:Name");
                string location = updaterMirror.Location.L10N($"INI:UpdateMirrors:{updaterMirror.Name}:Location");

                lbUpdateServerList.AddItem(name +
                    (!string.IsNullOrEmpty(location)
                        ? $" ({location})"
                        : string.Empty));
            }

            chkAutoCheck.Checked = IniSettings.CheckForUpdates;
        }

        public override bool Save()
        {
            bool restartRequired = base.Save();

            IniSettings.CheckForUpdates.Value = chkAutoCheck.Checked;

            IniSettings.SettingsIni.EraseSectionKeys("DownloadMirrors");

            int id = 0;

            foreach (UpdateMirror um in Updater.UpdateMirrors)
            {
                IniSettings.SettingsIni.SetStringValue("DownloadMirrors", id.ToString(), um.Name);
                id++;
            }

            return restartRequired;
        }

        public override void ToggleMainMenuOnlyOptions(bool enable)
        {
            btnForceUpdate.AllowClick = enable;
        }
    }
}
