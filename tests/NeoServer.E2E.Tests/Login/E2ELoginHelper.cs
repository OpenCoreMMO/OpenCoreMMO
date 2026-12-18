using FluentAssertions;
using NeoServer.E2E.Tests.Client;
using NeoServer.E2E.Tests.Client.Protocol;
using NeoServer.E2E.Tests.Harness;
using NeoServer.Networking.Packets.Outgoing;

namespace NeoServer.E2E.Tests.Login;

internal static class E2ELoginHelper
{
    public static Task<E2ELoggedInClient> LoginAsync(
        E2EServerHost host,
        CancellationToken cancellationToken = default)
    {
        return LoginAsync(host, LoginTestCredentials.CharacterName, cancellationToken);
    }

    /// <summary>
    ///     Sends an account login to the login server and returns its answer: the character list, or the message the
    ///     server disconnects the connection with.
    /// </summary>
    public static async Task<byte[]> RequestCharacterListAsync(
        E2EServerHost host,
        string account,
        string password,
        CancellationToken cancellationToken = default)
    {
        await using var loginClient = new ProtocolTestClient("127.0.0.1", host.LoginPort);
        await loginClient.ConnectAsync(cancellationToken);

        var (accountLoginPacket, loginXteaKey) = LoginPacketBuilder.BuildAccountLogin(account, password);

        await loginClient.SendAsync(accountLoginPacket, cancellationToken);
        loginClient.SetXteaKey(loginXteaKey);

        return await loginClient.ReceiveEncryptedPacketAsync(
            decryptAtIndexSix: false,
            cancellationToken);
    }

    public static async Task<E2ELoggedInClient> LoginAsync(
        E2EServerHost host,
        string characterName,
        CancellationToken cancellationToken = default)
    {
        var characterListPayload = await RequestCharacterListAsync(
            host,
            LoginTestCredentials.Account,
            LoginTestCredentials.Password,
            cancellationToken);

        ProtocolFraming.ReadOpcode(characterListPayload).Should().Be(0x64);

        var characterNames = ProtocolFraming.ParseCharacterNames(characterListPayload);
        characterNames.Should().Contain(characterName);

        var gameClient = new ProtocolTestClient("127.0.0.1", host.GamePort);
        await gameClient.ConnectAsync(cancellationToken);

        var challengePacket = await gameClient.ReceiveLengthPrefixedPacketAsync(cancellationToken);
        var (challengeTimeStamp, challengeNumber) = ProtocolFraming.ParseChallengePacket(challengePacket);

        var (gameLoginPacket, gameXteaKey) = LoginPacketBuilder.BuildGameLogin(
            LoginTestCredentials.Account,
            LoginTestCredentials.Password,
            characterName,
            challengeTimeStamp,
            challengeNumber);

        await gameClient.SendAsync(gameLoginPacket, cancellationToken);
        gameClient.SetXteaKey(gameXteaKey);

        var enterGamePayload = await gameClient.ReceiveEncryptedPacketAsync(
            decryptAtIndexSix: false,
            cancellationToken);

        ProtocolFraming.ContainsOpcode(enterGamePayload, (byte)GameOutgoingPacketType.SelfAppear).Should().BeTrue();
        ProtocolFraming.ContainsOpcode(enterGamePayload, (byte)GameOutgoingPacketType.MapDescription).Should().BeTrue();

        var loggedInClient = new E2ELoggedInClient(gameClient, gameXteaKey);
        await loggedInClient.DrainPacketsAsync(TimeSpan.FromSeconds(2), cancellationToken);

        return loggedInClient;
    }
}
