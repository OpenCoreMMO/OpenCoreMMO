using FluentAssertions;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.World;
using NeoServer.E2E.Tests.Client.Protocol;
using NeoServer.E2E.Tests.Harness;
using NeoServer.E2E.Tests.Login;
using NeoServer.Networking.Packets.Outgoing;
using NeoServer.Server.Standalone.IoC;

namespace NeoServer.E2E.Tests.Commands;

[Collection(E2ECollection.NAME)]
[Trait("Category", "E2E")]
public sealed class TownCommandTests(E2ECollectionFixture fixture)
{
    // The only town of the E2E map. Its temple is away from the tiles the other E2E tests use,
    // because a character teleported there stays online for the rest of the test run.
    private const uint TownId = 1;

    [SkipOnGitHubActionsFact]
    public async Task God_is_teleported_to_the_town_temple()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var cancellationToken = timeout.Token;

        var templeLocation = GetTempleLocation();

        await using var loggedInClient = await E2ELoginHelper.LoginAsync(
            fixture.Host,
            LoginTestCredentials.GodCharacterName,
            cancellationToken);

        var player = fixture.Host.GetOnlinePlayer(LoginTestCredentials.GodCharacterName);
        (player.Location == templeLocation).Should().BeFalse();

        await loggedInClient.SendGamePacketAsync(GamePacketBuilder.BuildSay($"/town {TownId}"), cancellationToken);

        var reachedTemple = await WaitForLocationAsync(player, templeLocation, cancellationToken);

        reachedTemple.Should().BeTrue();
    }

    [SkipOnGitHubActionsFact]
    public async Task Regular_player_is_not_teleported_to_the_town_temple()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var cancellationToken = timeout.Token;

        var templeLocation = GetTempleLocation();

        await using var loggedInClient = await E2ELoginHelper.LoginAsync(fixture.Host, cancellationToken);

        var player = fixture.Host.GetOnlinePlayer(LoginTestCredentials.CharacterName);
        var locationBeforeCommand = player.Location;
        (locationBeforeCommand == templeLocation).Should().BeFalse();

        await loggedInClient.SendGamePacketAsync(GamePacketBuilder.BuildSay($"/town {TownId}"), cancellationToken);

        // The server handles the messages of one connection in order, so once this second message is
        // echoed back, the /town message before it has already been processed.
        await loggedInClient.SendGamePacketAsync(GamePacketBuilder.BuildSay("sync"), cancellationToken);
        await WaitForCreatureSpeechAsync(loggedInClient, cancellationToken);

        (player.Location == locationBeforeCommand).Should().BeTrue();
    }

    private Location GetTempleLocation()
    {
        var world = fixture.Host.Services.Resolve<World>();

        world.TryGetTown(TownId, out var town).Should().BeTrue();

        return town.Coordinate.Location;
    }

    private static async Task<bool> WaitForLocationAsync(
        IPlayer player,
        Location expectedLocation,
        CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

        while (DateTime.UtcNow < deadline)
        {
            if (player.Location == expectedLocation)
            {
                return true;
            }

            await Task.Delay(25, cancellationToken);
        }

        return false;
    }

    private static async Task WaitForCreatureSpeechAsync(
        E2ELoggedInClient loggedInClient,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var payload = await loggedInClient.ReceivePacketAsync(cancellationToken);

            if (ProtocolFraming.ContainsOpcode(payload, (byte)GameOutgoingPacketType.CreatureSpeech))
            {
                return;
            }
        }
    }
}
