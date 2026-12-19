using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using NeoServer.Data.Contexts;
using NeoServer.Data.Entities;
using NeoServer.Data.Repositories.Player;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Creatures.Player;
using NeoServer.Domain.Tests.Helpers.Player;
using Serilog;
using Xunit;

namespace NeoServer.Server.Tests.Data;

// The player is kept in an in-memory SQLite database, like the accounts of the ban tests.
public sealed class PlayerRepositoryExperienceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ILogger _logger = new Mock<ILogger>().Object;
    private readonly DbContextOptions<NeoContext> _options;

    public PlayerRepositoryExperienceTests()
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

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(1_000_000L)]
    [InlineData(4_294_967_295L)]
    [InlineData(6_442_450_942L)]
    [InlineData(8_589_934_590L)]
    public async Task SavePlayer_stores_the_whole_experience_of_the_player_even_when_it_is_more_than_a_uint_can_hold(
        long experience)
    {
        // Arrange
        var playerId = await AddPlayerAsync();
        var player = CreatePlayerWithExperience((uint)playerId, experience);
        var repository = new PlayerRepository(_options, _logger);

        // Act
        await repository.SavePlayer(player);

        // Assert: the stored experience is the one the level of the player was worked out from.
        var savedPlayer = await GetPlayerAsync(playerId);
        savedPlayer.Experience.Should().Be(experience);
        savedPlayer.Level.Should().Be(player.Level);
    }

    private static IPlayer CreatePlayerWithExperience(uint id, double experience)
    {
        ushort level = 1;
        while (Skill.CalculateExpByLevel(level + 1) <= experience)
        {
            level++;
        }

        return PlayerTestDataBuilder.Build(
            id,
            inventoryMap: new(),
            skills: new Dictionary<SkillType, Skill>
            {
                { SkillType.Level, new Skill(SkillType.Level, level, experience) }
            });
    }

    private async Task<int> AddPlayerAsync()
    {
        await using var context = new NeoContext(_options, _logger);

        var world = new WorldEntity { Name = "Test", Ip = "127.0.0.1", CreatedAt = DateTime.UtcNow };
        var account = new AccountEntity
        {
            AccountName = "experience",
            EmailAddress = "experience",
            Password = "password",
            CreatedAt = DateTime.UtcNow
        };
        var player = new PlayerEntity { Name = "Experience", Account = account, World = world };

        context.Players.Add(player);
        await context.SaveChangesAsync();

        return player.Id;
    }

    private async Task<PlayerEntity> GetPlayerAsync(int playerId)
    {
        await using var context = new NeoContext(_options, _logger);

        return await context.Players.AsNoTracking().SingleAsync(player => player.Id == playerId);
    }
}
