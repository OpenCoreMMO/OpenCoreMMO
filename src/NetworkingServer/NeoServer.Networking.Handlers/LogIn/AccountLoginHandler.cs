using System;
using System.Threading.Tasks;
using NeoServer.Data.Interfaces;
using NeoServer.Networking.Handlers.ClientVersion;
using NeoServer.Networking.Packets.Incoming;
using NeoServer.Networking.Packets.Outgoing.Login;
using NeoServer.Server.Commands.Player;
using NeoServer.Server.Common.Contracts.Network;
using NeoServer.Server.Configurations;
using Serilog;

namespace NeoServer.Networking.Handlers.LogIn;

public class AccountLoginHandler(
    IAccountRepository accountRepository,
    LoginRestrictionService loginRestrictionService,
    ServerConfiguration serverConfiguration,
    ClientProtocolVersion clientProtocolVersion,
    ILogger logger) : PacketHandler
{
    public override async void HandleMessage(IReadOnlyNetworkMessage message, IConnection connection)
    {
        // Nothing catches an exception that leaves an async void method, so it would take the whole server down.
        try
        {
            await HandleAccountLogin(message, connection);
        }
        catch (Exception exception)
        {
            logger.Error(exception, "Error processing account login request from {Ip}", connection.Ip);
            connection.Close();
        }
    }

    private async Task HandleAccountLogin(IReadOnlyNetworkMessage message, IConnection connection)
    {
        var account = new AccountLoginPacket(message);
        connection.SetXtea(account.Xtea);

        if (!clientProtocolVersion.IsSupported(account.ProtocolVersion))
        {
            connection.Disconnect($"Client protocol version {account.ProtocolVersion} is not supported.");
            return;
        }

        if (account == null)
        {
            //todo: use option
            connection.Disconnect("Invalid account.");
            return;
        }

        if (!account.IsValid())
        {
            connection.Disconnect("Invalid account name or password."); //todo: use gameserverdisconnect
            return;
        }

        var restrictionMessage = await loginRestrictionService.GetRestrictionMessage(connection.Ip);
        if (restrictionMessage is not null)
        {
            connection.Disconnect(restrictionMessage);
            return;
        }

        var foundedAccount = await accountRepository.GetAccount(account.Account, account.Password);

        if (foundedAccount == null)
        {
            connection.Disconnect("Account name or password is not correct.");
            return;
        }

        if (foundedAccount.IsBanished(DateTime.UtcNow))
        {
            var untilMessage = foundedAccount.BanishedEndAt.HasValue
                ? $" until {foundedAccount.BanishedEndAt!.Value:MM/dd/yyyy}."
                : ".";

            connection.Disconnect(
                $"Your account has been banished{untilMessage}\nReason: {foundedAccount.BanishmentReason}");
            return;
        }

        connection.Send(new CharacterListPacket(foundedAccount, serverConfiguration.ServerName,
            serverConfiguration.ServerIp, (ushort)serverConfiguration.ServerGamePort));
    }
}
