using System;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using NeoServer.Data.Contexts;
using NeoServer.Data.Entities;
using NeoServer.Data.Repositories;
using Serilog;
using Xunit;

namespace NeoServer.Server.Tests.Data;

public class IpBansRepositoryTests
{
    [Fact]
    [Trait("Category", "EdgeCase")]
    public async Task Ip_ban_lookup_reports_the_ban_that_lasts_longest_when_the_address_has_more_than_one()
    {
        // Arrange
        var logger = new Mock<ILogger>().Object;
        var options = new DbContextOptionsBuilder<NeoContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using (var context = new NeoContext(options, logger))
        {
            context.IpBans.AddRange(
                CreateIpBan("10.0.0.1", "Renewed ban", DateTime.UtcNow.AddDays(30)),
                CreateIpBan("10.0.0.1", "First ban", DateTime.UtcNow.AddDays(1)),
                CreateIpBan("10.0.0.2", "Other address", DateTime.UtcNow.AddDays(90)));
            await context.SaveChangesAsync();
        }

        var repository = new IpBansRepository(options, logger);

        // Act
        var ipBan = await repository.ExistBan("10.0.0.1");

        // Assert
        ipBan.Should().NotBeNull();
        ipBan.Reason.Should().Be("Renewed ban");
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public async Task Ip_ban_lookup_finds_nothing_when_the_ban_of_the_address_has_expired()
    {
        // Arrange
        var logger = new Mock<ILogger>().Object;
        var options = new DbContextOptionsBuilder<NeoContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using (var context = new NeoContext(options, logger))
        {
            context.IpBans.Add(CreateIpBan("10.0.0.1", "Old ban", DateTime.UtcNow.AddDays(-2)));
            await context.SaveChangesAsync();
        }

        var repository = new IpBansRepository(options, logger);

        // Act
        var ipBan = await repository.ExistBan("10.0.0.1");

        // Assert
        ipBan.Should().BeNull();
    }

    private static IpBanEntity CreateIpBan(string ip, string reason, DateTime expiresAt)
    {
        return new IpBanEntity
        {
            Ip = ip,
            Reason = reason,
            BannedAt = DateTime.UtcNow.AddDays(-10),
            ExpiresAt = expiresAt,
            BannedBy = 1
        };
    }
}
