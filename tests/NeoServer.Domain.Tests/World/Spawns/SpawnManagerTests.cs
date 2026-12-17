using Moq;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Services;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Contracts.World.Tiles;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Location;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures;
using NeoServer.Domain.Creatures.Events.Monster;
using NeoServer.Domain.Creatures.Monster.Services;
using NeoServer.Domain.Creatures.Player;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.World.Models.Spawns;
using NeoServer.Domain.World.Services;
using NeoServer.Server.Events.Creature;
using Serilog;
using PathFinder = NeoServer.Domain.World.Map.PathFinder;

namespace NeoServer.Domain.Tests.World.Spawns;

public class SpawnManagerTests
{
    private const int SpawnTimeInSeconds = 60;
    private static readonly TimeSpan SpawnTime = TimeSpan.FromSeconds(SpawnTimeInSeconds);
    private static readonly Location SpawnLocation = new(200, 200, 7);
    private static readonly Location OutsideSpawnArea = new(260, 200, 7);
    private static readonly Location SpawnOnScreen = new(205, 200, 7);

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Despawned_monster_respawns_on_its_spawn_once_the_spawn_time_passes()
    {
        // Arrange
        var scenario = DespawnedMonsterScenario.Create();
        scenario.Clock.Advance(SpawnTime);

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.SpawnTile.HasCreature(scenario.Monster).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Despawned_monster_does_not_respawn_before_the_spawn_time_passes()
    {
        // Arrange
        var scenario = DespawnedMonsterScenario.Create();
        scenario.Clock.Advance(SpawnTime - TimeSpan.FromSeconds(1));

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.SpawnTile.HasCreature(scenario.Monster).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Respawned_monster_faces_the_direction_of_its_spawn()
    {
        // Arrange
        var scenario = DespawnedMonsterScenario.Create(monsterDirectionBeforeDespawn: Direction.West,
            spawnDirection: Direction.South);
        scenario.Clock.Advance(SpawnTime);

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.Monster.Direction.Should().Be(Direction.South);
    }

    [Fact]
    [Trait("Category", "Validation")]
    [ThreadBlocking]
    public void Monster_does_not_respawn_while_a_player_has_its_spawn_on_screen()
    {
        // Arrange
        var scenario = DespawnedMonsterScenario.Create();
        scenario.PlacePlayer(SpawnOnScreen);
        scenario.Clock.Advance(SpawnTime);

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.SpawnTile.HasCreature(scenario.Monster).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Spawn_time_starts_again_when_a_player_blocked_the_respawn()
    {
        // Arrange
        var scenario = DespawnedMonsterScenario.Create();
        var player = scenario.PlacePlayer(SpawnOnScreen);
        scenario.Clock.Advance(SpawnTime);
        scenario.SpawnManager.Respawn();

        scenario.Map.RemoveCreature(player);
        scenario.Clock.Advance(SpawnTime - TimeSpan.FromSeconds(1));

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.SpawnTile.HasCreature(scenario.Monster).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_respawns_a_whole_spawn_time_after_a_player_blocked_the_respawn()
    {
        // Arrange
        var scenario = DespawnedMonsterScenario.Create();
        var player = scenario.PlacePlayer(SpawnOnScreen);
        scenario.Clock.Advance(SpawnTime);
        scenario.SpawnManager.Respawn();

        scenario.Map.RemoveCreature(player);
        scenario.Clock.Advance(SpawnTime);

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.SpawnTile.HasCreature(scenario.Monster).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Player_ignored_by_monsters_does_not_block_the_respawn()
    {
        // Arrange
        var scenario = DespawnedMonsterScenario.Create();
        var player = scenario.PlacePlayer(SpawnOnScreen);
        player.Group.EnableFlag(PlayerFlag.IgnoredByMonsters);
        scenario.Clock.Advance(SpawnTime);

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.SpawnTile.HasCreature(scenario.Monster).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Monster_that_ignores_the_spawn_block_respawns_while_a_player_has_its_spawn_on_screen()
    {
        // Arrange
        var scenario = DespawnedMonsterScenario.Create(ignoresSpawnBlock: true);
        scenario.PlacePlayer(SpawnOnScreen);
        scenario.Clock.Advance(SpawnTime);

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.SpawnTile.HasCreature(scenario.Monster).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Player_where_the_monster_despawned_does_not_block_its_spawn()
    {
        // Arrange
        var scenario = DespawnedMonsterScenario.Create();
        scenario.PlacePlayer(new Location(262, 200, 7));
        scenario.Clock.Advance(SpawnTime);

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.SpawnTile.HasCreature(scenario.Monster).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Despawned_monster_respawns_when_its_spawn_time_runs_past_midnight()
    {
        // Arrange
        var justBeforeMidnight = new DateTimeOffset(2026, 12, 17, 23, 59, 30, TimeSpan.Zero);
        var scenario = DespawnedMonsterScenario.Create(now: justBeforeMidnight);
        scenario.Clock.Advance(SpawnTime);

        // Act
        scenario.SpawnManager.Respawn();

        // Assert
        scenario.SpawnTile.HasCreature(scenario.Monster).Should().BeTrue();
    }

    private sealed record DespawnedMonsterScenario(
        IMap Map,
        IMonster Monster,
        SpawnManager SpawnManager,
        ManualTimeProvider Clock)
    {
        public IDynamicTile SpawnTile => (IDynamicTile)Map[SpawnLocation];

        public static DespawnedMonsterScenario Create(bool ignoresSpawnBlock = false,
            Direction monsterDirectionBeforeDespawn = Direction.North, Direction spawnDirection = Direction.North,
            DateTimeOffset? now = null)
        {
            var map = MapTestDataBuilder.Build(190, 265, 195, 205, 7, 7);
            var clock = now is null ? new ManualTimeProvider() : new ManualTimeProvider(now.Value);
            var creatureGameInstance = new CreatureGameInstance(new Mock<ILogger>().Object, clock);
            var spawnManager = new SpawnManager(new Domain.World.World(), map, creatureGameInstance,
                new Mock<ICreatureFactory>().Object, clock);

            var despawnedHandler = new MonsterDespawnedEventHandler(map, creatureGameInstance);
            var bornHandler = new MonsterWasBornEventHandler(map, BuildMonsterStateService(map));
            EventAggregatorTestHelper.SetupEventAggregator<MonsterDespawnedEvent>(despawnedHandler.Handle);
            EventAggregatorTestHelper.AddHandler<MonsterWasBornEvent>(bornHandler.Handle);

            var flags = ignoresSpawnBlock
                ? new Dictionary<CreatureFlagAttribute, ushort> { [CreatureFlagAttribute.IgnoreSpawnBlock] = 1 }
                : null;

            var spawn = new SpawnPoint(SpawnLocation, SpawnTimeInSeconds, spawnDirection);
            var monster = MonsterTestDataBuilder.Build(map: map, flags: flags, spawn: spawn);
            monster.SetNewLocation(OutsideSpawnArea);
            map.PlaceCreature(monster);
            monster.TurnTo(monsterDirectionBeforeDespawn);

            monster.Despawn();

            return new DespawnedMonsterScenario(map, monster, spawnManager, clock);
        }

        public IPlayer PlacePlayer(Location location)
        {
            var player = PlayerTestDataBuilder.Build();
            player.SetNewLocation(location);
            Map.PlaceCreature(player);
            return player;
        }

        private static MonsterStateService BuildMonsterStateService(IMap map)
        {
            var targetingService =
                new MonsterTargetingService(new MonsterTargetSearch(new MapTool(map, new PathFinder(map))));

            return new MonsterStateService(new Mock<ISummonService>().Object, new TargetDetectorService(map),
                targetingService);
        }
    }
}
