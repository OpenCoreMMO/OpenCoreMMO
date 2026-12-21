using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Common.Services;
using NeoServer.Domain.Common.Texts;
using NeoServer.Domain.Creatures.Events.Player;
using NeoServer.Domain.Creatures.Player;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.World.Models.Tiles;

namespace NeoServer.Domain.Tests.Creature.Players;

public class PlayerLookAtTests
{
    [Fact]
    [ThreadBlocking]
    [Trait("Category", "HappyPath")]
    public void Player_sees_the_ground_when_looking_at_a_ghost_game_master()
    {
        // Arrange
        var tile = BuildTile();
        var sut = PlayerTestDataBuilder.Build();
        var gameMaster = BuildGameMaster();
        tile.AddCreature(gameMaster);
        gameMaster.TurnInvisible();
        var lookedAt = RecordLookedAtEvents();

        // Act
        sut.LookAt(tile);

        // Assert
        lookedAt.Should().ContainSingle().Which.Thing.Should().BeSameAs(tile.Ground);
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "HappyPath")]
    public void Player_sees_the_item_under_an_invisible_monster()
    {
        // Arrange
        var tile = BuildTile();
        var item = ItemTestDataBuilder.CreateRegularItem(100);
        tile.AddItem(item);

        var sut = PlayerTestDataBuilder.Build();
        var monster = MonsterTestDataBuilder.Build();
        tile.AddCreature(monster);
        monster.TurnInvisible();
        var lookedAt = RecordLookedAtEvents();

        // Act
        sut.LookAt(tile);

        // Assert
        lookedAt.Should().ContainSingle().Which.Thing.Should().BeSameAs(item);
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "EdgeCase")]
    public void Player_sees_the_visible_creature_under_a_ghost_game_master()
    {
        // Arrange
        var tile = BuildTile();
        var sut = PlayerTestDataBuilder.Build();
        var monster = MonsterTestDataBuilder.Build();
        var gameMaster = BuildGameMaster();
        tile.AddCreature(monster);
        tile.AddCreature(gameMaster, forced: true);
        gameMaster.TurnInvisible();
        var lookedAt = RecordLookedAtEvents();

        // Act
        sut.LookAt(tile);

        // Assert
        lookedAt.Should().ContainSingle().Which.Thing.Should().BeSameAs(monster);
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "EdgeCase")]
    public void Player_sees_the_last_creature_to_enter_the_tile()
    {
        // Arrange
        var tile = BuildTile();
        var sut = PlayerTestDataBuilder.Build();
        var firstMonster = MonsterTestDataBuilder.Build();
        var lastMonster = MonsterTestDataBuilder.Build();
        tile.AddCreature(firstMonster);
        tile.AddCreature(lastMonster, forced: true);
        var lookedAt = RecordLookedAtEvents();

        // Act
        sut.LookAt(tile);

        // Assert
        lookedAt.Should().ContainSingle().Which.Thing.Should().BeSameAs(lastMonster);
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "HappyPath")]
    public void Game_master_sees_an_invisible_monster()
    {
        // Arrange
        var tile = BuildTile();
        var sut = BuildGameMaster();
        var monster = MonsterTestDataBuilder.Build();
        tile.AddCreature(monster);
        monster.TurnInvisible();
        var lookedAt = RecordLookedAtEvents();

        // Act
        sut.LookAt(tile);

        // Assert
        lookedAt.Should().ContainSingle().Which.Thing.Should().BeSameAs(monster);
    }

    [Fact]
    [ThreadBlocking]
    [Trait("Category", "EdgeCase")]
    public void Player_is_told_there_is_nothing_interesting_when_the_tile_has_nothing_visible()
    {
        // Arrange
        var tile = new DynamicTile(new Coordinate(101, 100, 7), TileFlag.None, ground: null, topItems: [],
            items: []);
        var sut = PlayerTestDataBuilder.Build(id: 10);
        var monster = MonsterTestDataBuilder.Build();
        tile.AddCreature(monster, forced: true);
        monster.TurnInvisible();
        var lookedAt = RecordLookedAtEvents();

        var messages = new List<string>();
        OperationFailService.OnOperationFailed += RecordMessage;

        // Act
        sut.LookAt(tile);
        OperationFailService.OnOperationFailed -= RecordMessage;

        // Assert
        messages.Should().ContainSingle().Which.Should().Be(TextConstants.THERE_IS_NOTHING_INTERESTING);
        lookedAt.Should().BeEmpty();
        return;

        void RecordMessage(uint playerId, string message, EffectT effect)
        {
            if (playerId != sut.CreatureId) return;

            messages.Add(message);
        }
    }

    private static DynamicTile BuildTile()
    {
        var map = MapTestDataBuilder.Build(100, 101, 100, 100, 7, 7);
        return (DynamicTile)map[101, 100, 7];
    }

    private static IPlayer BuildGameMaster()
    {
        var group = new Group { Id = 4, Name = "gamemaster", Access = true };
        group.EnableFlag(PlayerFlag.CanSenseInvisibility);

        var groupStore = new GroupStore();
        groupStore.AddOrUpdate(group.Id, group);

        return PlayerTestDataBuilder.Build(id: 2, name: "GOD", groupId: group.Id, groupStore: groupStore);
    }

    private static List<PlayerLookedAtEvent> RecordLookedAtEvents()
    {
        var events = new List<PlayerLookedAtEvent>();
        EventAggregatorTestHelper.SetupEventAggregator<PlayerLookedAtEvent>(events.Add);

        return events;
    }
}
