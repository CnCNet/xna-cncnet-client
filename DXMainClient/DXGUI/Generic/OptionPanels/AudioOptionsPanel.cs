using ClientCore;
using ClientGUI;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;

namespace DTAClient.DXGUI.Generic.OptionPanels
{
    class AudioOptionsPanel : XNAOptionsPanel
    {
        private const int VOLUME_SCALE = 10;

        public AudioOptionsPanel(WindowManager windowManager, UserINISettings iniSettings)
            : base(windowManager, iniSettings)
        {
        }

        private XNATrackbar trbScoreVolume;
        private XNATrackbar trbSoundVolume;
        private XNATrackbar trbVoiceVolume;

        private XNALabel lblScoreVolumeValue;
        private XNALabel lblSoundVolumeValue;
        private XNALabel lblVoiceVolumeValue;

        private XNAClientCheckBox chkScoreShuffle;

        private XNALabel lblClientVolumeValue;
        private XNATrackbar trbClientVolume;

        private XNAClientCheckBox chkMainMenuMusic;
        private XNAClientCheckBox chkStopMusicOnMenu;
        private XNAClientCheckBox chkStopGameLobbyMessageAudio;
        private XNAClientCheckBox chkPlaySoundOnGameHosted;

        public override void Initialize()
        {
            base.Initialize();

            lblScoreVolumeValue = FindChild<XNALabel>(nameof(lblScoreVolumeValue));
            trbScoreVolume = FindChild<XNATrackbar>(nameof(trbScoreVolume));
            trbScoreVolume.ValueChanged += TrbScoreVolume_ValueChanged;

            lblSoundVolumeValue = FindChild<XNALabel>(nameof(lblSoundVolumeValue));
            trbSoundVolume = FindChild<XNATrackbar>(nameof(trbSoundVolume));
            trbSoundVolume.ValueChanged += TrbSoundVolume_ValueChanged;

            lblVoiceVolumeValue = FindChild<XNALabel>(nameof(lblVoiceVolumeValue));
            trbVoiceVolume = FindChild<XNATrackbar>(nameof(trbVoiceVolume));
            trbVoiceVolume.ValueChanged += TrbVoiceVolume_ValueChanged;

            lblClientVolumeValue = FindChild<XNALabel>(nameof(lblClientVolumeValue));
            trbClientVolume = FindChild<XNATrackbar>(nameof(trbClientVolume));
            trbClientVolume.ValueChanged += TrbClientVolume_ValueChanged;

            chkScoreShuffle = FindChild<XNAClientCheckBox>(nameof(chkScoreShuffle));
            chkMainMenuMusic = FindChild<XNAClientCheckBox>(nameof(chkMainMenuMusic));
            chkMainMenuMusic.CheckedChanged += ChkMainMenuMusic_CheckedChanged;
            chkStopMusicOnMenu = FindChild<XNAClientCheckBox>(nameof(chkStopMusicOnMenu));
            chkStopGameLobbyMessageAudio = FindChild<XNAClientCheckBox>(nameof(chkStopGameLobbyMessageAudio));
            chkPlaySoundOnGameHosted = FindChild<XNAClientCheckBox>(nameof(chkPlaySoundOnGameHosted));

            WindowManager.SoundPlayer.SetVolume(trbClientVolume.Value / (float)VOLUME_SCALE);
        }

        private void ChkMainMenuMusic_CheckedChanged(object sender, EventArgs e)
        {
            chkStopMusicOnMenu.AllowChecking = chkMainMenuMusic.Checked;
            chkStopMusicOnMenu.Checked = chkMainMenuMusic.Checked;
        }

        private void TrbScoreVolume_ValueChanged(object sender, EventArgs e)
        {
            lblScoreVolumeValue.Text = trbScoreVolume.Value.ToString();
        }

        private void TrbSoundVolume_ValueChanged(object sender, EventArgs e)
        {
            lblSoundVolumeValue.Text = trbSoundVolume.Value.ToString();
        }

        private void TrbVoiceVolume_ValueChanged(object sender, EventArgs e)
        {
            lblVoiceVolumeValue.Text = trbVoiceVolume.Value.ToString();
        }

        private void TrbClientVolume_ValueChanged(object sender, EventArgs e)
        {
            lblClientVolumeValue.Text = trbClientVolume.Value.ToString();
            WindowManager.SoundPlayer.SetVolume(trbClientVolume.Value / (float)VOLUME_SCALE);
        }

        public override void Load()
        {
            base.Load();

            trbScoreVolume.Value = (int)(IniSettings.ScoreVolume * VOLUME_SCALE);
            trbSoundVolume.Value = (int)(IniSettings.SoundVolume * VOLUME_SCALE);
            trbVoiceVolume.Value = (int)(IniSettings.VoiceVolume * VOLUME_SCALE);

            chkScoreShuffle.Checked = IniSettings.IsScoreShuffle;

            trbClientVolume.Value = (int)(IniSettings.ClientVolume * VOLUME_SCALE);

            chkMainMenuMusic.Checked = IniSettings.PlayMainMenuMusic;
            chkStopMusicOnMenu.Checked = IniSettings.StopMusicOnMenu;
            chkStopGameLobbyMessageAudio.Checked = IniSettings.StopGameLobbyMessageAudio;
            chkPlaySoundOnGameHosted.Checked = IniSettings.PlaySoundOnGameHosted;
        }

        public override bool Save()
        {
            bool restartRequired = base.Save();

            IniSettings.ScoreVolume.Value = trbScoreVolume.Value / (double)VOLUME_SCALE;
            IniSettings.SoundVolume.Value = trbSoundVolume.Value / (double)VOLUME_SCALE;
            IniSettings.VoiceVolume.Value = trbVoiceVolume.Value / (double)VOLUME_SCALE;

            IniSettings.IsScoreShuffle.Value = chkScoreShuffle.Checked;

            IniSettings.ClientVolume.Value = trbClientVolume.Value / (double)VOLUME_SCALE;

            IniSettings.PlayMainMenuMusic.Value = chkMainMenuMusic.Checked;
            IniSettings.StopMusicOnMenu.Value = chkStopMusicOnMenu.Checked;
            IniSettings.StopGameLobbyMessageAudio.Value = chkStopGameLobbyMessageAudio.Checked;
            IniSettings.PlaySoundOnGameHosted.Value = chkPlaySoundOnGameHosted.Checked;

            return restartRequired;
        }
    }
}
