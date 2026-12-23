using NeoServer.Domain.Common;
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

    private byte DamageCount => Metadata.Attributes.GetInnerAttributes(ItemTypeAttribute.Field)
        ?.GetAttribute<byte>(ItemTypeAttribute.Count) ?? 0;

    public DamageType DamageType => DamageTypeParser.Parse(Metadata.Attributes.GetAttribute(ItemTypeAttribute.Field));

    private uint Interval =>
        Metadata.Attributes.GetInnerAttributes(ItemTypeAttribute.Field)?.GetAttribute<uint>(ItemTypeAttribute.Ticks) ??
        10000;

    private MinMax Damage
    {
        get
        {
            var attributes = Metadata.Attributes.GetInnerAttributes(ItemTypeAttribute.Field);
            if (attributes is null) return new MinMax();

            var values = attributes.GetAttributeArray(ItemTypeAttribute.Damage);

            if ((values?.Length ?? 0) == 0) return new MinMax(0, 0);

            if (values.Length == 1)
            {
                ushort fieldDamage = 0;
                if (values[0] is string && ushort.TryParse(values[0].ToString(), out fieldDamage))
                {
                    return new MinMax(fieldDamage, fieldDamage);
                }

                fieldDamage = (ushort)values[0];
                return new MinMax(fieldDamage, fieldDamage);
            }

            return new MinMax(Math.Min((ushort)values[0], (ushort)values[1]),
                Math.Max((ushort)values[0], (ushort)values[1]));
        }
    }

    private ushort InitialDamage => Metadata.Attributes.GetInnerAttributes(ItemTypeAttribute.Field)
        ?.GetAttribute<ushort>(ItemTypeAttribute.InitialDamage) ?? 0;

    public void CauseDamage(ICreature toCreature)
    {
        if (toCreature is not ICombatActor actor) return;

        var damages = Damage;

        // "initdamage" is the hit for entering the field; without it the field hits with its highest damage
        var initialDamage = InitialDamage > 0 ? InitialDamage : (ushort)damages.Max;

        if (initialDamage == 0) return;
        var conditionType = DamageType.ToCondition();
        actor.TakeDamage(this,
            new CombatDamage(initialDamage, DamageType) { Effect = DamageEffectParser.Parse(DamageType) });

        actor.RemoveCondition(conditionType);

        if (DamageCount == 0)
        {
            actor.AddCondition(new ConditionDamage(this, conditionType, Interval, (ushort)damages.Min,
                (ushort)damages.Max));

            return;
        }

        actor.AddCondition(new ConditionDamage(this, conditionType, Interval, DamageCount,
            (ushort)damages.Min));
    }

    public static bool IsApplicable(IItemType type)
    {
        return type.Group is ItemGroup.MagicField;
    }
}