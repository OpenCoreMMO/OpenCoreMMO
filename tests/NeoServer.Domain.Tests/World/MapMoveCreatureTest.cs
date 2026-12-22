using Moq;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Domain.Common.Contracts.World.Tiles;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Events;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Items;
using NeoServer.Domain.Items.Items;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.World.Events;
using NeoServer.Domain.World.Map;
using NeoServer.Domain.World.Models.Tiles;

namespace NeoServer.Domain.Tests.World;

public class MapMoveCreatureTest
{
    [Fact]
    public void TryMoveCreature_Should_Move_Creature()
    {
        var sut = MapTestDataBuilder.Build(1, 101, 1, 101, 6, 9);
        var player = PlayerTestDataBuilder.Build(map: sut);
        player.SetNewLocation(new Location(50, 50, 7));
        sut.PlaceCreature(player);

        var staticToDynamicTileServiceMock = new Mock<IStaticToDynamicTileService>();

        var creatureMovementService =
            new CreatureMovementService(sut, new CylinderOperation(sut), new CreatureMovementValidation(sut),
                staticToDynamicTileServiceMock.Object);

        var result = creatureMovementService.MoveCreature(player, new Location(51, 50, 7));

        Assert.True(result);
        Assert.Equal(new Location(51, 50, 7), player.Location);
    }

    [Fact]
    public void TryMoveCreature_When_Teleport_Should_Move_Creature()
    {
        var sut = MapTestDataBuilder.Build(1, 101, 1, 101, 6, 9);
        var player = PlayerTestDataBuilder.Build(map: sut);

        player.SetNewLocation(new Location(50, 50, 7));
        sut.PlaceCreature(player);

        var staticToDynamicTileServiceMock = new Mock<IStaticToDynamicTileService>();

        var creatureMovementService =
            new CreatureMovementService(sut, new CylinderOperation(sut), new CreatureMovementValidation(sut),
                staticToDynamicTileServiceMock.Object);

        var result = creatureMovementService.MoveCreature(player, new Location(53, 50, 7));

        Assert.True(result);
        Assert.Equal(new Location(53, 50, 7), player.Location);
    }

    [ThreadBlocking]
    [Fact]
    public void Player_dont_teleport_when_tile_has_teleport_without_destination()
    {
        //arrange

        var sut = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 7);
        var pathFinder = new PathFinder(sut);

        var player = PlayerTestDataBuilder.Build(map: sut, pathFinder: pathFinder);

        player.SetCurrentTile((IDynamicTile)sut[100, 100, 7]);
        sut.PlaceCreature(player);

        var teleportLocation = new Location(101, 100, 7);

        var teleportAttrs = new Dictionary<ItemAttribute, IConvertible>
        {
            //no destination
        };

        var staticToDynamicTileServiceMock = new Mock<IStaticToDynamicTileService>();

        var creatureMovementService =
            new CreatureMovementService(sut, new CylinderOperation(sut), new CreatureMovementValidation(sut),
                staticToDynamicTileServiceMock.Object);

        ((IDynamicTile)sut[teleportLocation]).AddItem(new TeleportItem(new ItemType().SetClientId(1),
            teleportLocation));

        EventAggregatorTestHelper.SetupEventAggregator<CreatureStartedWalkingEvent>(e => creatureMovementService.MoveCreature(e.Creature));

        //act
        player.WalkTo(Direction.East);

        //assert
        player.Location.X.Should().Be(101);
        player.Location.Y.Should().Be(100);
        player.Location.Z.Should().Be(7);
    }

    [ThreadBlocking]
    [Fact]
    public void Player_teleports_when_tile_has_teleport_with_a_destination()
    {
        //arrange
        var teleportLocation = new Location(101, 100, 7);
        var teleportAttrs = new Dictionary<ItemAttribute, IConvertible>
        {
            [ItemAttribute.TeleportDestination] = new Location(105, 105, 7)
        };

        var teleport = new TeleportItem(new ItemType().SetClientId(10), teleportLocation);

        teleport.Attributes.SetAttribute(teleportAttrs);

        var sut = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 7, true,
            new Dictionary<Location, IItem[]>
            {
                [teleportLocation] = [teleport]
            });

        var staticToDynamicTileServiceMock = new Mock<IStaticToDynamicTileService>();

        var creatureMovementService =
            new CreatureMovementService(sut, new CylinderOperation(sut), new CreatureMovementValidation(sut),
                staticToDynamicTileServiceMock.Object);

        var pathFinder = new PathFinder(sut);

        var player = PlayerTestDataBuilder.Build(map: sut, pathFinder: pathFinder);
        player.SetCurrentTile((IDynamicTile)sut[100, 100, 7]);
        sut.PlaceCreature(player);

        EventAggregatorTestHelper.SetupEventAggregator<CreatureStartedWalkingEvent>(e => creatureMovementService.MoveCreature(e.Creature));
        player.OnTeleported += (a, b) =>
            new CreatureTeleportedEventHandler(sut, creatureMovementService, staticToDynamicTileServiceMock.Object)
                .Execute(a, b);

        //act
        player.WalkTo(Direction.East);

        //assert
        player.Location.X.Should().Be(105);
        player.Location.Y.Should().Be(105);
        player.Location.Z.Should().Be(7);
    }

    [ThreadBlocking]
    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Creature_stays_where_a_step_in_effect_sent_it_from_a_tile_that_also_changes_floor()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 105, 100, 105, 7, 8);
        var holeLocation = new Location(101, 100, 7);
        var farLocation = new Location(104, 104, 7);

        var hole = new Ground(new ItemType().SetClientId(1), holeLocation);
        hole.Metadata.Attributes.SetAttribute(ItemTypeAttribute.FloorChange, "down");
        ((DynamicTile)map[holeLocation]).ReplaceGround(hole);

        var player = PlayerTestDataBuilder.Build(map: map);
        player.SetNewLocation(new Location(100, 100, 7));
        map.PlaceCreature(player);

        var creatureMovementService = new CreatureMovementService(map, new CylinderOperation(map),
            new CreatureMovementValidation(map), new Mock<IStaticToDynamicTileService>().Object);

        EventAggregatorTestHelper.SetupEventAggregator<CreatureMovedInTheMap>(_ =>
        {
            if (player.Location != holeLocation) return;
            creatureMovementService.MoveCreature(player, farLocation, true, true);
        });

        //act
        creatureMovementService.MoveCreature(player, holeLocation);

        //assert
        player.Location.Should().Be(farLocation);
    }
}
