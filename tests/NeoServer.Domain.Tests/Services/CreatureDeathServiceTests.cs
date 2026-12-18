using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Contracts.World.Tiles;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Events;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Items;
using NeoServer.Domain.Items.Factories;
using NeoServer.Domain.Services;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Server;

namespace NeoServer.Domain.Tests.Services;

public class CreatureDeathServiceTests
{
    private static readonly Location MonsterLocation = new(105, 105, 7);

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(0)] // a monster defined without a corpse
    [InlineData(9999)] // a corpse id that is not a known item
    [ThreadBlocking]
    public void Monster_leaves_the_map_when_it_dies_without_a_corpse(ushort corpseId)
    {
        // Arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var monster = PlaceMonster(map, corpseId);
        SetUpDeathHandling(map);
        var wasOnTheMap = TileOf(map).HasCreature(monster);

        // Act
        Kill(monster);

        // Assert
        monster.IsDead.Should().BeTrue();
        wasOnTheMap.Should().BeTrue();
        TileOf(map).HasCreature(monster).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_that_dies_without_a_corpse_leaves_no_corpse_on_its_tile()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var monster = PlaceMonster(map, corpseId: 0);
        SetUpDeathHandling(map);

        // Act
        Kill(monster);

        // Assert
        monster.Corpse.Should().BeNull();
        TileOf(map).AllItems.Should().NotContain(item => item is IContainer);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Monster_is_replaced_by_its_corpse_when_it_dies()
    {
        // Arrange
        const ushort corpseId = 5999;
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var monster = PlaceMonster(map, corpseId);
        SetUpDeathHandling(map, CreateCorpseItemType(corpseId));

        // Act
        Kill(monster);

        // Assert
        TileOf(map).HasCreature(monster).Should().BeFalse();
        TileOf(map).AllItems.Should().Contain(item => item.ServerId == corpseId);
    }

    private static IMonster PlaceMonster(IMap map, ushort corpseId)
    {
        var monster = MonsterTestDataBuilder.Build(map: map, corpseId: corpseId);
        monster.SetNewLocation(MonsterLocation);
        map.PlaceCreature(monster);
        return monster;
    }

    private static IDynamicTile TileOf(IMap map)
    {
        return (IDynamicTile)map[MonsterLocation];
    }

    private static void Kill(IMonster monster)
    {
        monster.TakeDamage(PlayerTestDataBuilder.Build(), new CombatDamage(10_000, DamageType.Melee));
    }

    /// <summary>
    ///     Handles a death the way the server does: the creature death event reaches the creature death service.
    /// </summary>
    private static void SetUpDeathHandling(IMap map, params IItemType[] corpseItemTypes)
    {
        var creatureDeathService = new CreatureDeathService(ItemFactoryTestBuilder.Build(corpseItemTypes), map,
            new BloodPoolService(CreateLiquidPoolFactory()));

        EventAggregatorTestHelper.SetupEventAggregator<CreatureDeathEvent>(@event =>
            creatureDeathService.Handle(@event.DeadCreature, @event.Attacker, []));
    }

    private static LiquidPoolFactory CreateLiquidPoolFactory()
    {
        var poolItemType = new ItemType();
        poolItemType.SetId(2016);
        poolItemType.SetClientId(2016);
        poolItemType.SetGroup((byte)ItemGroup.Splash);

        return new LiquidPoolFactory(ItemTypeStoreTestBuilder.Build(poolItemType));
    }

    private static ItemType CreateCorpseItemType(ushort corpseId)
    {
        var corpseItemType = new ItemType();
        corpseItemType.SetId(corpseId);
        corpseItemType.SetClientId(corpseId);
        corpseItemType.SetName("dead monster");
        corpseItemType.Attributes.SetAttribute(ItemTypeAttribute.Capacity, (byte)10);

        return corpseItemType;
    }
}
