using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Creatures.Monster.Summon;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using Serilog.Core;

namespace NeoServer.Domain.Tests.Creature.Monster;

public class MonsterSummonTests
{
    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Monster_never_has_more_summons_than_its_total_limit()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var master = BuildMaster(map, maxSummons: 3,
            new MonsterSummon("Skeleton", 0, 100, 3), new MonsterSummon("Ghoul", 0, 100, 3));
        var summonService = BuildSummonService(map, "Skeleton", "Ghoul");

        // Act
        master.CreateSummon(summonService);
        master.CreateSummon(summonService);
        master.CreateSummon(summonService);

        // Assert
        master.Summons.Should().HaveCount(3);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Monster_never_has_more_summons_of_a_kind_than_that_kind_allows()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var master = BuildMaster(map, maxSummons: 5, new MonsterSummon("Skeleton", 0, 100, 1));
        var summonService = BuildSummonService(map, "Skeleton");

        // Act
        master.CreateSummon(summonService);
        master.CreateSummon(summonService);

        // Assert
        master.Summons.Should().ContainSingle();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_summons_again_after_a_summon_named_differently_from_its_summon_entry_dies()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var master = BuildMaster(map, maxSummons: 1, new MonsterSummon("skeleton", 0, 100, 1));
        var summonService = BuildSummonService(map, "Skeleton");
        master.CreateSummon(summonService);
        master.Summons[0].TakeDamage(PlayerTestDataBuilder.Build(), new CombatDamage(10_000, DamageType.Melee));

        // Act
        master.CreateSummon(summonService);

        // Assert
        master.Summons.Should().ContainSingle();
    }

    private static IMonster BuildMaster(IMap map, byte maxSummons, params MonsterSummon[] summons)
    {
        var master = MonsterTestDataBuilder.Build(map: map);
        master.SetNewLocation(new Location(105, 105, 7));
        master.Metadata.MaxSummons = maxSummons;
        master.Metadata.Summons = [.. summons];

        return master;
    }

    private static SummonService BuildSummonService(IMap map, params string[] monsterNames)
    {
        var monsterTypes = new IMonsterType[monsterNames.Length];
        for (var i = 0; i < monsterNames.Length; i++)
        {
            monsterTypes[i] = MonsterTestDataBuilder.Build(map: map, name: monsterNames[i]).Metadata;
        }

        var creatureFactory = CreatureFactoryTestBuilder.Build(map, new CreatureGameInstance(Logger.None),
            monsterTypes: monsterTypes);

        return new SummonService(creatureFactory, map, Logger.None);
    }
}
