using NeoServer.Domain.Common.Contracts.Creatures;

namespace NeoServer.Domain.SafeTrade;

/// <summary>
///     Defines how close two players have to be to trade with each other, both to start a trade
///     and to keep it open.
/// </summary>
internal static class TradeRange
{
    private const int MaxDistanceBetweenPlayers = 2;

    /// <summary>
    ///     Whether the players are too far apart to trade: more than 2 tiles away on either axis,
    ///     or on different floors, however close they are on the map.
    /// </summary>
    public static bool AreTooFarApart(IPlayer player, IPlayer otherPlayer)
    {
        var otherPlayerLocation = otherPlayer.Location;

        return !player.Location.SameFloorAs(otherPlayerLocation) ||
               player.Location.GetMaxSqmDistance(otherPlayerLocation) > MaxDistanceBetweenPlayers;
    }
}
