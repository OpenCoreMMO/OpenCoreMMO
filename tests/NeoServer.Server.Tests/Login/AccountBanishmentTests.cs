using System;
using FluentAssertions;
using NeoServer.Data.Entities;
using Xunit;

namespace NeoServer.Server.Tests.Login;

public class AccountBanishmentTests
{
    private static readonly DateTime Now = new(2026, 12, 18, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Account_is_not_banished_when_it_has_never_been_banned()
    {
        // Arrange
        var account = new AccountEntity();

        // Act
        var isBanished = account.IsBanished(Now);

        // Assert
        isBanished.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Account_stays_banished_when_the_ban_has_no_end_date()
    {
        // Arrange
        var account = new AccountEntity { BanishedAt = Now.AddYears(-5) };

        // Act
        var isBanished = account.IsBanished(Now);

        // Assert
        isBanished.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Account_is_banished_when_the_end_date_of_the_ban_has_not_come_yet()
    {
        // Arrange
        var account = new AccountEntity { BanishedAt = Now.AddDays(-1), BanishedEndAt = Now.AddDays(1) };

        // Act
        var isBanished = account.IsBanished(Now);

        // Assert
        isBanished.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public void Account_is_no_longer_banished_when_the_end_date_of_the_ban_has_passed()
    {
        // Arrange
        var account = new AccountEntity { BanishedAt = Now.AddDays(-2), BanishedEndAt = Now.AddSeconds(-1) };

        // Act
        var isBanished = account.IsBanished(Now);

        // Assert
        isBanished.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Account_is_no_longer_banished_at_the_moment_the_ban_ends()
    {
        // Arrange
        var account = new AccountEntity { BanishedAt = Now.AddDays(-2), BanishedEndAt = Now };

        // Act
        var isBanished = account.IsBanished(Now);

        // Assert
        isBanished.Should().BeFalse();
    }
}
