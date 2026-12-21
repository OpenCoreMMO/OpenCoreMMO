using NeoServer.Data.InMemory.DataStores;
using NeoServer.Domain.Combat.Attacks;
using NeoServer.Domain.Combat.Defenses;
using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Creatures.Conditions.Enums;
using NeoServer.Domain.Creatures.Conditions.Implementations;
using NeoServer.Domain.Tests.Helpers;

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

    private static void Apply(CombatParameter.AttackCondition condition, IMonster aggressor, IMonster target)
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
