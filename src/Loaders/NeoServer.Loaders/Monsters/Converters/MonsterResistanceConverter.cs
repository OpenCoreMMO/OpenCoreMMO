using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Xml.Linq;
using NeoServer.Domain.Common.Item;

namespace NeoServer.Loaders.Monsters.Converters;

public static class MonsterResistanceConverter
{
    private static readonly (string Attribute, DamageType Type)[] ElementAttributes =
    [
        ("physicalPercent", DamageType.Physical),
        ("icePercent", DamageType.Ice),
        ("poisonPercent", DamageType.Earth),
        ("earthPercent", DamageType.Earth),
        ("firePercent", DamageType.Fire),
        ("energyPercent", DamageType.Energy),
        ("holyPercent", DamageType.Holy),
        ("deathPercent", DamageType.Death),
        ("drownPercent", DamageType.Drown),
        ("lifedrainPercent", DamageType.LifeDrain),
        ("manadrainPercent", DamageType.ManaDrain)
    ];

    /// <summary>
    ///     Converts the entries under &lt;elements&gt;. A positive percent reduces the damage taken.
    /// </summary>
    public static ImmutableDictionary<DamageType, sbyte> Convert(XElement elements, MonsterLoadContext context)
    {
        var resistances = new Dictionary<DamageType, sbyte>();

        foreach (var element in elements?.Elements() ?? [])
        {
            ReadResistance(element, resistances, context);
        }

        return resistances.ToImmutableDictionary();
    }

    private static void ReadResistance(XElement element, Dictionary<DamageType, sbyte> resistances,
        MonsterLoadContext context)
    {
        foreach (var (attribute, type) in ElementAttributes)
        {
            if (!element.TryReadNumber(attribute, out var percent))
            {
                continue;
            }

            var resistance = (sbyte)Math.Clamp(percent, sbyte.MinValue, sbyte.MaxValue);
            resistances[type] = resistance;

            // Melee hits are physical damage too
            if (type == DamageType.Physical)
            {
                resistances[DamageType.Melee] = resistance;
            }

            return;
        }

        context.Warn("unknown element percent");
    }
}
