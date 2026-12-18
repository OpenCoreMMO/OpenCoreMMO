using System.Threading.Tasks;
using NeoServer.Data.Interfaces;
using NeoServer.Server.Common.Contracts;
using NeoServer.Server.Common.Enums;

namespace NeoServer.Server.Commands.Player;

/// <summary>
///     Decides whether a connection may attempt a login at all, before any credentials are looked at: the server must
///     be open and the connection's IP address must not be banished. Both the login server (character list) and the
///     game server (entering the game) go through it, so they always agree.
/// </summary>
public class LoginRestrictionService(IGameServer game, IIpBansRepository ipBansRepository)
{
    /// <summary>
    ///     Gets the message to show a connection that may not log in right now.
    /// </summary>
    /// <param name="connectionIp">The connection's remote address, with or without the port.</param>
    /// <returns>The message to disconnect the connection with, or <c>null</c> when it may go on with the login.</returns>
    public async Task<string> GetRestrictionMessage(string connectionIp)
    {
        switch (game.State)
        {
            case GameState.Opening:
                return "Gameworld is starting up. Please wait.";
            case GameState.Maintaining:
                return "Gameworld is under maintenance. Please re-connect in a while.";
            case GameState.Closed:
                return "Server is currently closed. Please try again later.";
        }

        if (string.IsNullOrEmpty(connectionIp))
        {
            return null;
        }

        var portSeparatorIndex = connectionIp.IndexOf(':');
        var ipAddress = portSeparatorIndex < 0 ? connectionIp : connectionIp[..portSeparatorIndex];

        var ipBan = await ipBansRepository.ExistBan(ipAddress);
        if (ipBan is null)
        {
            return null;
        }

        return $"Your IP address {ipBan.Ip} has been banished until {ipBan.ExpiresAt:MM/dd/yyyy}.\nReason: {ipBan.Reason}";
    }
}
