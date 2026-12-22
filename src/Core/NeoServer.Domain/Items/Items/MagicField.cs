using NeoServer.Domain.Common.Combat.Structs;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Contracts.Items;
using NeoServer.Domain.Common.Effects.Parsers;
using NeoServer.Domain.Common.Item;
using NeoServer.Domain.Common.Location.Structs;
using NeoServer.Domain.Common.Parsers;
using NeoServer.Domain.Creatures.Conditions.Implementations;
using NeoServer.Domain.Items.Bases;

namespace NeoServer.Domain.Items.Items;

public class MagicField : BaseItem
{
    public MagicField(IItemType type, Location location) : base(type, location)
    {
    }

    public IThing Creator { get; set; }

    public DamageType DamageType => DamageTypeParser.Parse(Metadata.Attributes.GetAttribute(ItemTypeAttribute.Field));

    public void CauseDamage(ICreature toCreature)
    {
        if (toCreature is not ICombatActor actor) return;

        var field = Metadata.Attributes.GetInnerAttributes(ItemTypeAttribute.Field);
        if (field is null) return;

        var initialDamage = field.GetAttribute<ushort>(ItemTypeAttribute.InitialDamage);
        var damages = field.GetAttributeArray<ushort>(ItemTypeAttribute.Damage) ?? [];

        if (initialDamage == 0 && damages.Length == 0) return;

        var damageType = DamageType;
        var conditionType = damageType.ToCondition();
        var activeCondition = actor.GetCondition(conditionType) as ConditionDamage;

        if (initialDamage > 0)
        {
            actor.TakeDamage(this,
                new CombatDamage(initialDamage, damageType) { Effect = DamageEffectParser.Parse(damageType) });
        }

        actor.RemoveCondition(conditionType);

        if (damages.Length == 0) return;

        var interval = field.GetAttribute<uint>(ItemTypeAttribute.Ticks);
        var condition = new ConditionDamage(this, conditionType, interval, damages);

        if (activeCondition is not null)
        {
            // Stepping on fields again and again must not keep putting the damage off.
            condition.KeepPendingTick(activeCondition);

            // With no initial damage, an affected creature takes the next damage as soon as it steps in again.
            if (initialDamage == 0)
            {
                condition.DealNextDamage(actor);
            }
        }

        actor.AddCondition(condition);
    }

    public static bool IsApplicable(IItemType type)
    {
        return type.Group is ItemGroup.MagicField;
    }
}