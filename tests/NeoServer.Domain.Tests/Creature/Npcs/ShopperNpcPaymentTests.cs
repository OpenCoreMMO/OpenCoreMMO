using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Items.Types;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Npcs;
using NeoServer.Domain.Creatures.Npcs.Shop;
using NeoServer.Domain.Creatures.Player.Inventory;
using NeoServer.Domain.Items;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Server;
using NeoServer.Domain.World.Models.Spawns;
using NeoServer.Domain.World.Services;
using PathFinder = NeoServer.Domain.World.Map.PathFinder;

namespace NeoServer.Domain.Tests.Creature.Npcs;

public class ShopperNpcPaymentTests
{
    private const ushort GoldCoinId = 2148;
    private const ushort PlatinumCoinId = 2152;

    [Fact]
    [Trait("Category", "Integration")]
    public void Player_receives_the_full_price_when_an_npc_pays_for_a_sale()
    {
        // Arrange
        var goldCoin = CreateCoinType(GoldCoinId, worth: 1);
        var platinumCoin = CreateCoinType(PlatinumCoinId, worth: 100);

        var coinTypeStore = new CoinTypeStore();
        coinTypeStore.AddOrUpdate(GoldCoinId, goldCoin);
        coinTypeStore.AddOrUpdate(PlatinumCoinId, platinumCoin);

        var npc = CreateShopperNpc(ItemFactoryTestBuilder.Build(goldCoin, platinumCoin), coinTypeStore);

        var backpack = ItemTestDataBuilder.CreateBackpack();
        var player = PlayerTestDataBuilder.Build(inventoryMap: new Dictionary<Slot, (IItem Item, ushort Id)>
        {
            [Slot.Backpack] = (backpack, backpack.Metadata.ServerId)
        });

        // Act
        npc.Pay(player, 250);

        // Assert
        backpack.Items.Select(coin => (coin.ServerId, coin.Amount)).Should()
            .BeEquivalentTo([(PlatinumCoinId, (byte)2), (GoldCoinId, (byte)50)]);
    }

    private static ShopperNpc CreateShopperNpc(IItemFactory itemFactory, CoinTypeStore coinTypeStore)
    {
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var mapTool = new MapTool(map, new PathFinder(map));
        var spawnPoint = new SpawnPoint(new Location(105, 105, 7), 60);
        var npcType = new NpcType { Name = "Eryn", MaxHealth = 100, Speed = 100 };

        return new ShopperNpc(npcType, mapTool, spawnPoint)
        {
            CreateNewItem = itemFactory.Create,
            CoinTypeMapFunc = () => coinTypeStore.Map
        };
    }

    private static IItemType CreateCoinType(ushort id, uint worth)
    {
        var itemType = new ItemType();
        itemType.SetId(id);
        itemType.SetClientId(id);
        itemType.SetName("coin");
        itemType.SetFlag(ItemFlag.Stackable);
        itemType.SetFlag(ItemFlag.Pickupable);
        itemType.SetFlag(ItemFlag.Movable);
        itemType.Attributes.SetAttribute(ItemTypeAttribute.Worth, worth);
        return itemType;
    }
}
