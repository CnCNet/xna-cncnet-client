#nullable enable

namespace DTAClient.DXGUI.Multiplayer.GameLobby;

/// <summary>
/// The reason for cancelling the launch of a multiplayer game.
/// The numeric values are sent to other players, so existing ones must not be changed.
/// </summary>
public enum LaunchCancelReason
{
    LaunchFailed = 0,
    LobbyChanged = 1,
    PlayerNotReady = 2,
    PlayerLeft = 3,
    HostStopped = 4,
}
