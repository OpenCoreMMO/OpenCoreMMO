using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using NeoServer.Data.Contexts;
using NeoServer.Data.Entities;
using NeoServer.Data.Repositories;
using Serilog;
using Xunit;

namespace NeoServer.Server.Tests.Data;

// Ban updates the account in a single statement, which the in-memory provider can't run, so the account is kept in
// an in-memory SQLite database instead.
public sealed class AccountRepositoryBanTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ILogger _logger = new Mock<ILogger>().Object;
    private readonly DbContextOptions<NeoContext> _options;

    public AccountRepositoryBanTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<NeoContext>().UseSqlite(_connection).Options;

        using var context = new NeoContext(_options, _logger);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public async Task Ban_banishes_the_account_without_an_end_date()
    {
        // Arrange
        var accountId = await AddAccountAsync("ban-new", banishedAt: null, banishedEndAt: null);
        var repository = new AccountRepository(_options, _logger);

        // Act
        var updatedAccounts = await repository.Ban((uint)accountId, "Test ban", 1);

        // Assert
        updatedAccounts.Should().Be(1);

        var account = await GetAccountAsync(accountId);
        account.BanishmentReason.Should().Be("Test ban");
        account.BanishedEndAt.Should().BeNull();
        account.IsBanished(DateTime.UtcNow).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public async Task Ban_drops_the_end_date_of_an_earlier_ban()
    {
        // Arrange
        var accountId = await AddAccountAsync(
            "ban-again",
            DateTime.UtcNow.AddDays(-10),
            DateTime.UtcNow.AddDays(-5));
        var repository = new AccountRepository(_options, _logger);

        // Act
        await repository.Ban((uint)accountId, "Second ban", 1);

        // Assert
        var account = await GetAccountAsync(accountId);
        account.BanishedEndAt.Should().BeNull("a leftover end date would make the new ban count as already over");
        account.IsBanished(DateTime.UtcNow).Should().BeTrue();
    }

    private async Task<int> AddAccountAsync(string accountName, DateTime? banishedAt, DateTime? banishedEndAt)
    {
        await using var context = new NeoContext(_options, _logger);

        var account = new AccountEntity
        {
            AccountName = accountName,
            EmailAddress = accountName,
            Password = "password",
            CreatedAt = DateTime.UtcNow,
            BanishedAt = banishedAt,
            BanishedEndAt = banishedEndAt
        };
        context.Accounts.Add(account);
        await context.SaveChangesAsync();

        return account.Id;
    }

    private async Task<AccountEntity> GetAccountAsync(int accountId)
    {
        await using var context = new NeoContext(_options, _logger);

        return await context.Accounts.AsNoTracking().SingleAsync(account => account.Id == accountId);
    }
}
