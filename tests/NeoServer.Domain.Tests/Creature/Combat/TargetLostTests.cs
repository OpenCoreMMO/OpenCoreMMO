using NeoServer.Domain.Common;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Events;
using NeoServer.Domain.Creatures.Events.Monster;
using NeoServer.Domain.Creatures.Player;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;

namespace NeoServer.Domain.Tests.Creature.Combat;

public class TargetLostTests
{
    [Fact]
    public void Player_loses_target_when_target_moves_out_of_sight()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));
        var monster = MonsterTestDataBuilder.Build(map: map);

        // Set monster as player's target
        player.SetAttackTarget(monster);

        //act
        // Move monster far away (out of sight range)
        monster.SetNewLocation(new Location(120, 120, 7));

        // Trigger OnSpectatorMoved to check for target loss
        player.OnSpectatorMoved(monster);

        //assert
        player.CurrentTarget.Should().BeNull();
    }

    [Fact]
    public void Player_loses_target_when_target_goes_to_another_floor()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 8);
        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));
        var monster = MonsterTestDataBuilder.Build(map: map);

        // Set monster as player's target
        player.SetAttackTarget(monster);

        //act
        // Move monster to different floor
        monster.SetNewLocation(new Location(105, 105, 8));

        // Trigger OnSpectatorMoved to check for target loss
        player.OnSpectatorMoved(monster);

        //assert
        player.CurrentTarget.Should().BeNull();
    }

    [Fact]
    public void Player_loses_target_when_target_becomes_invisible()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));
        var monster = MonsterTestDataBuilder.Build(map: map);

        // Set monster as player's target
        player.SetAttackTarget(monster);

        //act
        // Make monster invisible
        monster.TurnInvisible();
        player.Think(1);

        //assert
        // This test validates the current behavior
        player.CurrentTarget.Should().BeNull();
    }

    [Fact]
    public void Player_loses_target_when_target_dies()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));
        var monster = (Domain.Creatures.Monster.Monster)MonsterTestDataBuilder.Build(map: map);

        // Set monster as player's target
        player.SetAttackTarget(monster);

        //act
        // Kill the monster
        monster.Death(player);

        // Trigger OnSpectatorMoved to check for target loss
        player.Think(1);

        //assert
        // The target reference remains until explicitly cleared
        player.CurrentTarget.Should().BeNull();
    }

    [Fact]
    public void Player_loses_target_when_target_logs_out()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));
        var targetPlayer = PlayerTestDataBuilder.Build(2, "TargetPlayer");
        targetPlayer.SetNewLocation(new Location(105, 106, 7));

        // Set target player as player's target
        player.SetAttackTarget(targetPlayer);

        //act
        // Target player logs out
        targetPlayer.Logout(true);

        player.Think(1);

        //assert
        // The target reference remains until explicitly cleared
        player.CurrentTarget.Should().BeNull();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Player_keeps_attacking_another_player_who_moves_within_sight()
    {
        // Arrange
        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));
        var targetPlayer = PlayerTestDataBuilder.Build(2, "TargetPlayer");
        targetPlayer.SetNewLocation(new Location(105, 106, 7));
        player.SetAttackTarget(targetPlayer);

        // Act
        targetPlayer.SetNewLocation(new Location(107, 107, 7));
        player.OnSpectatorMoved(targetPlayer);

        // Assert
        player.CurrentTarget.Should().Be(targetPlayer);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Player_loses_target_when_target_despawns()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));
        var monster = MonsterTestDataBuilder.Build(map: map);
        monster.SetNewLocation(new Location(105, 106, 7));
        EventAggregatorTestHelper.SetupEventAggregator<MonsterDespawnedEvent>(_ => { });

        player.SetAttackTarget(monster);

        //act
        monster.Despawn();
        player.Think(1);

        //assert
        player.CurrentTarget.Should().BeNull();
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    [ThreadBlocking]
    public void Player_gets_target_lost_as_soon_as_target_is_removed_from_the_map()
    {
        //arrange
        EventAggregatorTestHelper.SetupEventAggregator<CreatureDisappearEvent>(_ => { });
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var player = PlacePlayer(map, new Location(105, 105, 7));
        var monster = PlaceMonster(map, new Location(105, 107, 7));
        player.SetAttackTarget(monster);

        using var invalidOperations = new InvalidOperationRecorder(player);

        //act
        map.RemoveCreature(monster);

        //assert
        player.IsAttacking.Should().BeFalse();
        invalidOperations.Operations.Should().Equal(InvalidOperation.TargetLost);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    [ThreadBlocking]
    public void Player_drops_dead_target_without_target_lost_when_it_is_removed_from_the_map()
    {
        //arrange
        EventAggregatorTestHelper.SetupEventAggregator<CreatureDisappearEvent>(_ => { });
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var player = PlacePlayer(map, new Location(105, 105, 7));
        var monster = PlaceMonster(map, new Location(105, 107, 7), maxHealth: 1);
        var killer = PlayerTestDataBuilder.Build(2, "Killer", map: map);
        player.SetAttackTarget(monster);
        monster.TakeDamage(killer, new CombatDamage(200, DamageType.Physical));

        using var invalidOperations = new InvalidOperationRecorder(player);

        //act
        map.RemoveCreature(monster);

        //assert
        player.IsAttacking.Should().BeFalse();
        invalidOperations.Operations.Should().BeEmpty();
    }

    [Fact]
    public void Player_stops_attack_when_HandleTargetLost_is_called()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var player = (Player)PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));
        var monster = MonsterTestDataBuilder.Build(map: map);

        // Set monster as player's target and start attacking
        player.SetAttackTarget(monster);
        player.IsAttacking.Should().BeTrue();

        //act
        // Simulate target being lost
        player.HandleTargetLost();

        //assert
        player.IsAttacking.Should().BeFalse();
        player.CurrentTarget.Should().BeNull();
    }

    [Fact]
    public void Monster_removes_target_from_list_when_target_moves_out_of_sight()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var monster = MonsterTestDataBuilder.Build(map: map) as Domain.Creatures.Monster.Monster;

        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));

        // Add player as target
        monster.Targets.Add(player);

        //act
        // Move player out of sight
        player.SetNewLocation(new Location(120, 120, 7));

        // Trigger the movement event by calling OnSpectatorMoved on the monster
        monster.OnSpectatorMoved(player);

        //assert
        monster.Targets.HasTarget(player).Should().BeFalse();
        monster.Targets.Any().Should().BeFalse();
    }

    [Fact]
    public void Monster_removes_target_from_list_when_target_dies()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var monster = MonsterTestDataBuilder.Build(map: map) as Domain.Creatures.Monster.Monster;

        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));

        // Add player as target
        monster.Targets.Add(player);

        //act
        // Kill the player
        ((Player)player).Death(monster);

        monster.OnSpectatorDies(player);

        //assert
        monster.Targets.HasTarget(player).Should().BeFalse();
        monster.Targets.Any().Should().BeFalse();
    }

    [Fact]
    public void Monster_removes_target_from_list_when_player_logs_out()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var monster = MonsterTestDataBuilder.Build(map: map) as Domain.Creatures.Monster.Monster;
        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));

        // Add player as target
        monster.Targets.Add(player);

        //act
        // Player logs out
        player.Logout();

        // Trigger the logout event by calling OnSpectatorMoved (this should trigger the cleanup)
        monster.OnSpectatorLoggedOut(player);

        //assert
        monster.Targets.HasTarget(player).Should().BeFalse();
        monster.Targets.Any().Should().BeFalse();
    }

    [Fact]
    public void Player_is_not_target_lost_when_no_target_exists()
    {
        //arrange
        var player = PlayerTestDataBuilder.Build();

        //act & assert
        player.IsTargetLost().Should().BeFalse();
        player.CurrentTarget.Should().BeNull();
    }

    [Fact]
    public void Player_is_not_target_lost_when_target_is_in_sight()
    {
        //arrange
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);
        var player = PlayerTestDataBuilder.Build();
        player.SetNewLocation(new Location(105, 105, 7));
        var monster = MonsterTestDataBuilder.Build(map: map);
        monster.SetNewLocation(new Location(105, 106, 7)); // Place monster adjacent to player

        // Set monster as player's target
        player.SetAttackTarget(monster);

        //act & assert
        player.IsTargetLost().Should().BeFalse();
        player.CurrentTarget.Should().Be(monster);
    }

    private static IPlayer PlacePlayer(IMap map, Location location)
    {
        var player = PlayerTestDataBuilder.Build(map: map);
        player.SetNewLocation(location);
        map.PlaceCreature(player);
        return player;
    }

    private static IMonster PlaceMonster(IMap map, Location location, uint maxHealth = 100)
    {
        var monster = MonsterTestDataBuilder.Build(maxHealth, map: map);
        monster.SetNewLocation(location);
        map.PlaceCreature(monster);
        return monster;
    }
}