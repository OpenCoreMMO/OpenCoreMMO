using System;
using System.Xml.Linq;
using NeoServer.Domain.Creatures;

namespace NeoServer.Loaders.Monsters.Converters;

public static class MonsterImmunityConverter
{
    private static readonly string[] ImmunityAttributes =
    [
        "physical", "energy", "fire", "poison", "earth", "drown", "ice", "holy", "death", "lifedrain", "manadrain",
        "paralyze", "outfit", "bleed", "drunk", "invisible", "invisibility"
    ];

    /// <summary>
    ///     Converts the entries under &lt;immunities&gt;, each written as name="fire" or as fire="1"
    /// </summary>
    public static ushort Convert(XElement immunities, MonsterLoadContext context)
    {
        var flags = Immunity.None;
        var isImmuneToBleeding = false;

        foreach (var element in immunities?.Elements() ?? [])
        {
            var name = ReadImmunityName(element, context);
            if (name is null)
            {
                continue;
            }

            if (name.Equals("bleed", StringComparison.InvariantCultureIgnoreCase))
            {
                isImmuneToBleeding = true;
                continue;
            }

            flags |= ParseImmunity(name, context);
        }

        // Physical immunity is the only protection from bleeding
        if (isImmuneToBleeding && (flags & Immunity.Physical) == 0)
        {
            context.Unsupported("immunity to bleeding without physical immunity");
        }

        return (ushort)flags;
    }

    /// <summary>
    ///     Name of the immunity an entry grants; null when it grants none
    /// </summary>
    private static string ReadImmunityName(XElement element, MonsterLoadContext context)
    {
        var name = element.Text("name");
        if (name is not null) return name;

        foreach (var attributeName in ImmunityAttributes)
        {
            var attribute = element.Attribute(attributeName);
            if (attribute is null)
            {
                continue;
            }

            return attribute.IsTrue() ? attributeName : null;
        }

        context.Warn("unknown immunity");
        return null;
    }

    private static Immunity ParseImmunity(string name, MonsterLoadContext context)
    {
        switch (name.ToLowerInvariant())
        {
            case "physical": return Immunity.Physical;
            case "energy": return Immunity.Energy;
            case "fire": return Immunity.Fire;
            case "poison" or "earth": return Immunity.Earth;
            case "drown": return Immunity.Drown;
            case "ice": return Immunity.Ice;
            case "holy": return Immunity.Holy;
            case "death": return Immunity.Death;
            case "lifedrain": return Immunity.LifeDrain;
            case "manadrain": return Immunity.ManaDrain;
            case "paralyze": return Immunity.Paralysis;
            case "drunk": return Immunity.Drunkenness;
            case "invisible" or "invisibility": return Immunity.Invisibility;
            case "outfit":
                context.Unsupported("outfit immunity");
                return Immunity.None;
            default:
                context.Warn($"unknown immunity \"{name}\"");
                return Immunity.None;
        }
    }
}
