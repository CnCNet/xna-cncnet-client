using ClientCore;
using ClientCore.Display;
using ClientCore.Extensions;
using ClientCore.I18N;
using ClientGUI;
using DTAClient.Domain;
using Microsoft.Win32;
using Rampastring.Tools;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DTAClient.DXGUI.Generic.OptionPanels
{
    class DisplayOptionsPanel : XNAOptionsPanel
    {
        // Mouse must move at least this many pixels from click point before drag selection activates.
        private const int DRAG_DISTANCE_DEFAULT = 4;
        private const int ORIGINAL_RESOLUTION_WIDTH = 640;

        private readonly DirectDrawWrapperManager directDrawWrapperManager;

        public DisplayOptionsPanel(WindowManager windowManager, UserINISettings iniSettings, DirectDrawWrapperManager directDrawWrapperManager)
            : base(windowManager, iniSettings)
        {
            this.directDrawWrapperManager = directDrawWrapperManager;
        }

        private XNAClientDropDown ddIngameResolution;
        private XNAClientDropDown ddDetailLevel;
        private XNAClientDropDown ddRenderer;
        private XNAClientCheckBox chkWindowedMode;
        private XNAClientCheckBox chkBorderlessWindowedMode;
        private XNAClientCheckBox chkBackBufferInVRAM;
        private XNAClientPreferredItemDropDown ddClientResolution;
        private XNAClientCheckBox chkBorderlessClient;
        private XNAClientCheckBox chkIntegerScaledClient;
        private XNAClientDropDown ddClientTheme;
        private XNAClientDropDown ddTranslation;

        private XNALabel lblCompatibilityFixes;
        private XNALabel lblGameCompatibilityFix;
        private XNALabel lblMapEditorCompatibilityFix;
        private XNAClientButton btnGameCompatibilityFix;
        private XNAClientButton btnMapEditorCompatibilityFix;

        private bool GameCompatFixInstalled = false;
        private bool FinalSunCompatFixInstalled = false;
        private bool GameCompatFixDeclined = false;
        //private bool FinalSunCompatFixDeclined = false;


        public override void Initialize()
        {
            base.Initialize();

            ddIngameResolution = FindChild<XNAClientDropDown>(nameof(ddIngameResolution));

            // Add in-game resolutions
            {
                ScreenResolution maximumIngameResolution = ClientConfiguration.Instance.MaximumIngameResolution;

                SortedSet<ScreenResolution> resolutions = XNAScreenResolutionManager.GetFullScreenResolutions(
                    minResolution: ClientConfiguration.Instance.MinimumIngameResolution,
                    maxResolution: maximumIngameResolution);

                // Add custom in-game resolutions
                ScreenResolution minimumIngameResolution = ClientConfiguration.Instance.MinimumIngameResolution;
                var customIngameResolutions = XNAScreenResolutionManager.GetCustomIngameResolutions();
                foreach (var customRes in customIngameResolutions)
                {
                    // Throw on too small or too large in-game resolutions
                    if (!customRes.Fits(minimumIngameResolution))
                        throw new ClientConfigurationException($"Custom in-game resolution {customRes} is too small. Please check 'MinimumIngameWidth' and 'MinimumIngameHeight' in 'ClientDefinitions.ini' file.");

                    if (!maximumIngameResolution.Fits(customRes))
                        throw new ClientConfigurationException($"Custom in-game resolution {customRes} is too large. Please check 'MaximumIngameWidth' and 'MaximumIngameHeight' in 'ClientDefinitions.ini' file.");

                    resolutions.Add(customRes);
                }

                foreach (var res in resolutions)
                    ddIngameResolution.AddItem(res.ToString());
            }

            ddDetailLevel = FindChild<XNAClientDropDown>(nameof(ddDetailLevel));
            ddDetailLevel.AddItem("Low".L10N("Client:DTAConfig:DetailLevelLow"));
            ddDetailLevel.AddItem("Medium".L10N("Client:DTAConfig:DetailLevelMedium"));
            ddDetailLevel.AddItem("High".L10N("Client:DTAConfig:DetailLevelHigh"));

            ddRenderer = FindChild<XNAClientDropDown>(nameof(ddRenderer));

            foreach (var renderer in directDrawWrapperManager.GetRenderers(ClientConfiguration.Instance.GetOperatingSystemVersion()))
            {
                ddRenderer.AddItem(new XNADropDownItem()
                {
                    Text = renderer.UIName,
                    Tag = renderer
                });
            }

            chkWindowedMode = FindChild<XNAClientCheckBox>(nameof(chkWindowedMode));
            chkWindowedMode.CheckedChanged += ChkWindowedMode_CheckedChanged;

            chkBorderlessWindowedMode = FindChild<XNAClientCheckBox>(nameof(chkBorderlessWindowedMode));
            chkBorderlessWindowedMode.AllowChecking = false;

            chkBackBufferInVRAM = FindChild<XNAClientCheckBox>(nameof(chkBackBufferInVRAM));

            ddClientResolution = FindChild<XNAClientPreferredItemDropDown>(nameof(ddClientResolution));
            ddClientResolution.AllowDropDown = false;
            ddClientResolution.PreferredItemLabel ??= "(recommended)".L10N("Client:DTAConfig:Recommended");

            // Add client resolutions
            {
                ScreenResolution minimumClientResolution = ClientConfiguration.Instance.MinimumClientResolution;

                XNAScreenResolutionManager.RequireDesktopResolutionFitsMinimumResolution(minimumClientResolution);

                SortedSet<ScreenResolution> scaledRecommendedResolutions = XNAScreenResolutionManager.GetRecommendedResolutions();

                SortedSet<ScreenResolution> resolutions = [
                    .. XNAScreenResolutionManager.GetFullScreenResolutions(minResolution: minimumClientResolution),
                    .. XNAScreenResolutionManager.GetWindowedResolutions(minResolution: minimumClientResolution),
                    .. scaledRecommendedResolutions,
                ];
                List<ScreenResolution> resolutionList = resolutions.ToList();

                Debug.Assert(resolutionList.Count > 0, "No client resolutions available. This should be impossible.");

                foreach (ScreenResolution res in resolutionList)
                {
                    var item = new XNADropDownItem();
                    item.Text = res.ToString();
                    item.Tag = res.ToString();
                    ddClientResolution.AddItem(item);
                }

                // So we add the optimal resolutions to the list, sort it and then find
                // out the optimal resolution index - it's inefficient, but works
                // Note: ddClientResolution.PreferredItemIndexes is assumed in ascending order

                foreach (ScreenResolution scaledRecommendedResolution in scaledRecommendedResolutions)
                {
                    int index = resolutionList.FindIndex(res => res == scaledRecommendedResolution);
                    if (index > -1)
                        ddClientResolution.PreferredItemIndexes.Add(index);
                }
            }

            chkBorderlessClient = FindChild<XNAClientCheckBox>(nameof(chkBorderlessClient));
            chkBorderlessClient.CheckedChanged += ChkBorderlessMenu_CheckedChanged;
            chkBorderlessClient.Checked = true;

            chkIntegerScaledClient = FindChild<XNAClientCheckBox>(nameof(chkIntegerScaledClient));
            chkIntegerScaledClient.Checked = IniSettings.IntegerScaledClient.Value;

            ddClientTheme = FindChild<XNAClientDropDown>(nameof(ddClientTheme));

            int themeCount = ClientConfiguration.Instance.ThemeCount;

            for (int i = 0; i < themeCount; i++)
            {
                string themeName = ClientConfiguration.Instance.GetThemeInfoFromIndex(i).Name;

                string displayName = themeName.L10N($"INI:Themes:{themeName}");
                ddClientTheme.AddItem(new XNADropDownItem { Text = displayName, Tag = themeName });
            }

            ddTranslation = FindChild<XNAClientDropDown>(nameof(ddTranslation));

            foreach (var (translation, name) in Translation.GetTranslations())
                ddTranslation.AddItem(new XNADropDownItem { Text = name, Tag = translation });

            if (ClientConfiguration.Instance.ClientGameType == ClientType.TS)
                SetUpCompatibilityFixControls();
        }

        private void SetUpCompatibilityFixControls()
        {
            lblCompatibilityFixes = FindChild<XNALabel>(nameof(lblCompatibilityFixes));
            lblGameCompatibilityFix = FindChild<XNALabel>(nameof(lblGameCompatibilityFix));
            btnGameCompatibilityFix = FindChild<XNAClientButton>(nameof(btnGameCompatibilityFix));
            lblMapEditorCompatibilityFix = FindChild<XNALabel>(nameof(lblMapEditorCompatibilityFix));
            btnMapEditorCompatibilityFix = FindChild<XNAClientButton>(nameof(btnMapEditorCompatibilityFix));

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                btnGameCompatibilityFix.LeftClick += BtnGameCompatibilityFix_LeftClick;
                btnMapEditorCompatibilityFix.LeftClick += BtnMapEditorCompatibilityFix_LeftClick;

                FindInstalledCompatibilityFixes();
            }

            // These compatibility fixes from 2015 are no longer necessary on modern systems.
            // They are only offered for uninstallation; if they are not installed, hide them.
            if (!FinalSunCompatFixInstalled)
            {
                lblMapEditorCompatibilityFix.Disable();
                btnMapEditorCompatibilityFix.Disable();
            }

            if (!GameCompatFixInstalled)
            {
                lblGameCompatibilityFix.Disable();
                btnGameCompatibilityFix.Disable();
            }

            if (!FinalSunCompatFixInstalled && !GameCompatFixInstalled)
            {
                lblCompatibilityFixes.Disable();
            }
        }

        [SupportedOSPlatform("windows")]
        private void FindInstalledCompatibilityFixes()
        {
            RegistryKey regKey = Registry.CurrentUser.OpenSubKey("SOFTWARE\\Tiberian Sun Client");

            if (regKey != null)
            {
                object tsCompatFixValue = regKey.GetValue("TSCompatFixInstalled", "No");
                string tsCompatFixString = (string)tsCompatFixValue;

                if (tsCompatFixString == "Yes")
                {
                    GameCompatFixInstalled = true;
                }

                object fsCompatFixValue = regKey.GetValue("FSCompatFixInstalled", "No");
                string fsCompatFixString = (string)fsCompatFixValue;

                if (fsCompatFixString == "Yes")
                {
                    FinalSunCompatFixInstalled = true;
                }
            }
        }

        /// <summary>
        /// Asks the user whether they want to install the DTA/TI/TS compatibility fix.
        /// </summary>
        public void PostInit()
        {
            Load();
        }

        [SupportedOSPlatform("windows")]
        private void BtnGameCompatibilityFix_LeftClick(object sender, EventArgs e)
        {
            if (GameCompatFixInstalled)
            {
                try
                {
                    Process sdbinst = Process.Start("sdbinst.exe", "-q -n \"TS Compatibility Fix\"");

                    sdbinst.WaitForExit();

                    Logger.Log("DTA/TI/TS Compatibility Fix succesfully uninstalled.");
                    XNAMessageBox.Show(WindowManager, "Compatibility Fix Uninstalled".L10N("Client:DTAConfig:TSFixUninstallTitle"),
                        "The DTA/TI/TS Compatibility Fix has been succesfully uninstalled.".L10N("Client:DTAConfig:TSFixUninstallText"));

                    RegistryKey regKey = Registry.CurrentUser.OpenSubKey("SOFTWARE", true);
                    regKey = regKey.CreateSubKey("Tiberian Sun Client");
                    regKey.SetValue("TSCompatFixInstalled", "No");

                    GameCompatFixInstalled = false;

                    lblGameCompatibilityFix.Disable();
                    btnGameCompatibilityFix.Disable();

                    if (!FinalSunCompatFixInstalled)
                        lblCompatibilityFixes.Disable();
                }
                catch (Exception ex)
                {
                    Logger.Log("Uninstalling DTA/TI/TS Compatibility Fix failed. Error message: " + ex.ToString());
                    XNAMessageBox.Show(WindowManager, "Uninstalling Compatibility Fix Failed".L10N("Client:DTAConfig:TSFixUninstallFailTitle"),
                        "Uninstalling DTA/TI/TS Compatibility Fix failed. Returned error:".L10N("Client:DTAConfig:TSFixUninstallFailText") + " " + ex.Message);
                }

                return;
            }
        }

        [SupportedOSPlatform("windows")]
        private void BtnMapEditorCompatibilityFix_LeftClick(object sender, EventArgs e)
        {
            if (FinalSunCompatFixInstalled)
            {
                try
                {
                    Process sdbinst = Process.Start("sdbinst.exe", "-q -n \"Final Sun Compatibility Fix\"");

                    sdbinst.WaitForExit();

                    RegistryKey regKey = Registry.CurrentUser.OpenSubKey("SOFTWARE", true);
                    regKey = regKey.CreateSubKey("Tiberian Sun Client");
                    regKey.SetValue("FSCompatFixInstalled", "No");

                    btnMapEditorCompatibilityFix.Text = "Enable".L10N("Client:DTAConfig:TSButtonEnable");

                    Logger.Log("FinalSun Compatibility Fix succesfully uninstalled.");
                    XNAMessageBox.Show(WindowManager, "Compatibility Fix Uninstalled".L10N("Client:DTAConfig:TSFinalSunFixUninstallTitle"),
                        "The FinalSun Compatibility Fix has been succesfully uninstalled.".L10N("Client:DTAConfig:TSFinalSunFixUninstallText"));

                    FinalSunCompatFixInstalled = false;

                    lblMapEditorCompatibilityFix.Disable();
                    btnMapEditorCompatibilityFix.Disable();

                    if (!GameCompatFixInstalled)
                        lblCompatibilityFixes.Disable();
                }
                catch (Exception ex)
                {
                    Logger.Log("Uninstalling FinalSun Compatibility Fix failed. Error message: " + ex.ToString());
                    XNAMessageBox.Show(WindowManager, "Uninstalling Compatibility Fix Failed".L10N("Client:DTAConfig:TSFinalSunFixUninstallFailedTitle"),
                        "Uninstalling FinalSun Compatibility Fix failed. Error message:".L10N("Client:DTAConfig:TSFinalSunFixUninstallFailedText") + " " + ex.Message);
                }

                return;
            }
        }

        private void ChkBorderlessMenu_CheckedChanged(object sender, EventArgs e)
        {
            if (chkBorderlessClient.Checked)
            {
                ddClientResolution.AllowDropDown = false;

                string nativeRes = XNAScreenResolutionManager.SafeFullScreenResolution;

                int nativeResIndex = ddClientResolution.Items.FindIndex(i => (string)i.Tag == nativeRes);
                if (nativeResIndex > -1)
                    ddClientResolution.SelectedIndex = nativeResIndex;
            }
            else
            {
                ddClientResolution.AllowDropDown = true;

                if (ddClientResolution.PreferredItemIndexes.Count > 0)
                {
                    // Note: ddClientResolution.PreferredItemIndexes is assumed in ascending order
                    int optimalWindowedResIndex = ddClientResolution.PreferredItemIndexes[^1];
                    ddClientResolution.SelectedIndex = optimalWindowedResIndex;
                }
            }
        }

        private void ChkWindowedMode_CheckedChanged(object sender, EventArgs e)
        {
            if (chkWindowedMode.Checked)
            {
                chkBorderlessWindowedMode.AllowChecking = true;
                return;
            }

            chkBorderlessWindowedMode.AllowChecking = false;
            chkBorderlessWindowedMode.Checked = false;
        }

        /// <summary>
        /// Loads the user's preferred renderer.
        /// </summary>
        private void LoadRenderer()
        {
            int index = ddRenderer.Items.FindIndex(
                           r => ((DirectDrawWrapper)r.Tag).InternalName == directDrawWrapperManager.SelectedRenderer.InternalName);

            if (index < 0 && directDrawWrapperManager.SelectedRenderer.Hidden)
            {
                ddRenderer.AddItem(new XNADropDownItem()
                {
                    Text = directDrawWrapperManager.SelectedRenderer.UIName,
                    Tag = directDrawWrapperManager.SelectedRenderer
                });
                index = ddRenderer.Items.Count - 1;
            }

            ddRenderer.SelectedIndex = index;
        }

        public override void Load()
        {
            base.Load();

            LoadRenderer();
            ddDetailLevel.SelectedIndex = UserINISettings.Instance.DetailLevel;

            string currentRes = UserINISettings.Instance.IngameScreenWidth.Value +
                "x" + UserINISettings.Instance.IngameScreenHeight.Value;

            int index = ddIngameResolution.Items.FindIndex(i => i.Text == currentRes);

            ddIngameResolution.SelectedIndex = index > -1 ? index : 0;

            // Wonder what this "Win8CompatMode" actually does..
            // Disabling it used to be TS-DDRAW only, but it was never enabled after 
            // you had tried TS-DDRAW once, so most players probably have it always
            // disabled anyway
            IniSettings.Win8CompatMode.Value = "No";

            var renderer = (DirectDrawWrapper)ddRenderer.SelectedItem.Tag;

            if (renderer.UsesCustomWindowedOption())
            {
                // For renderers that have their own windowed mode implementation
                // enabled through their own config INI file
                // (for example DxWnd and CnC-DDRAW)

                IniFile rendererSettingsIni = new IniFile(SafePath.CombineFilePath(ProgramConstants.GamePath, renderer.ConfigFileName));

                chkWindowedMode.Checked = rendererSettingsIni.GetBooleanValue(renderer.WindowedModeSection,
                    renderer.WindowedModeKey, false);

                if (!string.IsNullOrEmpty(renderer.BorderlessWindowedModeKey))
                {
                    bool setting = rendererSettingsIni.GetBooleanValue(renderer.WindowedModeSection,
                        renderer.BorderlessWindowedModeKey, false);
                    chkBorderlessWindowedMode.Checked = renderer.IsBorderlessWindowedModeKeyReversed ? !setting : setting;
                }
                else
                {
                    chkBorderlessWindowedMode.Checked = UserINISettings.Instance.BorderlessWindowedMode;
                }
            }
            else
            {
                chkWindowedMode.Checked = UserINISettings.Instance.WindowedMode;
                chkBorderlessWindowedMode.Checked = UserINISettings.Instance.BorderlessWindowedMode;
            }

            string currentClientRes = IniSettings.ClientResolutionX.Value + "x" + IniSettings.ClientResolutionY.Value;

            int clientResIndex = ddClientResolution.Items.FindIndex(i => (string)i.Tag == currentClientRes);

            ddClientResolution.SelectedIndex = clientResIndex > -1 ? clientResIndex : 0;

            chkBorderlessClient.Checked = UserINISettings.Instance.BorderlessWindowedClient;

            int selectedThemeIndex = ddClientTheme.Items.FindIndex(
                ddi => (string)ddi.Tag == UserINISettings.Instance.ClientTheme);
            ddClientTheme.SelectedIndex = selectedThemeIndex > -1 ? selectedThemeIndex : 0;

            foreach (string localeCode in new string[] { UserINISettings.Instance.Translation, Translation.GetDefaultTranslationLocaleCode(), ProgramConstants.HARDCODED_LOCALE_CODE })
            {
                int selectedTranslationIndex = ddTranslation.Items.FindIndex(
                    ddi => localeCode.Equals((string)ddi.Tag, StringComparison.InvariantCultureIgnoreCase));

                if (selectedTranslationIndex > -1)
                {
                    ddTranslation.SelectedIndex = selectedTranslationIndex;
                    break;
                }
            }

            Debug.Assert(ddTranslation.SelectedIndex > -1, "No translation was selected");

            if (ClientConfiguration.Instance.ClientGameType == ClientType.TS)
            {
                chkBackBufferInVRAM.Checked = !UserINISettings.Instance.BackBufferInVRAM;
            }
            else
            {
                chkBackBufferInVRAM.Checked = UserINISettings.Instance.BackBufferInVRAM;
            }
        }

        public override bool Save()
        {
            bool restartRequired = base.Save();

            IniSettings.DetailLevel.Value = ddDetailLevel.SelectedIndex;

            ScreenResolution ingameRes = ddIngameResolution.SelectedItem.Text;

            (IniSettings.IngameScreenWidth.Value, IniSettings.IngameScreenHeight.Value) = ingameRes;

            // Calculate drag selection distance, scale it with resolution width
            // CustomDragDistance > 0 overrides auto-scaling for players who need a specific value
            int dragDistance = IniSettings.CustomDragDistance.Value > 0
                ? IniSettings.CustomDragDistance.Value
                : ingameRes.Width / ORIGINAL_RESOLUTION_WIDTH * DRAG_DISTANCE_DEFAULT;
            IniSettings.DragDistance.Value = dragDistance;

            var newSelectedRenderer = (DirectDrawWrapper)ddRenderer.SelectedItem.Tag;
            bool isChangingRenderer = newSelectedRenderer != directDrawWrapperManager.SelectedRenderer;

            IniSettings.WindowedMode.Value = chkWindowedMode.Checked &&
                !newSelectedRenderer.UsesCustomWindowedOption();

            IniSettings.BorderlessWindowedMode.Value = chkBorderlessWindowedMode.Checked &&
                string.IsNullOrEmpty(newSelectedRenderer.BorderlessWindowedModeKey);

            ScreenResolution clientRes = (string)ddClientResolution.SelectedItem.Tag;

            if (clientRes.Width != IniSettings.ClientResolutionX.Value ||
                clientRes.Height != IniSettings.ClientResolutionY.Value)
                restartRequired = true;

            // TODO: since DTAConfig must not rely on DXMainClient, we can't notify the client to dynamically change the resolution or togging borderless windowed mode. Thus, we need to restart the client as a workaround.

            (IniSettings.ClientResolutionX.Value, IniSettings.ClientResolutionY.Value) = clientRes;

            if (IniSettings.BorderlessWindowedClient.Value != chkBorderlessClient.Checked)
                restartRequired = true;

            IniSettings.BorderlessWindowedClient.Value = chkBorderlessClient.Checked;

            if (IniSettings.IntegerScaledClient.Value != chkIntegerScaledClient.Checked)
                restartRequired = true;

            IniSettings.IntegerScaledClient.Value = chkIntegerScaledClient.Checked;

            restartRequired = restartRequired || IniSettings.ClientTheme != (string)ddClientTheme.SelectedItem.Tag;

            IniSettings.ClientTheme.Value = (string)ddClientTheme.SelectedItem.Tag;

            {
                bool updateTranslation = !IniSettings.Translation.ToString().Equals((string)ddTranslation.SelectedItem.Tag, StringComparison.InvariantCultureIgnoreCase);

                restartRequired = restartRequired || updateTranslation;

                IniSettings.Translation.Value = (string)ddTranslation.SelectedItem.Tag;

                if (updateTranslation)
                    IniSettings.TranslationGameFilesVersion.Value = string.Empty;
            }

            if (ClientConfiguration.Instance.ClientGameType == ClientType.TS)
                IniSettings.BackBufferInVRAM.Value = !chkBackBufferInVRAM.Checked;
            else
                IniSettings.BackBufferInVRAM.Value = chkBackBufferInVRAM.Checked;

            directDrawWrapperManager.Save(newSelectedRenderer);

            if (directDrawWrapperManager.SelectedRenderer.UsesCustomWindowedOption())
            {
                IniFile rendererSettingsIni = new IniFile(SafePath.CombineFilePath(ProgramConstants.GamePath, directDrawWrapperManager.SelectedRenderer.ConfigFileName));

                rendererSettingsIni.SetBooleanValue(directDrawWrapperManager.SelectedRenderer.WindowedModeSection,
                    directDrawWrapperManager.SelectedRenderer.WindowedModeKey, chkWindowedMode.Checked);

                if (!string.IsNullOrEmpty(directDrawWrapperManager.SelectedRenderer.BorderlessWindowedModeKey))
                {
                    bool borderlessModeIniValue = chkBorderlessWindowedMode.Checked;
                    if (directDrawWrapperManager.SelectedRenderer.IsBorderlessWindowedModeKeyReversed)
                        borderlessModeIniValue = !borderlessModeIniValue;

                    rendererSettingsIni.SetBooleanValue(directDrawWrapperManager.SelectedRenderer.WindowedModeSection,
                        directDrawWrapperManager.SelectedRenderer.BorderlessWindowedModeKey, borderlessModeIniValue);
                }

                rendererSettingsIni.WriteIniFile();
            }

            if (ClientConfiguration.Instance.ClientGameType == ClientType.TS)
            {
                if (ClientConfiguration.Instance.CopyResolutionDependentLanguageDLL)
                {
                    string languageDllDestinationPath = SafePath.CombineFilePath(ProgramConstants.GamePath, "Language.dll");

                    FileInfo fileInfo = SafePath.GetFile(languageDllDestinationPath);
                    if (fileInfo.Exists)
                    {
                        fileInfo.IsReadOnly = false;
                        fileInfo.Delete();
                    }

                    if (ingameRes.Width >= 1024 && ingameRes.Height >= 720)
                        File.Copy(SafePath.CombineFilePath(ProgramConstants.GamePath, "Resources", "language_1024x720.dll"), languageDllDestinationPath);
                    else if (ingameRes.Width >= 800 && ingameRes.Height >= 600)
                        File.Copy(SafePath.CombineFilePath(ProgramConstants.GamePath, "Resources", "language_800x600.dll"), languageDllDestinationPath);
                    else
                        File.Copy(SafePath.CombineFilePath(ProgramConstants.GamePath, "Resources", "language_640x480.dll"), languageDllDestinationPath);
                }
            }

#if ISWINDOWS
            // Since `CheckAndPromptFix` method might restart the client if the admin rights are required, we do this at the end of the Save() method
            if (isChangingRenderer && !directDrawWrapperManager.SelectedRenderer.IsDummy)
                DirectDrawCompatibilityChecker.CheckAndPromptFix(WindowManager);
#endif

            return restartRequired;
        }

    }
}
