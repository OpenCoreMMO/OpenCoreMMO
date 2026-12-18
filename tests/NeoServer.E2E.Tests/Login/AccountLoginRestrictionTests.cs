using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NeoServer.Data.Contexts;
using NeoServer.Data.Entities;
using NeoServer.E2E.Tests.Client.Protocol;
using NeoServer.E2E.Tests.Harness;
using NeoServer.Server.Common.Contracts;
using NeoServer.Server.Common.Enums;

namespace NeoServer.E2E.Tests.Login;

[Collection(E2ECollection.NAME)]
[Trait("Category", "E2E")]
public sealed class AccountLoginRestrictionTests(E2ECollectionFixture fixture)
{
    private const byte CharacterListOpcode = 0x64;
    private const byte LoginFailureOpcode = 0x0A;
    private const string AccountPassword = "restricted";

    [SkipOnGitHubActionsFact]
    public async Task Login_server_refuses_an_account_banished_without_an_end_date()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var account = await CreateAccountAsync(
            "e2e-banished-forever",
            DateTime.UtcNow.AddDays(-1),
            banishedEndAt: null);

        var answer = await E2ELoginHelper.RequestCharacterListAsync(
            fixture.Host,
            account,
            AccountPassword,
            timeout.Token);

        ProtocolFraming.ReadOpcode(answer).Should().Be(LoginFailureOpcode);
        ProtocolFraming.ContainsText(answer, "Your account has been banished.\nReason: E2E ban").Should().BeTrue();
    }

    [SkipOnGitHubActionsFact]
    public async Task Login_server_refuses_an_account_until_the_end_date_of_its_ban()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var banishedEndAt = DateTime.UtcNow.AddDays(1);
        var account = await CreateAccountAsync(
            "e2e-banished-until",
            DateTime.UtcNow.AddDays(-1),
            banishedEndAt);

        var answer = await E2ELoginHelper.RequestCharacterListAsync(
            fixture.Host,
            account,
            AccountPassword,
            timeout.Token);

        ProtocolFraming.ReadOpcode(answer).Should().Be(LoginFailureOpcode);
        ProtocolFraming.ContainsText(
            answer,
            $"Your account has been banished until {banishedEndAt:MM/dd/yyyy}.\nReason: E2E ban").Should().BeTrue();
    }

    [SkipOnGitHubActionsFact]
    public async Task Login_server_sends_the_character_list_once_the_ban_of_the_account_has_ended()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var account = await CreateAccountAsync(
            "e2e-ban-ended",
            DateTime.UtcNow.AddDays(-2),
            DateTime.UtcNow.AddDays(-1));

        var answer = await E2ELoginHelper.RequestCharacterListAsync(
            fixture.Host,
            account,
            AccountPassword,
            timeout.Token);

        ProtocolFraming.ReadOpcode(answer).Should().Be(CharacterListOpcode);
    }

    [SkipOnGitHubActionsFact]
    public async Task Login_server_refuses_a_banished_ip_address()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var context = fixture.Host.Services.GetRequiredService<NeoContext>();

        var ipBan = new IpBanEntity
        {
            Ip = "127.0.0.1",
            Reason = "E2E ban",
            BannedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(1),
            BannedBy = 1
        };
        context.IpBans.Add(ipBan);
        await context.SaveChangesAsync();

        try
        {
            // The credentials are valid, so only the banished address can turn the login down
            var answer = await E2ELoginHelper.RequestCharacterListAsync(
                fixture.Host,
                LoginTestCredentials.Account,
                LoginTestCredentials.Password,
                timeout.Token);

            ProtocolFraming.ReadOpcode(answer).Should().Be(LoginFailureOpcode);
            ProtocolFraming.ContainsText(answer, "Your IP address 127.0.0.1 has been banished until ").Should()
                .BeTrue();
            ProtocolFraming.ContainsText(answer, "Reason: E2E ban").Should().BeTrue();
        }
        finally
        {
            // Every other test logs in from this address
            context.IpBans.Remove(ipBan);
            await context.SaveChangesAsync();
        }
    }

    [SkipOnGitHubActionsFact]
    public async Task Login_server_refuses_the_login_while_the_server_is_closed()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var game = fixture.Host.Services.GetRequiredService<IGameServer>();

        SetGameState(game, GameState.Closed);

        try
        {
            // The credentials are valid, so only the state of the server can turn the login down
            var answer = await E2ELoginHelper.RequestCharacterListAsync(
                fixture.Host,
                LoginTestCredentials.Account,
                LoginTestCredentials.Password,
                timeout.Token);

            ProtocolFraming.ReadOpcode(answer).Should().Be(LoginFailureOpcode);
            ProtocolFraming.ContainsText(answer, "Server is currently closed. Please try again later.").Should()
                .BeTrue();
        }
        finally
        {
            SetGameState(game, GameState.Opened);
        }
    }

    private async Task<string> CreateAccountAsync(string accountName, DateTime banishedAt, DateTime? banishedEndAt)
    {
        var context = fixture.Host.Services.GetRequiredService<NeoContext>();

        context.Accounts.Add(new AccountEntity
        {
            AccountName = accountName,
            EmailAddress = accountName,
            Password = AccountPassword,
            CreatedAt = DateTime.UtcNow,
            BanishedAt = banishedAt,
            BanishedEndAt = banishedEndAt,
            BanishmentReason = "E2E ban"
        });
        await context.SaveChangesAsync();

        return accountName;
    }

    // The state can only be changed through Open and Close, and Open marks every player offline.
    private static void SetGameState(IGameServer game, GameState state)
    {
        game.GetType().GetProperty(nameof(IGameServer.State))!.SetValue(game, state);
    }
}
