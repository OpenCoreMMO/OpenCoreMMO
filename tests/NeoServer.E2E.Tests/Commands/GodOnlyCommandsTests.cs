using FluentAssertions;
using FluentAssertions.Execution;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.E2E.Tests.Client.Protocol;
using NeoServer.E2E.Tests.Harness;
using NeoServer.E2E.Tests.Login;

namespace NeoServer.E2E.Tests.Commands;

[Collection(E2ECollection.NAME)]
[Trait("Category", "E2E")]
public sealed class GodOnlyCommandsTests(E2ECollectionFixture fixture)
{
    private const string SyncMessage = "e2e-sync";

    // Each command gets an argument it cannot act on, so nothing is created, teleported or reloaded when it
    // is allowed to run. It answers with a message instead, which is how the tests tell that it ran.
    private static readonly GodOnlyCommand[] Commands =
    [
        new("/town zzz", "Town not found."),
        new("/m zzz", "There is not enough room."),
        new("/n zzz", "There is not enough room."),
        new("/s zzz", "There is not enough room."),
        new("/owner", "You are not inside a house."),
        new("/reload zzz", "Reload type not found."),

        // Has no message for an item that does not exist, so it is given a real one and the tests look for
        // the magic effect it plays on the player.
        new("/i 2120", null)
    ];

    [SkipOnGitHubActionsFact]
    public async Task God_gets_an_answer_from_every_god_only_command()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var cancellationToken = timeout.Token;

        await using var loggedInClient = await E2ELoginHelper.LoginAsync(
            fixture.Host,
            LoginTestCredentials.GodCharacterName,
            cancellationToken);

        var player = fixture.Host.GetOnlinePlayer(LoginTestCredentials.GodCharacterName);

        using var assertionScope = new AssertionScope();

        foreach (var command in Commands)
        {
            var answered = await AnswersAsync(loggedInClient, player.Location, command, cancellationToken);

            answered.Should().BeTrue($"{command.Text} should be answered when a GOD says it");
        }
    }

    [SkipOnGitHubActionsFact]
    public async Task Gamemaster_gets_no_answer_from_god_only_commands()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var cancellationToken = timeout.Token;

        await using var loggedInClient = await E2ELoginHelper.LoginAsync(
            fixture.Host,
            LoginTestCredentials.GamemasterCharacterName,
            cancellationToken);

        var player = fixture.Host.GetOnlinePlayer(LoginTestCredentials.GamemasterCharacterName);

        using var assertionScope = new AssertionScope();

        foreach (var command in Commands)
        {
            var answered = await AnswersAsync(loggedInClient, player.Location, command, cancellationToken);

            answered.Should().BeFalse($"{command.Text} should be ignored when a gamemaster says it");
        }
    }

    private static async Task<bool> AnswersAsync(
        E2ELoggedInClient loggedInClient,
        Location playerLocation,
        GodOnlyCommand command,
        CancellationToken cancellationToken)
    {
        await loggedInClient.SendGamePacketAsync(GamePacketBuilder.BuildSay(command.Text), cancellationToken);

        // The server handles the messages of one connection in order, so once the sync message is echoed
        // back, the command before it has already been processed and answered.
        await loggedInClient.SendGamePacketAsync(GamePacketBuilder.BuildSay(SyncMessage), cancellationToken);

        var answered = false;

        while (true)
        {
            var payload = await loggedInClient.ReceivePacketAsync(cancellationToken);

            answered |= command.IsAnsweredBy(payload, playerLocation);

            if (ProtocolFraming.ContainsText(payload, SyncMessage))
            {
                return answered;
            }
        }
    }

    private sealed record GodOnlyCommand(string Text, string AnswerMessage)
    {
        public bool IsAnsweredBy(byte[] payload, Location playerLocation)
        {
            if (AnswerMessage is null)
            {
                return ProtocolFraming.ContainsMagicEffectAt(payload, playerLocation);
            }

            return ProtocolFraming.ContainsText(payload, AnswerMessage);
        }
    }
}
