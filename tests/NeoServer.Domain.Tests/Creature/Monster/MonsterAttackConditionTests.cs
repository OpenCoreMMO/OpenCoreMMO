using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Combat.Attacks;
using NeoServer.Domain.Combat.Defenses;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.World;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Creatures.Conditions.Enums;
using NeoServer.Domain.Creatures.Conditions.Implementations;
using NeoServer.Domain.Creatures.Monster;
using NeoServer.Domain.Tests.Helpers;
using NeoServer.Domain.Tests.Helpers.Map;
using NeoServer.Domain.Tests.Helpers.Player;
using NeoServer.Domain.Tests.Helpers.Services;

namespace NeoServer.Domain.Tests.Creature.Monster;

public class MonsterAttackConditionTests
{
    [Fact]
    [Trait("Category", "HappyPath")]
    public void Paralyzed_target_loses_the_share_of_its_speed_set_by_the_attack()
    {
        var aggressor = MonsterTestDataBuilder.Build();
        var target = MonsterTestDataBuilder.Build(speed: 200);

        Apply(new CombatParameter.AttackCondition(ConditionType.Paralyze, 10_000)
        {
            Value = new SpeedChange(-600, -600)
        }, aggressor, target);

        target.Speed.Should().Be(80);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Damage_condition_of_an_attack_has_its_own_damage()
    {
        var aggressor = MonsterTestDataBuilder.Build();
        var target = MonsterTestDataBuilder.Build();

        Apply(new CombatParameter.AttackCondition(ConditionType.Burning, 9_000)
        {
            MinDamage = 200,
            MaxDamage = 200
        }, aggressor, target);

        var state = ((ConditionDamage)target.GetCondition(ConditionType.Burning)).CaptureState();
        state.MinDamage.Should().Be(200);
        state.MaxDamage.Should().Be(200);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public void Monster_gains_the_speed_set_by_its_haste_defense()
    {
        var monster = MonsterTestDataBuilder.Build(speed: 200);
        var haste = new HasteCombatDefense(10_000, new SpeedChange(500, 500), EffectT.None);

        haste.Defend(monster);

        monster.Speed.Should().Be(300);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public void Poison_still_ticks_when_the_target_is_hit_again_before_its_next_tick()
    {
        var aggressor = MonsterTestDataBuilder.Build();
        var target = PlayerTestDataBuilder.Build();
        var healthPoints = target.HealthPoints;

        // The target is already poisoned and its next tick is due
        target.AddCondition(ConditionDamage.Restore(new ConditionDamageState(ConditionType.Poisoned,
            DamageType.Earth, EffectT.None, Interval: 4_000, RemainingCooldownMilliseconds: 0,
            RemainingDamages: [1], Amount: 0, MinDamage: 10, MaxDamage: 10)));

        Apply(new CombatParameter.AttackCondition(ConditionType.Poisoned, 4_000)
        {
            MinDamage = 10,
            MaxDamage = 10
        }, aggressor, target);
        ((ConditionDamage)target.GetCondition(ConditionType.Poisoned)).Execute(target);

        target.HealthPoints.Should().BeLessThan(healthPoints);
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Area_condition_of_a_monster_reaches_the_players_inside_the_area()
    {
        var cast = CastParalyzeAroundMonster();

        cast.PlayerInArea.HasCondition(ConditionType.Paralyze).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Area_condition_of_a_monster_reaches_the_summons_of_players_inside_the_area()
    {
        var cast = CastParalyzeAroundMonster();

        cast.PlayerSummonInArea.HasCondition(ConditionType.Paralyze).Should().BeTrue();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Area_condition_of_a_monster_does_not_reach_other_monsters()
    {
        var cast = CastParalyzeAroundMonster();

        cast.MonsterInArea.HasCondition(ConditionType.Paralyze).Should().BeFalse();
    }

    [Fact]
    [Trait("Category", "Integration")]
    public void Area_condition_of_a_monster_does_not_reach_its_target_outside_the_area()
    {
        var cast = CastParalyzeAroundMonster();

        cast.TargetOutsideArea.HasCondition(ConditionType.Paralyze).Should().BeFalse();
    }

    private record ParalyzeCast(
        IPlayer PlayerInArea,
        IMonster PlayerSummonInArea,
        IMonster MonsterInArea,
        IPlayer TargetOutsideArea);

    /// <summary>
    ///     A monster casts a paralyze around itself while the player it targets stands out of reach
    /// </summary>
    private static ParalyzeCast CastParalyzeAroundMonster()
    {
        var map = MapTestDataBuilder.Build(100, 110, 100, 110, 7, 7);

        var monster = MonsterTestDataBuilder.Build(map: map);
        monster.SetNewLocation(new Location(102, 102, 7));
        map.PlaceCreature(monster);

        var playerInArea = PlacePlayer(map, new Location(103, 102, 7));

        var playerSummonInArea = MonsterTestDataBuilder.BuildSummon(PlayerTestDataBuilder.Build(), map: map);
        playerSummonInArea.SetNewLocation(new Location(101, 102, 7));
        map.PlaceCreature(playerSummonInArea);

        var monsterInArea = MonsterTestDataBuilder.Build(map: map);
        monsterInArea.SetNewLocation(new Location(102, 103, 7));
        map.PlaceCreature(monsterInArea);

        var targetOutsideArea = PlacePlayer(map, new Location(107, 102, 7));
        monster.SetAttackTarget(targetOutsideArea);

        monster.Metadata.Attacks =
        [
            new MonsterCombatType
            {
                AttackChance = 100,
                NeedTarget = false,
                CombatParameter = new CombatParameter
                {
                    Radius = 2,
                    Condition = new CombatParameter.AttackCondition(ConditionType.Paralyze, 10_000)
                    {
                        Value = new SpeedChange(-600, -600)
                    }
                }
            }
        ];

        MonsterCombatServiceTestBuilder.Build(map).Attack(monster, targetOutsideArea);

        return new ParalyzeCast(playerInArea, playerSummonInArea, monsterInArea, targetOutsideArea);
    }

    private static IPlayer PlacePlayer(IMap map, Location location)
    {
        var player = PlayerTestDataBuilder.Build(map: map);
        player.SetNewLocation(location);
        map.PlaceCreature(player);

        return player;
    }

    private static void Apply(CombatParameter.AttackCondition condition, IMonster aggressor, ICombatActor target)
    {
        var parameter = new CombatParameter
        {
            MinDamage = 10,
            MaxDamage = 100,
            DamageType = DamageType.Melee,
            Condition = condition
        };

        new ConditionAttackService(new MonsterTypeStore()).Execute(new AttackInput(aggressor, target, parameter));
    }
}
