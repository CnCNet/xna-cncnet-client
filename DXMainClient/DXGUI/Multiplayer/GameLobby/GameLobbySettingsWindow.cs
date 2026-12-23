using ClientCore;
using ClientCore.Extensions;
using ClientGUI;
using DTAClient.Domain.Multiplayer.CnCNet;
using Microsoft.Xna.Framework;
using Rampastring.XNAUI;
using Rampastring.XNAUI.XNAControls;
using System;

namespace DTAClient.DXGUI.Multiplayer.GameLobby;

/// <summary>
/// A window that allows the host to modify game lobby settings.
/// </summary>
public class GameLobbySettingsWindow(WindowManager windowManager) : INItializableWindow(windowManager)
{
    public event EventHandler<GameLobbySettingsEventArgs> SettingsChanged;

    private XNATextBox tbGameName;
    private XNATextBox tbPassword;
    private XNAClientDropDown ddMaxPlayers;
    private XNAClientDropDown ddSkillLevel;

    private string[] SkillLevelOptions;

    public override void Initialize()
    {
        SkillLevelOptions = ClientConfiguration.Instance.GetSkillLevelOptions();

        Name = "GameLobbySettingsWindow";
        ClientRectangle = new Rectangle(0, 0, 400, 188);
        BackgroundTexture = AssetLoader.LoadTexture("gamecreationoptionsbg.png");
        PanelBackgroundDrawMode = PanelBackgroundImageDrawMode.TILED;

        base.Initialize();

        tbGameName = FindChild<XNATextBox>(nameof(tbGameName));
        tbPassword = FindChild<XNATextBox>(nameof(tbPassword));

        ddMaxPlayers = FindChild<XNAClientDropDown>(nameof(ddMaxPlayers));
        for (int i = 8; i > 1; i--)
            ddMaxPlayers.AddItem(i.ToString());
        ddMaxPlayers.SelectedIndex = 0;

        ddSkillLevel = FindChild<XNAClientDropDown>(nameof(ddSkillLevel));

        for (int i = 0; i < SkillLevelOptions.Length; i++)
        {
            string skillLevel = SkillLevelOptions[i];
            string localizedSkillLevel = skillLevel.L10N($"INI:ClientDefinitions:SkillLevel:{i}");
            ddSkillLevel.AddItem(localizedSkillLevel);
        }

        ddSkillLevel.SelectedIndex = ClientConfiguration.Instance.DefaultSkillLevelIndex;

        FindChild<XNAClientButton>("btnSave").LeftClick += BtnSave_LeftClick;
        FindChild<XNAClientButton>("btnCancel").LeftClick += BtnCancel_LeftClick;

        CenterOnParent();
    }

    public void Open(string currentGameName, int currentMaxPlayers, int currentSkillLevel, string currentPassword)
    {
        tbGameName.Text = currentGameName;
        tbPassword.Text = currentPassword ?? string.Empty;
        ddMaxPlayers.SelectedIndex = 8 - currentMaxPlayers;
        ddSkillLevel.SelectedIndex = currentSkillLevel;

        Enable();
    }

    private void BtnSave_LeftClick(object sender, EventArgs e)
    {
        string gameName = NameValidator.GetSanitizedGameName(tbGameName.Text);

        NameValidationError validationError = NameValidator.IsGameNameValid(gameName, out string errorMessage);
        if (validationError != NameValidationError.None)
        {
            XNAMessageBox.Show(WindowManager, "Invalid game name".L10N("Client:Main:InvalidGameName"),
                errorMessage);
            return;
        }

        int maxPlayers = int.Parse(ddMaxPlayers.SelectedItem.Text);
        int skillLevel = ddSkillLevel.SelectedIndex;
        string password = tbPassword.Text;

        SettingsChanged?.Invoke(this, new GameLobbySettingsEventArgs(
            gameName, maxPlayers, skillLevel, password));

        Disable();
    }

    private void BtnCancel_LeftClick(object sender, EventArgs e)
    {
        Disable();
    }
}
