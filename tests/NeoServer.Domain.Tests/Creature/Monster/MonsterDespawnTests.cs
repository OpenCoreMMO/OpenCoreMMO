using Moq;
using NeoServer.Domain.Combat.Defenses;
using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Contracts.World.Tiles;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Creatures.Events;
using NeoServer.Domain.Creatures.Events.Monster;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Domain.Creatures.Monster.Services;
using NeoServer.Domain.Creatures.Monster.Summon;
using NeoServer.Domain.Creatures.Services;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Server;
using NeoServer.Domain.World.Events;
using NeoServer.Domain.World.Map;
using NeoServer.Domain.World.Models.Spawns;
using NeoServer.Domain.World.Services;
using NeoServer.Networking.EventHandlers.World.Tiles;
using NeoServer.Networking.Packets.Messages;
using NeoServer.Networking.Packets.Outgoing.Effect;
using NeoServer.Server.Common.Contracts.Network;
using NeoServer.Server.Events.Creature;
using Serilog;
using Serilog.Core;
using PathFinder = NeoServer.Domain.World.Map.PathFinder;

namespace NeoServer.Domain.Tests.Creature.Monster;

public class MonsterDespawnTests
{
    private static readonly Location SpawnLocation = new(200, 200, 7);

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(250, 200, 7)]
    [InlineData(150, 200, 7)]
    [InlineData(200, 250, 7)]
    [InlineData(200, 150, 7)]
    [InlineData(250, 250, 7)]
    [InlineData(200, 200, 5)]
    [InlineData(200, 200, 9)]
    [ThreadBlocking]
    public void Monster_stays_on_the_map_while_within_50_sqm_and_2_floors_of_its_spawn(ushort x, ushort y, byte z)
    {
        // Arrange
        var location = new Location(x, y, z);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(location));
        var monster = BuildMonsterAt(map, location);
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        ((IDynamicTile)map[location]).HasCreature(monster).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Monster_within_its_spawn_area_keeps_its_target_and_keeps_walking()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(240, 255, 195, 205, 7, 7);
        var monster = BuildMonsterAt(map, new Location(246, 200, 7));
        var player = PlacePlayer(map, new Location(250, 200, 7));
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        var monsterStateService = BuildMonsterStateService(map);
        monsterStateService.UpdateState(monster);

        // Act
        monsterStateService.UpdateState(monster);

        // Assert
        monster.CurrentTarget.Should().Be(player);
        monster.HasNextStep.Should().BeTrue();
    }

    [Theory]
    [Trait("Category", "EdgeCase")]
    [InlineData(251, 200, 7)]
    [InlineData(149, 200, 7)]
    [InlineData(200, 251, 7)]
    [InlineData(200, 149, 7)]
    [InlineData(200, 200, 4)]
    [InlineData(200, 200, 10)]
    [ThreadBlocking]
    public void Monster_despawns_when_more_than_50_sqm_or_2_floors_from_its_spawn(ushort x, ushort y, byte z)
    {
        // Arrange
        var location = new Location(x, y, z);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(location));
        var monster = BuildMonsterAt(map, location);
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        ((IDynamicTile)map[location]).HasCreature(monster).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_despawns_past_a_smaller_configured_spawn_area()
    {
        // Arrange
        var location = new Location(211, 200, 7);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(location));
        var monster = BuildMonsterAt(map, location, new MonsterSpawnArea(Radius: 10, FloorRange: 1));
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        ((IDynamicTile)map[location]).HasCreature(monster).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_stays_on_the_map_within_a_larger_configured_spawn_area()
    {
        // Arrange
        var location = new Location(251, 200, 7);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(location));
        var monster = BuildMonsterAt(map, location, new MonsterSpawnArea(Radius: 100, FloorRange: 2));
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        ((IDynamicTile)map[location]).HasCreature(monster).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Despawned_monster_does_not_die_so_it_leaves_no_corpse_loot_or_experience()
    {
        // Arrange
        var location = new Location(251, 200, 7);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(location));
        var monster = BuildMonsterAt(map, location);
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        var deaths = new List<CreatureDeathEvent>();
        EventAggregatorTestHelper.AddHandler<CreatureDeathEvent>(deaths.Add);

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        deaths.Should().BeEmpty();
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Players_who_see_a_monster_despawn_see_a_poff()
    {
        // Arrange
        var monsterLocation = new Location(251, 200, 7);
        var playerLocation = new Location(254, 200, 7);

        var mapEventAggregator = new Mock<IEventAggregator>();
        var map = MapTestDataBuilder.Build(mapEventAggregator.Object,
            () => MapTestDataBuilder.CreateTile(monsterLocation),
            () => MapTestDataBuilder.CreateTile(playerLocation));

        var game = GameServerTestBuilder.Build(map);
        var thingRemovedFromTileHandler =
            new ThingRemovedFromTileEventHandler(game, ScriptManagerTestBuilder.Build());
        mapEventAggregator
            .Setup(x => x.InvokeEvent(It.IsAny<ThingRemovedFromTileEvent>()))
            .Callback<IEvent>(e => thingRemovedFromTileHandler.Handle((ThingRemovedFromTileEvent)e));

        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(playerLocation);
        map.PlaceCreature(player);

        var sentPackets = new Queue<IOutgoingPacket>();
        var connection = new Mock<IConnection>();
        connection.Setup(x => x.OutgoingPackets).Returns(sentPackets);
        game.CreatureManager.AddPlayer(player, connection.Object);

        var monster = BuildMonsterAt(map, monsterLocation);
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        var effect = sentPackets.OfType<MagicEffectPacket>().Should().ContainSingle().Subject;
        var message = new NetworkMessage();
        effect.WriteToMessage(message);
        message.GetMessageInBytes()[^1].Should().Be((byte)EffectT.Puff);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Summons_despawn_with_their_master()
    {
        // Arrange
        var masterLocation = new Location(251, 200, 7);
        var summonLocation = new Location(252, 200, 7);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(masterLocation),
            MapTestDataBuilder.CreateTile(summonLocation));

        var master = BuildMonsterAt(map, masterLocation);
        var summon = MonsterTestDataBuilder.BuildSummon(master);
        summon.SetNewLocation(summonLocation);
        map.PlaceCreature(summon);

        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        // Act
        BuildMonsterStateService(map).UpdateState(master);

        // Assert
        ((IDynamicTile)map[summonLocation]).HasCreature(summon).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Despawned_monster_waits_to_respawn_but_its_summons_do_not()
    {
        // Arrange
        var masterLocation = new Location(251, 200, 7);
        var summonLocation = new Location(252, 200, 7);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(masterLocation),
            MapTestDataBuilder.CreateTile(summonLocation));

        var master = BuildMonsterAt(map, masterLocation);
        var summon = MonsterTestDataBuilder.BuildSummon(master);
        summon.SetNewLocation(summonLocation);
        map.PlaceCreature(summon);

        var creatureGameInstance = CreateCreatureGameInstance();
        SetUpDespawnHandler(map, creatureGameInstance);

        // Act
        BuildMonsterStateService(map).UpdateState(master);

        // Assert
        creatureGameInstance.AllKilledMonsters().Select(x => x.Item1).Should().Equal(master);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Invisible_summon_stops_attacking_when_its_master_despawns()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(245, 255, 195, 205, 7, 7);
        var master = BuildMonsterAt(map, new Location(251, 200, 7));
        var player = PlacePlayer(map, new Location(253, 200, 7));

        var summon = MonsterTestDataBuilder.BuildSummon(master, map: map);
        summon.SetNewLocation(new Location(252, 201, 7));
        map.PlaceCreature(summon);

        SetUpDespawnHandler(map, CreateCreatureGameInstance());
        EventAggregatorTestHelper.AddHandler<CreatureChangedVisibilityEvent>(
            new CreatureChangedVisibilityEventHandler(map).Handle);

        master.SetAttackTarget(player);
        new InvisibleCombatDefense(9000, EffectT.GlitterBlue).Defend(summon);
        var wasAttacking = summon.IsAttacking;

        // Act
        BuildMonsterStateService(map).UpdateState(master);

        // Assert
        wasAttacking.Should().BeTrue();
        summon.IsAttacking.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Invisible_monster_stops_thinking_when_it_despawns()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(245, 255, 195, 205, 7, 7);
        var monster = BuildMonsterAt(map, new Location(251, 200, 7));

        var creatureGameInstance = CreateCreatureGameInstance();
        SetUpDespawnHandler(map, creatureGameInstance);
        EventAggregatorTestHelper.AddHandler<MonsterStateChangedEvent>(
            new MonsterStateChangedEventHandler(creatureGameInstance).Handle);
        EventAggregatorTestHelper.AddHandler<CreatureChangedVisibilityEvent>(
            new CreatureChangedVisibilityEventHandler(map).Handle);

        PlacePlayer(map, new Location(253, 200, 7));
        new InvisibleCombatDefense(9000, EffectT.GlitterBlue).Defend(monster);
        var wasThinking = monster.IsThinking();

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        wasThinking.Should().BeTrue();
        monster.IsThinking().Should().BeFalse();
        creatureGameInstance.TryGetCreature(monster.CreatureId, out _).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_without_spawn_does_not_despawn_however_far_it_goes()
    {
        // Arrange
        var location = new Location(1000, 1000, 12);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(location));
        var monster = MonsterTestDataBuilder.Build(map: map, withoutSpawn: true);
        monster.SetNewLocation(location);
        map.PlaceCreature(monster);
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        ((IDynamicTile)map[location]).HasCreature(monster).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Monster_that_chases_its_target_out_of_its_spawn_area_despawns()
    {
        // Arrange
        var edgeOfSpawnArea = new Location(250, 200, 7);
        var map = MapTestDataBuilder.Build(245, 255, 195, 205, 7, 7);
        var monster = BuildMonsterAt(map, edgeOfSpawnArea);
        PlacePlayer(map, new Location(253, 200, 7));
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        var monsterStateService = BuildMonsterStateService(map);
        var creatureMovementService = new CreatureMovementService(map, new CylinderOperation(map),
            new CreatureMovementValidation(map), new Mock<IStaticToDynamicTileService>().Object);

        monsterStateService.UpdateState(monster);
        creatureMovementService.MoveCreature(monster);
        var locationAfterChaseStep = monster.Location;

        // Act
        monsterStateService.UpdateState(monster);

        // Assert
        locationAfterChaseStep.X.Should().Be(251);
        monster.IsDespawned.Should().BeTrue();
        ((IDynamicTile)map[locationAfterChaseStep]).HasCreature(monster).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Player_attacking_a_monster_gets_target_lost_as_soon_as_it_despawns()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(245, 255, 195, 205, 7, 7);
        var monster = BuildMonsterAt(map, new Location(251, 200, 7));
        var player = PlacePlayer(map, new Location(253, 200, 7));
        SetUpDespawnHandler(map, CreateCreatureGameInstance());
        player.SetAttackTarget(monster);

        using var invalidOperations = new InvalidOperationRecorder(player);

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        player.IsAttacking.Should().BeFalse();
        invalidOperations.Operations.Should().Equal(InvalidOperation.TargetLost);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Player_following_a_monster_stops_following_when_it_despawns()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(245, 255, 195, 205, 7, 7);
        var monster = BuildMonsterAt(map, new Location(251, 200, 7));
        var player = PlacePlayer(map, new Location(254, 200, 7));
        SetUpDespawnHandler(map, CreateCreatureGameInstance());
        player.Follow(monster, new FindPathParams(true, true, true, false, 12, 0, 12));

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        player.IsFollowing.Should().BeFalse();
        player.FollowCreature.Should().BeNull();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_that_loses_its_target_just_outside_its_spawn_area_stays_awake_and_despawns_on_its_next_think()
    {
        // Arrange
        var edgeOfSpawnArea = new Location(250, 200, 7);
        var map = MapTestDataBuilder.Build(245, 255, 195, 205, 7, 7);
        var monster = BuildMonsterAt(map, edgeOfSpawnArea);
        var player = PlacePlayer(map, new Location(253, 200, 7));
        SetUpDespawnHandler(map, CreateCreatureGameInstance());

        var monsterStateService = BuildMonsterStateService(map);
        var creatureMovementService = new CreatureMovementService(map, new CylinderOperation(map),
            new CreatureMovementValidation(map), new Mock<IStaticToDynamicTileService>().Object);

        monsterStateService.UpdateState(monster);
        creatureMovementService.MoveCreature(monster);
        var locationAfterChaseStep = monster.Location;

        // Act: its target logs out before the monster thinks again
        map.RemoveCreature(player);
        monster.OnSpectatorLoggedOut(player);
        var keepsThinking = monster.IsThinking();
        monsterStateService.UpdateState(monster);

        // Assert
        locationAfterChaseStep.X.Should().Be(251);
        keepsThinking.Should().BeTrue();
        monster.IsDespawned.Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Monster_inside_its_spawn_area_falls_asleep_when_it_loses_its_target()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(195, 210, 195, 205, 7, 7);
        var monster = BuildMonsterAt(map, new Location(201, 200, 7));
        var player = PlacePlayer(map, new Location(203, 200, 7));
        SetUpDespawnHandler(map, CreateCreatureGameInstance());
        var wasAwake = !monster.IsSleeping;

        // Act
        map.RemoveCreature(player);
        monster.OnSpectatorLoggedOut(player);

        // Assert
        wasAwake.Should().BeTrue();
        monster.IsSleeping.Should().BeTrue();
        monster.IsDespawned.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Dead_monster_does_not_despawn()
    {
        // Arrange
        var location = new Location(251, 200, 7);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(location));
        var monster = BuildMonsterAt(map, location);
        SetUpDespawnHandler(map, CreateCreatureGameInstance());
        Kill(monster);

        // Act
        monster.Despawn();

        // Assert
        monster.IsDespawned.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Dead_monster_outside_its_spawn_area_is_not_despawned_when_its_state_updates()
    {
        // Arrange
        var location = new Location(251, 200, 7);
        var map = MapTestDataBuilder.Build(MapTestDataBuilder.CreateTile(location));
        var monster = BuildMonsterAt(map, location);
        SetUpDespawnHandler(map, CreateCreatureGameInstance());
        Kill(monster);

        // Act
        BuildMonsterStateService(map).UpdateState(monster);

        // Assert
        monster.IsDespawned.Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Dead_monster_does_not_target_a_player_who_turns_visible()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(195, 210, 195, 205, 7, 7);
        SetUpDespawnHandler(map, CreateCreatureGameInstance());
        var monster = BuildMonsterAt(map, new Location(201, 200, 7));
        var player = PlacePlayer(map, new Location(203, 200, 7));
        Kill(monster);

        // Act
        monster.OnSpectatorChangedVisibility(player);

        // Assert
        monster.Targets.Count.Should().Be(0);
    }

    [Fact]
    [Trait("Category", "Integration")]
    [ThreadBlocking]
    public void Monster_summons_again_after_it_despawns_and_respawns()
    {
        // Arrange
        var map = MapTestDataBuilder.Build(195, 255, 195, 205, 7, 7);
        var creatureGameInstance = CreateCreatureGameInstance();
        SetUpDespawnHandler(map, creatureGameInstance);
        EventAggregatorTestHelper.AddHandler<MonsterWasBornEvent>(
            new MonsterWasBornEventHandler(map, BuildMonsterStateService(map)).Handle);

        var master = BuildMonsterAt(map, new Location(251, 200, 7));
        master.Metadata.MaxSummons = 1;
        master.Metadata.Summons = [new MonsterSummon("Skeleton", 0, 100, 1)];

        var skeleton = MonsterTestDataBuilder.Build(map: map, name: "Skeleton").Metadata;
        var creatureFactory = CreatureFactoryTestBuilder.Build(map, creatureGameInstance, monsterTypes: [skeleton]);
        var summonService = new SummonService(creatureFactory, map, Logger.None);

        master.CreateSummon(summonService);
        BuildMonsterStateService(map).UpdateState(master);
        master.Reborn();

        // Act
        master.CreateSummon(summonService);

        // Assert
        master.Summons.Should().ContainSingle();
    }

    private static void Kill(IMonster monster)
    {
        monster.TakeDamage(PlayerTestDataBuilder.Build(), new CombatDamage(10_000, DamageType.Melee));
    }

    private static IMonster BuildMonsterAt(IMap map, Location location, MonsterSpawnArea spawnArea = null)
    {
        var monster = MonsterTestDataBuilder.Build(map: map, spawn: new SpawnPoint(SpawnLocation, 60),
            spawnArea: spawnArea);
        monster.SetNewLocation(location);
        map.PlaceCreature(monster);
        return monster;
    }

    private static IPlayer PlacePlayer(IMap map, Location location)
    {
        var player = PlayerTestDataBuilder.Build(map: map);
        player.SetNewLocation(location);
        map.PlaceCreature(player);
        return player;
    }

    private static CreatureGameInstance CreateCreatureGameInstance()
    {
        return new CreatureGameInstance(new Mock<ILogger>().Object);
    }

    private static void SetUpDespawnHandler(IMap map, ICreatureGameInstance creatureGameInstance)
    {
        var handler = new MonsterDespawnedEventHandler(map, creatureGameInstance);
        EventAggregatorTestHelper.SetupEventAggregator<MonsterDespawnedEvent>(handler.Handle);
    }

    private static MonsterStateService BuildMonsterStateService(IMap map)
    {
        var targetingService =
            new MonsterTargetingService(new MonsterTargetSearch(new MapTool(map, new PathFinder(map))));

        return new MonsterStateService(new Mock<ISummonService>().Object, new TargetDetectorService(map),
            targetingService);
    }
}
