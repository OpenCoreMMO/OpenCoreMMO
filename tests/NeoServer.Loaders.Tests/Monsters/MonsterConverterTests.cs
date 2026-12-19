using System.Text.Json;
using FluentAssertions;
using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Spells;
using NeoServer.Loaders.Helpers;
using NeoServer.Loaders.Monsters;
using NeoServer.Loaders.Monsters.Converters;
using Serilog.Core;
using Xunit;

namespace NeoServer.Loaders.Tests.Monsters;

public class MonsterConverterTests
{
    [Theory]
    [Trait("Category", "HappyPath")]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Monster_ignores_the_spawn_block_only_when_its_file_turns_the_flag_on(ushort flagValue,
        bool ignoresSpawnBlock)
    {
        // Arrange
        var monsterData = JsonSerializer.Deserialize<MonsterData>(RatFileWithFlag("ignorespawnblock", flagValue),
            JsonSettings.Options);
        var converter = CreateConverter();

        // Act
        var monsterType = converter.Convert(monsterData);

        // Assert
        monsterType.HasFlag(CreatureFlagAttribute.IgnoreSpawnBlock).Should().Be(ignoresSpawnBlock);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_keeps_the_base_experience_from_its_file_because_rates_apply_when_players_earn_it()
    {
        // Arrange
        var monsterData = JsonSerializer.Deserialize<MonsterData>(RatFileWithFlag("hostile", 1), JsonSettings.Options);
        var converter = CreateConverter();

        // Act
        var monsterType = converter.Convert(monsterData);

        // Assert
        monsterType.Experience.Should().Be(5);
    }

    private static MonsterConverter CreateConverter()
    {
        return new MonsterConverter(new MonsterAttackConverter(new SpellListManager()), new ItemTypeStore(),
            new MonsterTypeStore(), new MonsterDefenseConverter(Logger.None));
    }

    private static string RatFileWithFlag(string flag, ushort value)
    {
        return $$"""
                 {
                   "name": "Rat",
                   "race": "blood",
                   "experience": 5,
                   "speed": 134,
                   "health": { "now": 20, "max": 20 },
                   "look": { "type": 21, "corpse": 5964 },
                   "targetChange": { "interval": 2000, "chance": 0 },
                   "flags": { "{{flag}}": {{value}} },
                   "attacks": [ { "name": "melee", "interval": "2000", "skill": "10", "attack": "10" } ],
                   "defense": { "armor": 1, "defense": 2 }
                 }
                 """;
    }
}
