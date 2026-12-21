using Moq;
using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Events.Player;
using NeoServer.Domain.Creatures.Monster.Loot;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Items;
using NeoServer.Domain.Items.Factories;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Server;

namespace NeoServer.Domain.Tests.Creature.Monster;

public class MonsterLootTests
{
    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Monster_drops_a_single_unit_of_a_non_stackable_item_whatever_its_count()
    {
        var weapon = ItemTestDataBuilder.CreateWeaponItem(2);

        var loot = GenerateLootOf(new LootItem(weapon.Metadata, 5, uint.MaxValue, []));

        loot.Items.Should().ContainSingle().Which.Amount.Should().Be(1);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_drops_stackable_items_up_to_their_count()
    {
        var goldCoin = CreateGoldCoinType();

        var loot = GenerateLootOf(new LootItem(goldCoin, 250, uint.MaxValue, []));

        loot.Items.Should().ContainSingle().Which.Amount.Should().BeInRange(1, 250);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Loot_larger_than_one_stack_is_split_into_stacks_when_the_corpse_is_opened()
    {
        // Arrange
        var goldCoin = CreateGoldCoinType();
        var itemFactory = new ItemFactory(null, null, null, null, null, null, new CumulativeFactory(), null,
            ItemTypeStoreTestBuilder.Build(goldCoin), null);

        var corpse = ItemTestDataBuilder.CreateLootContainer(10,
            loot: new Loot([new LootItem(goldCoin, 250, 1, null)], []));

        var eventHandler = new PlayerOpenedContainerEventHandler(itemFactory);

        // Act
        eventHandler.Execute(null, 0, corpse);

        // Assert
        corpse.Items.Select(item => ((ICumulative)item).Amount).Should().BeEquivalentTo([100, 100, 50]);
    }

    private static Loot GenerateLootOf(LootItem lootItem)
    {
        var lootService = new LootService(new GameConfiguration { LootRate = 1 }, new Mock<IItemFactory>().Object);
        var player = PlayerTestDataBuilder.Build(stamina: GameConstants.STAMINA_THRESHOLD_MINUTES + 1);

        var monster = MonsterTestDataBuilder.Build();
        monster.ReceivedDamages.AddOrUpdateDamage(player, 100, false);
        monster.Metadata.Loot = new Loot([lootItem]);

        return lootService.GenerateLoot(monster);
    }

    private static ItemType CreateGoldCoinType()
    {
        var goldCoin = new ItemType();
        goldCoin.SetId(2148);
        goldCoin.SetName("gold coin");
        goldCoin.SetFlag(ItemFlag.Stackable);

        return goldCoin;
    }
}
